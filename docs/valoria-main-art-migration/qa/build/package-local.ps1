param([Parameter(Mandatory=$true)][string]$Kit,[Parameter(Mandatory=$true)][string]$Tree,[Parameter(Mandatory=$true)][string]$Evidence,[Parameter(Mandatory=$true)][string]$Blender,[ValidateSet('Android','WebGL')][string]$Platform)
$ErrorActionPreference='Stop'
# The immutable local package can be used on an authorised device without a release or update channel.
$local=Join-Path $env:LOCALAPPDATA ("Eldoria/PrivateQA/PR201/"+$env:SOURCE+"/"+$Platform+"/"+$env:GITHUB_RUN_ID+"-"+$env:GITHUB_RUN_ATTEMPT)
if (Test-Path -LiteralPath $local) { throw 'This attempt already has local player output' }
New-Item -Type Directory -Path (Split-Path $local) -Force | Out-Null
try {
  python "$Kit/build/private_build.py" --checkout $Tree --source $env:SOURCE --unity $env:UNITY_EDITOR_PATH --blender $Blender --target $Platform --output $local
  if ($LASTEXITCODE) { throw "$Platform private build failed" }
  if ($Platform -eq 'Android') {
    $mode=if ($env:VALORIA_ANDROID_RUNTIME_MODE -eq 'preflight') { 'preflight' } else { 'smoke' }
    python "$Kit/build/android_runtime.py" --unity $env:UNITY_EDITOR_PATH --package $local --source $env:SOURCE --output (Join-Path $Evidence 'android-runtime') --mode $mode
    if ($LASTEXITCODE) { throw 'Android runtime failed. Inspect android-runtime/android-runtime.json' }
  }
  if ($Platform -eq 'WebGL') {
    # Install only the Python driver if needed. Prefer Chromium already available on this machine.
    $python=(Get-Command python -ErrorAction Stop).Source
    $driverEnv=$null
    try {
      & $python -c "import importlib.util,sys;sys.exit(0 if importlib.util.find_spec('playwright') else 1)"
      if ($LASTEXITCODE) {
        $driverEnv=Join-Path $env:RUNNER_TEMP ("valoria-webdriver-"+[guid]::NewGuid().ToString('N'))
        & $python -m venv $driverEnv
        if ($LASTEXITCODE) { throw 'Cannot create the private Python environment' }
        $python=Join-Path $driverEnv 'Scripts/python.exe'
        & $python -m pip install --disable-pip-version-check --no-cache-dir playwright==1.56.0
        if ($LASTEXITCODE) { throw 'Cannot prepare the Chromium automation driver' }
      }
      & $python "$Kit/build/webgl_player.py" --package $local --source $env:SOURCE --output (Join-Path $Evidence 'browser')
      $chromiumExit=$LASTEXITCODE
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
        & $python "$Kit/build/webgl_player.py" --engine webkit --package $local --source $env:SOURCE --output (Join-Path $Evidence 'webkit')
        $webkitExit=$LASTEXITCODE
      } finally {
        $env:PLAYWRIGHT_BROWSERS_PATH=$priorBrowserCache
        if ($attemptCache -and (Test-Path -LiteralPath $attemptCache)) { Remove-Item -LiteralPath $attemptCache -Recurse -Force }
      }
      $journeyExit=0
      $councilPlayer=$env:TARGET -eq 'council' -and $env:PHASE -eq 'council-player'
      if ($env:TARGET -eq 'integration' -or $councilPlayer) {
        $state=Join-Path $local 'ordinary-journey-private'
        $journey=Join-Path $Evidence 'ordinary-journey'
        & $python "$Kit/build/webgl_journey.py" --package $local --source $env:SOURCE --private-state $state --output $journey
        $journeyExit=$LASTEXITCODE
      }
      if ($chromiumExit -or $webkitExit -or $journeyExit) {
        throw "Private WebGL QA incomplete (Chromium $chromiumExit, WebKit $webkitExit, journey $journeyExit). Inspect each independent receipt."
      }
      if ($councilPlayer) {
        & $python "$Kit/build/council_player.py" --package $local --source $env:SOURCE --evidence $Evidence --request "$Kit/native-request.json"
        if ($LASTEXITCODE) { throw 'Missing matched Chromium, WebKit, council or continuous I–V evidence' }
      }
    } finally {
      if ($driverEnv -and (Test-Path -LiteralPath $driverEnv)) { Remove-Item -LiteralPath $driverEnv -Recurse -Force }
    }
  }
} finally {
  New-Item -Type Directory -Path $Evidence -Force | Out-Null
  if (Test-Path -LiteralPath $local) {
    foreach ($name in @('manifest.json','packed-assets.json','web-build.json','android-build.json','integration-result.json','integration-input-signature.txt','integration-input-manifest.txt')) {
      $path=Join-Path $local $name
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
