param([Parameter(Mandatory=$true)][string]$Kit,[Parameter(Mandatory=$true)][string]$Tree,[Parameter(Mandatory=$true)][string]$Evidence,[Parameter(Mandatory=$true)][string]$Blender,[ValidateSet('Android','WebGL')][string]$Platform)
$ErrorActionPreference='Stop'
# The immutable local package can be used on an authorised device without a release or update channel.
$local=Join-Path $env:LOCALAPPDATA ("Eldoria/PrivateQA/PR201/"+$env:SOURCE+"/"+$Platform+"/"+$env:GITHUB_RUN_ID+"-"+$env:GITHUB_RUN_ATTEMPT)
if (Test-Path -LiteralPath $local) { throw 'This attempt already has local player output' }
New-Item -Type Directory -Path (Split-Path $local) -Force | Out-Null
try {
  python "$Kit/build/private_build.py" --checkout $Tree --source $env:SOURCE --unity $env:UNITY_EDITOR_PATH --blender $Blender --target $Platform --output $local
  if ($LASTEXITCODE) { throw "$Platform private build failed" }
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
