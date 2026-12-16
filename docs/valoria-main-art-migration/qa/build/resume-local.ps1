param([Parameter(Mandatory=$true)][string]$Kit,[Parameter(Mandatory=$true)][string]$Evidence)
$ErrorActionPreference='Stop'
$source='0e648caac31f272e9b09b385839f847f3581a9ac'
$previousHash='4f33c5cb6020f002f3f8026bc68ad78bc3d3e9a637889fd8c34d02ef34dc4bc3'
$request=Get-Content (Join-Path $Kit 'native-request.json') -Raw | ConvertFrom-Json
if ($request.resume -notin @(46259971429,46273369162,46284645647,46290583737) -or $request.target -ne 'council' -or $request.suite -ne 'council-player' -or $env:SOURCE -cne $source -or $request.source_commit -cne $source) {
  throw 'Unexpected source or checkpoint run'
}
if ($request.resume -eq 46273369162) { $previousHash='2a9301c24eea8201e1c1f09021dc39c6ac09480a4d279379c0b8a3b445d628a4' }
if ($request.resume -eq 46284645647) { $previousHash='0864860ab82bb52f4fbbe260b4addf08230d0219589e7f806e44510a866e4161' }
if ($request.resume -eq 46290583737) { $previousHash='0655562af727f823e176f4d1833c54003ed7d409fd52dead240e6bc42b691867' }
$roots=Join-Path $env:LOCALAPPDATA ("Eldoria/PrivateQA/PR201/"+$source+"/WebGL")
$delivery=Join-Path $roots '46259971429-1-delivery'
$old=Join-Path $roots ([string]$request.resume+'-1-ordinary-journey-private')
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
  $extra=@()
  if ($request.resume -in @(46273369162,46284645647,46290583737)) { $extra=@('--copy-receipt', $copy) }
  & $python "$Kit/build/resume_receipts.py" --archive $archive --source $source --delivery $delivery --previous-sha256 $previousHash --previous-run $request.resume --out $Evidence --state $state @extra
  if ($LASTEXITCODE) { throw 'Previous observations and checkpoint do not match' }
  Copy-Item -LiteralPath $copy -Destination (Join-Path $Evidence 'checkpoint-copy.json')
  foreach ($item in @('manifest.json','raw-manifest.json','packed-assets.json','web-build.json','delivery-integrity.json','exact-dedup-integrity.json')) {
    $from=Join-Path $delivery $item
    $to=Join-Path $Evidence $item
    if (Test-Path -LiteralPath $to) {
      if ((Get-FileHash -LiteralPath $from).Hash -ne (Get-FileHash -LiteralPath $to).Hash) { throw 'Historical evidence differs from the verified local package' }
    } else { Copy-Item -LiteralPath $from -Destination $to }
  }
  if ($request.resume -in @(46273369162,46284645647,46290583737)) {
    $privateProof=Join-Path $state 'closed-save-proof.json'
    $closedEvidence=Join-Path (Join-Path $Evidence 'ordinary-journey') 'closed-save-evidence.json'
    & $python "$Kit/build/read_closed_save.py" --state $state --output $privateProof --evidence $closedEvidence
    if ($LASTEXITCODE) { throw 'Cannot authenticate the original closed save before starting Unity' }
  }
  & $python "$Kit/build/webgl_journey.py" --package $delivery --source $source --private-state $state --output (Join-Path $Evidence 'ordinary-journey') --verify-resume
  if ($LASTEXITCODE) { throw 'Private ordinary-input continuation did not reach verified Bastion V' }
  & $python "$Kit/build/council_player.py" --package $delivery --source $source --evidence $Evidence --request (Join-Path $Kit 'native-request.json')
  if ($LASTEXITCODE) { throw 'Private browser and continuous journey certification incomplete' }
} finally {
  if ($environment -and (Test-Path -LiteralPath $environment)) { Remove-Item -LiteralPath $environment -Recurse -Force }
}
