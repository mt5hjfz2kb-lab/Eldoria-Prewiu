param(
    [Parameter(Mandatory=$true)][string]$Checkout,
    [Parameter(Mandatory=$true)][string]$Evidence,
    [Parameter(Mandatory=$true)][string]$Fauna,
    [Parameter(Mandatory=$true)][string]$Nodes,
    [Parameter(Mandatory=$true)][string]$SourceCommit
)
$ErrorActionPreference='Stop'
$Checkout=(Resolve-Path $Checkout).Path
$Evidence=[IO.Path]::GetFullPath($Evidence)
$project=Join-Path $Checkout 'Unity'
$marker=Join-Path $Evidence 'world-native-result.json'
if((Test-Path $marker) -or (Test-Path (Join-Path $Evidence 'world-product.zip'))) {throw 'Existing world bake evidence'}
New-Item -ItemType Directory -Force $Evidence | Out-Null
if(Get-Process Unity,blender -ErrorAction SilentlyContinue){throw 'Native authoring tool busy'}
if(-not (Test-Path $env:UNITY_EDITOR_PATH)){throw 'Unity editor unavailable'}
$common=@('--checkout',$Checkout,'--sha',$SourceCommit,'--evidence',$Evidence)
python "$PSScriptRoot/world_product.py" stage @common --fauna $Fauna --nodes $Nodes
if($LASTEXITCODE){throw 'Input preflight failed'}
$env:VALORIA_WORLD_BAKE_RESULT=$marker
$env:VALORIA_WORLD_BAKE_COMMIT=$SourceCommit
try {
    $argsList=@('-batchmode','-force-d3d11','-projectPath',('"'+$project+'"'),'-executeMethod','BakeValoriaWorldProduct.Bake','-quit','-logFile',('"'+(Join-Path $Evidence 'world-bake.log')+'"'))
    $p=Start-Process $env:UNITY_EDITOR_PATH -ArgumentList $argsList -Wait -PassThru
    if($p.ExitCode -ne 0 -or -not (Test-Path $marker)){throw "World bake failed ($($p.ExitCode))"}
} finally {
    Remove-Item Env:VALORIA_WORLD_BAKE_RESULT,Env:VALORIA_WORLD_BAKE_COMMIT -ErrorAction SilentlyContinue
    python "$PSScriptRoot/world_product.py" capture @common
    $captureStatus=$LASTEXITCODE
    python "$PSScriptRoot/world_product.py" clean @common
    if($LASTEXITCODE){throw 'Temporary world tools could not be cleaned safely'}
    if($captureStatus){throw 'Could not preserve native world output and metadata diagnostics'}
}
python "$PSScriptRoot/world_product.py" pack @common
if($LASTEXITCODE){throw 'World product did not pass packaging checks'}
