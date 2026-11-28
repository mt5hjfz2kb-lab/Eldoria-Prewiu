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
      if ($LASTEXITCODE) { throw 'Private WebGL player checks incomplete. Inspect browser/playtest.json' }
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
