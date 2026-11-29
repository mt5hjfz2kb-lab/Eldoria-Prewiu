param([Parameter(Mandatory=$true)][string]$Evidence)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path 'Unity').Path
$scene = 'Unity/Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Valoria_City_World_UI.unity'
$res = Join-Path (Split-Path $scene) 'Resources'
$Evidence = [IO.Path]::GetFullPath($Evidence)
New-Item -ItemType Directory -Path $Evidence -Force | Out-Null
if (Get-Process Unity,blender -ErrorAction SilentlyContinue) { throw 'Native authoring tools busy' }
if (-not (Test-Path $env:UNITY_EDITOR_PATH)) { throw 'UNITY_EDITOR_PATH unavailable' }
$before = Join-Path $Evidence 'main-before-bake.unity'
Copy-Item $scene $before
function Run-Editor([string]$method,[string]$log,[bool]$quit) {
    $argsList=@('-batchmode','-force-d3d11','-projectPath',('"'+$project+'"'),'-executeMethod',$method,'-logFile',('"'+(Join-Path $Evidence $log)+'"'))
    if ($quit) { $argsList += '-quit' }
    $p=Start-Process $env:UNITY_EDITOR_PATH -ArgumentList $argsList -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "$method failed with $($p.ExitCode)" }
}
try {
    if (!(Test-Path "$res/BastionIII/Granary/Granary.prefab") -or !(Test-Path "$res/BastionIII/Granary/StoneWorkshop.prefab")) {
        if (!(Test-Path "$res/BastionIII/PrivateFissure.glb")) {
            $blender=(Get-Command blender.exe -ErrorAction SilentlyContinue).Source
            if(!$blender){$blender=Get-ChildItem 'C:\Program Files\Blender Foundation' -Recurse -Filter blender.exe | Select-Object -First 1 -ExpandProperty FullName}
            & $blender --background --python-exit-code 1 --python tools/bastion-iii/author-frontier.py
            if($LASTEXITCODE){throw 'Main frontier preparation failed'}
        }
        Run-Editor 'Eldoria.ReferenceClean.Editor.BastionIIIArtBake.Build' 'main-granary.log' $false
    }
    Run-Editor 'BakeValoriaCityPaint.Bake' 'city-paint.log' $true
    python tools/valoria-main-art-migration/city/audit_bake.py $before $scene (Join-Path $Evidence 'city-structural-parity.json')
    if($LASTEXITCODE){throw 'City structural parity check failed'}
    # Exercise the ordinary preparation entry again with the committed-art layout.
    # Its normal output must still resolve to exactly the same paintings.
    $canonical=@("$res/BastionIII/Granary/Granary.prefab","$res/BastionIII/Granary/StoneWorkshop.prefab")
    $prior=@($canonical | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash })
    Run-Editor 'Eldoria.ReferenceClean.Editor.BastionIIIArtBake.Build' 'main-granary-rebuild.log' $false
    for ($i=0;$i -lt $prior.Count;$i++){
        if ((Get-FileHash $canonical[$i] -Algorithm SHA256).Hash -ne $prior[$i]) { throw "Canonical bake replaced painted input $($canonical[$i])" }
    }
    python tools/valoria-main-art-migration/city/product_files.py --manifest (Join-Path $Evidence 'city-product-manifest.json') --zip (Join-Path $Evidence 'city-product.zip')
    if($LASTEXITCODE){throw 'Incomplete city product'}
} catch {
    $originalFailure = $_
    try {
        python tools/valoria-main-art-migration/city/product_files.py --failure-diagnostics (Join-Path $Evidence 'failed-city-diagnostics.zip')
        if ($LASTEXITCODE) { Write-Warning 'Partial scene diagnostics could not be archived' }
    } catch { Write-Warning "Partial scene diagnostics: $_" }
    throw $originalFailure
}
