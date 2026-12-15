param([Parameter(Mandatory=$true)][string]$Kit,[Parameter(Mandatory=$true)][string]$Tree,[Parameter(Mandatory=$true)][string]$Evidence,[Parameter(Mandatory=$true)][string]$Blender,[ValidateSet('Android','WebGL')][string]$Platform)
$ErrorActionPreference='Stop'
# The immutable local package can be used on an authorised device without a release or update channel.
$local=Join-Path $env:LOCALAPPDATA ("Eldoria/PrivateQA/PR201/"+$env:SOURCE+"/"+$Platform+"/"+$env:GITHUB_RUN_ID+"-"+$env:GITHUB_RUN_ATTEMPT)
if (Test-Path -LiteralPath $local) { throw 'This attempt already has local player output' }
New-Item -Type Directory -Path (Split-Path $local) -Force | Out-Null
$attemptRoot=$local
$rawRoot=$local
$request=Get-Content -LiteralPath (Join-Path $Kit 'native-request.json') -Raw | ConvertFrom-Json
if ($null -ne $request.reuse) {
  if ($Platform -ne 'WebGL' -or $env:TARGET -ne 'council' -or $request.suite -ne 'council-player' -or
      $request.repair_pr -ne 202 -or $env:SOURCE -cne '0e648caac31f272e9b09b385839f847f3581a9ac' -or
      $request.reuse.build_run_id -ne 46251571201 -or $request.reuse.build_attempt -ne 1 -or
      $request.reuse.package_manifest_sha256 -cne '28251bb3a96d52133b6c7534f768f0909045d549ac547c11731f2cfc1b0344f1') {
    throw 'Unexpected private package reuse request'
  }
  $rawRoot=Join-Path (Split-Path $attemptRoot) '46251571201-1'
}
try {
  if ($null -eq $request.reuse) {
    python "$Kit/build/private_build.py" --checkout $Tree --source $env:SOURCE --unity $env:UNITY_EDITOR_PATH --blender $Blender --target $Platform --output $local
    if ($LASTEXITCODE) { throw "$Platform private build failed" }
  }
  if ($Platform -eq 'Android' -and $env:TARGET -eq 'integration' -and $request.suite -eq 'certify') {
    # The required private-android job verifies this exact signed package in the same run.
    $sealed=Join-Path $env:VM_ROOT 'sealed'
    New-Item -ItemType Directory -Path $sealed | Out-Null
    node "$Kit/build/transfer.cjs" seal $local $sealed "$env:VM_ROOT/exchange/guest.crt"
    if ($LASTEXITCODE) { throw 'APK sealing failed' }
  } elseif ($Platform -eq 'Android') {
    $mode=if ($env:VALORIA_ANDROID_RUNTIME_MODE -eq 'preflight') { 'preflight' } else { 'smoke' }
    python "$Kit/build/android_runtime.py" --unity $env:UNITY_EDITOR_PATH --package $local --source $env:SOURCE --output (Join-Path $Evidence 'android-runtime') --mode $mode
    if ($LASTEXITCODE) { throw 'Android runtime failed. Inspect android-runtime/android-runtime.json' }
  }
  if ($Platform -eq 'WebGL') {
    # Install only the Python driver if needed. Prefer Chromium already available on this machine.
    $python=(Get-Command python -ErrorAction Stop).Source
    $integrationSave=$env:TARGET -eq 'integration' -and $env:PHASE -eq 'WebGL'
    $driverEnv=$null
    $previousViewport=$env:VALORIA_QA_REAL_VIEWPORT
    $previousNameLayout=$env:VALORIA_QA_INTEGRATED_NAME_LAYOUT
    try {
      $env:VALORIA_QA_INTEGRATED_NAME_LAYOUT=if ($integrationSave) { '1' } else { $null }
      $env:VALORIA_QA_REAL_VIEWPORT=if ($request.suite -in @('viewport-player','certify')) { '1' } else { $null }
      & $python -c "from importlib.metadata import version; assert all(version(k)==v for k,v in [('playwright','1.56.0'),('UnityPy','1.25.4'),('lz4','4.4.5'),('Brotli','1.2.1')])"
      if ($LASTEXITCODE) {
        $driverEnv=Join-Path $env:RUNNER_TEMP ("valoria-webdriver-"+[guid]::NewGuid().ToString('N'))
        & $python -m venv $driverEnv
        if ($LASTEXITCODE) { throw 'Cannot create the private Python environment' }
        $python=Join-Path $driverEnv 'Scripts/python.exe'
        & $python -m pip install --disable-pip-version-check --no-cache-dir playwright==1.56.0 UnityPy==1.25.4 lz4==4.4.5 Brotli==1.2.1
        if ($LASTEXITCODE) { throw 'Cannot prepare the Chromium automation driver' }
      }
      $rawHash=(Get-FileHash -LiteralPath (Join-Path $rawRoot 'manifest.json')).Hash.ToLowerInvariant()
      if ($null -ne $request.reuse -and $rawHash -cne $request.reuse.package_manifest_sha256) { throw 'Historical manifest changed' }
      & $python "$Kit/build/check_raw_package.py" --package $rawRoot --source $env:SOURCE --manifest-sha256 $rawHash
      if ($LASTEXITCODE) { throw 'Private package verification failed' }
      $deliveryRoot=$attemptRoot+'-delivery'
      if (Test-Path -LiteralPath $deliveryRoot) { throw 'Private delivery destination already exists' }
      & $python "$Kit/build/private_webgl_delivery.py" --raw-package $rawRoot --source $env:SOURCE --raw-manifest-sha256 $rawHash --output $deliveryRoot
      if ($LASTEXITCODE) { throw 'Private WebGL delivery preparation failed' }
      $local=$deliveryRoot
      $builtManifest=(Get-FileHash -LiteralPath (Join-Path $local 'manifest.json')).Hash.ToLowerInvariant()
      $treasureChecks=@()
      if ($integrationSave) { $treasureChecks=@('--check-treasure-audio') }
      & $python "$Kit/build/webgl_player.py" @treasureChecks --package $local --source $env:SOURCE --output (Join-Path $Evidence 'browser')
      $chromiumExit=$LASTEXITCODE
      $measureReference=$integrationSave -and $request.suite -eq 'certify'
      $referenceChromiumExit=0
      $referenceWebkitExit=0
      function Compare-OriginalPlayer($engine,$folder) {
        $baseline='bc4c367300dfec18661887ece3fc5796dfe6b2af'
        $originalPackage=Join-Path $env:LOCALAPPDATA ("Eldoria/PrivateQA/PR201/"+$baseline+"/WebGL/46878973860-1-delivery")
        & $python "$Kit/build/compare_webgl_players.py" --main (Join-Path $Evidence "original-performance/$folder") --candidate (Join-Path $Evidence $folder) --output (Join-Path $Evidence "performance-$folder.json") --baseline-sha $baseline --candidate-sha $env:SOURCE --observe-reference-package $originalPackage --engine $engine | Out-Host
        return $LASTEXITCODE
      }
      if ($measureReference) {
        New-Item -ItemType Directory -Path $Evidence -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $local 'manifest.json') -Destination (Join-Path $Evidence 'manifest.json') -Force
        $referenceChromiumExit=Compare-OriginalPlayer 'chromium' 'browser'
      }
      # Reuse a matching installed browser. If absent, isolate the free tool download
      # from the PC's existing browser cache and remove only this attempt's directory.
      $priorBrowserCache=$env:PLAYWRIGHT_BROWSERS_PATH
      $attemptCache=$null
      try {
        & $python -c "from pathlib import Path; import os; from playwright.sync_api import sync_playwright; p=sync_playwright().start(); f=Path(os.environ.get('VALORIA_QA_WEBKIT') or p.webkit.executable_path); p.stop(); raise SystemExit(0 if f.is_file() else 1)"
        if ($LASTEXITCODE -and !$env:VALORIA_QA_WEBKIT) {
          $attemptCache=Join-Path $env:RUNNER_TEMP ("valoria-webkit-"+[guid]::NewGuid().ToString('N'))
          $env:PLAYWRIGHT_BROWSERS_PATH=$attemptCache
          & $python -m playwright install webkit
        }
        & $python "$Kit/build/webgl_player.py" @treasureChecks --engine webkit --package $local --source $env:SOURCE --output (Join-Path $Evidence 'webkit')
        $webkitExit=$LASTEXITCODE
        if ($measureReference) {
          $referenceWebkitExit=Compare-OriginalPlayer 'webkit' 'webkit'
        }
      } finally {
        $env:PLAYWRIGHT_BROWSERS_PATH=$priorBrowserCache
        if ($attemptCache -and (Test-Path -LiteralPath $attemptCache)) { Remove-Item -LiteralPath $attemptCache -Recurse -Force }
      }
      $saveExit=0
      if ($integrationSave) {
        $saveEvidence=Join-Path $env:VM_ROOT 'save-test-local'
        $original=Join-Path $env:VM_ROOT 'authenticated-original.zip'
        if (!(Test-Path -LiteralPath $original -PathType Leaf)) { $original=Join-Path $env:VM_ROOT 'authenticated-original-members' }
        $historical=if ($env:VALORIA_PRIOR_DELIVERY) { @('--prior-package',$env:VALORIA_PRIOR_DELIVERY) } else { @('--archive',$original) }
        & $python "$Kit/build/certify_existing_save.py" @historical --package $local --source $env:SOURCE --manifest $builtManifest --out $saveEvidence
        $saveExit=$LASTEXITCODE
        $receipt=Join-Path $saveEvidence 'observation.json'
        if (Test-Path -LiteralPath $receipt -PathType Leaf) {
          Copy-Item -LiteralPath $receipt -Destination (Join-Path $Evidence 'existing-save-upgrade.json')
        }
      }
      $journeyExit=0
      $councilPlayer=$env:TARGET -eq 'council' -and $env:PHASE -eq 'council-player'
      if ($env:TARGET -eq 'integration' -or $councilPlayer) {
        $state=$attemptRoot+'-ordinary-journey-private'
        $journey=Join-Path $Evidence 'ordinary-journey'
        & $python "$Kit/build/webgl_journey.py" --package $local --source $env:SOURCE --private-state $state --output $journey
        $journeyExit=$LASTEXITCODE
      }
      if ($chromiumExit -or $webkitExit -or $journeyExit -or $saveExit -or $referenceChromiumExit -or $referenceWebkitExit) {
        throw "Private WebGL QA incomplete (Chromium $chromiumExit, WebKit $webkitExit, journey $journeyExit, existing save $saveExit, Main comparisons $referenceChromiumExit/$referenceWebkitExit). Inspect each independent receipt."
      }
      if ($integrationSave -and $request.suite -eq 'certify' -and $request.request_id -eq 'pr201-art-certify-rev59-20261215-work-18') {
        node "$Kit/build/owner.cjs" $local $Evidence "$env:VM_ROOT/owner-review"
        if ($LASTEXITCODE) { throw 'Exact private review packing failed' }
      }
      if ($councilPlayer) {
        & $python "$Kit/build/council_player.py" --package $local --source $env:SOURCE --evidence $Evidence --request "$Kit/native-request.json"
        if ($LASTEXITCODE) { throw 'Missing matched Chromium, WebKit, council or continuous I–V evidence' }
      }
    } finally {
      $env:VALORIA_QA_REAL_VIEWPORT=$previousViewport
      $env:VALORIA_QA_INTEGRATED_NAME_LAYOUT=$previousNameLayout
      if ($driverEnv -and (Test-Path -LiteralPath $driverEnv)) { Remove-Item -LiteralPath $driverEnv -Recurse -Force }
    }
  }
} finally {
  New-Item -Type Directory -Path $Evidence -Force | Out-Null
  if (Test-Path -LiteralPath (Join-Path $rawRoot 'manifest.json')) {
    Copy-Item -LiteralPath (Join-Path $rawRoot 'manifest.json') -Destination (Join-Path $Evidence 'raw-manifest.json')
  }
  if (Test-Path -LiteralPath $local) {
    foreach ($name in @('manifest.json','delivery-integrity.json','exact-dedup-integrity.json','packed-assets.json','web-build.json','android-build.json','integration-result.json','integration-input-signature.txt','integration-input-manifest.txt')) {
      $inputs=if ($name -in @('manifest.json','delivery-integrity.json','exact-dedup-integrity.json')) { $local } else { $rawRoot }
      $path=Join-Path $inputs $name
      if (Test-Path -LiteralPath $path -PathType Leaf) { Copy-Item -LiteralPath $path -Destination $Evidence }
    }
    # Native logs stay private on the PC. Export only relevant compiler diagnostics on failure.
    if (!(Test-Path "$local/player") -and !(Test-Path "$local/player.apk")) {
      Get-ChildItem $local -File -Filter '*.log' | ForEach-Object {
        Select-String -LiteralPath $_.FullName -Pattern 'error CS[0-9]+|BuildFailedException|Build completed with a result|Aborting batchmode' |
          ForEach-Object { $_.Line } | Set-Content -LiteralPath (Join-Path $Evidence ($_.BaseName+'-errors.txt'))
      }
    }
  }
}
