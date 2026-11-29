param([Parameter(Mandatory=$true)][string]$Kit,[Parameter(Mandatory=$true)][string]$Evidence)
$ErrorActionPreference='Stop'
$source='0e648caac31f272e9b09b385839f847f3581a9ac'
$previousHash='4f33c5cb6020f002f3f8026bc68ad78bc3d3e9a637889fd8c34d02ef34dc4bc3'
$request=Get-Content (Join-Path $Kit 'native-request.json') -Raw | ConvertFrom-Json
if ($request.resume -ne 46259971429 -or $request.target -ne 'council' -or $request.suite -ne 'council-player' -or $env:SOURCE -cne $source -or $request.source_commit -cne $source) {
  throw 'Unexpected source or checkpoint run'
}
$roots=Join-Path $env:LOCALAPPDATA ("Eldoria/PrivateQA/PR201/"+$source+"/WebGL")
$delivery=Join-Path $roots '46259971429-1-delivery'
$old=Join-Path $roots '46259971429-1-ordinary-journey-private'
$state=Join-Path $roots ($env:GITHUB_RUN_ID+'-'+$env:GITHUB_RUN_ATTEMPT+'-ordinary-journey-private')
$inputRoot=Join-Path $env:VM_ROOT 'council-input'
$archive=Join-Path $inputRoot 'previous.zip'
if (!(Test-Path -LiteralPath $archive -PathType Leaf)) { $archive=Join-Path $inputRoot 'members' }
if ((Get-FileHash -LiteralPath (Join-Path $delivery 'manifest.json')).Hash -ne '2dfab14f5fcdffdf33d2f766ec9851d783c22587fc15a8fdab65ec62d8fdce37') {
  throw 'Prior evidence or private delivery manifest changed'
}
$python=(Get-Command python -ErrorAction Stop).Source
$environment=$null
try {
  & $python -c "from importlib.metadata import version; assert version('playwright')=='1.56.0'"
  if ($LASTEXITCODE) {
    $environment=Join-Path $env:VM_ROOT 'journey-tools'
    & $python -m venv $environment
    if ($LASTEXITCODE) { throw 'Cannot create private journey tools' }
    $python=Join-Path $environment 'Scripts/python.exe'
    & $python -m pip install --disable-pip-version-check --no-cache-dir playwright==1.56.0
    if ($LASTEXITCODE) { throw 'Cannot prepare private Chromium driver' }
  }
  $copy=Join-Path $env:VM_ROOT 'checkpoint-copy.json'
  & $python "$Kit/build/copy_journey_checkpoint.py" --original $old --destination $state --receipt $copy
  if ($LASTEXITCODE) { throw 'Offline checkpoint copy could not be verified' }
  New-Item -ItemType Directory -Path $Evidence -Force | Out-Null
  & $python "$Kit/build/resume_receipts.py" --archive $archive --source $source --delivery $delivery --previous-sha256 $previousHash --previous-run 46259971429 --out $Evidence --state $state
  if ($LASTEXITCODE) { throw 'Previous observations and checkpoint do not match' }
  Copy-Item -LiteralPath $copy -Destination (Join-Path $Evidence 'checkpoint-copy.json')
  & $python "$Kit/build/webgl_journey.py" --package $delivery --source $source --private-state $state --output (Join-Path $Evidence 'ordinary-journey') --verify-resume
  if ($LASTEXITCODE) { throw 'Private ordinary-input continuation did not reach verified Bastion V' }
  & $python "$Kit/build/council_player.py" --package $delivery --source $source --evidence $Evidence --request (Join-Path $Kit 'native-request.json')
  if ($LASTEXITCODE) { throw 'Private browser and continuous journey certification incomplete' }
} finally {
  if ($environment -and (Test-Path -LiteralPath $environment)) { Remove-Item -LiteralPath $environment -Recurse -Force }
}
