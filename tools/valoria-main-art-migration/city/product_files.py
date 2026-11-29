"""Export native city outputs and verify repository-backed, rebuildable player inputs."""
import argparse
import hashlib
import json
import subprocess
import zipfile
from pathlib import Path

BASE=Path("Unity/Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration")
CITY_V=("bastion-v","aserradero-v","cuartel-v","granero-v","cantera-v")
III=("Granary","StoneWorkshop","StockCrate","StockBarrel","StockSack")
SCENE=BASE/"Valoria_City_World_UI.unity"

def require(condition,message):
    if not condition: raise ValueError(message)

def git(*args):
    return subprocess.check_output(["git",*map(str,args)],text=True).strip()

def inputs():
    found={SCENE}
    for name in ("ValoriaCityPaint","Resources/ValoriaPaintedCity","Resources/BastionIII/Granary","RetiredCityModels"):
        folder=BASE/name
        require(folder.is_dir(),f"Missing city source {folder}")
        found.add(Path(str(folder)+".meta"))
        found.update(p for p in folder.rglob("*") if p.is_file())
    dynamic=BASE/"Resources/BastionIVV/Models"
    for key in CITY_V:
        prefab=dynamic/(key+".prefab")
        require(prefab.is_file() and not prefab.with_suffix(".glb").exists(),f"Ambiguous tier V {key}")
        found.update((prefab,Path(str(prefab)+".meta")))
    for key in III:
        require((BASE/"Resources/BastionIII/Granary"/(key+".prefab")).is_file(),f"Missing canonical {key}")
    for key in ("Granary","StoneWorkshop"):
        require(not (BASE/"Resources/ValoriaPaintedCity"/(key+".prefab")).exists(),f"Duplicate canonical III asset {key}")
    require(not list((BASE/"Resources/BastionIII/Granary").glob("part-*.asset")),"Retired original still in Resources")
    for path in found:require(path.is_file(),f"Missing city output {path}")
    return sorted(found)

def main():
    p=argparse.ArgumentParser()
    p.add_argument("--manifest",type=Path,required=True)
    p.add_argument("--zip",type=Path)
    p.add_argument("--require-head",action="store_true")
    args=p.parse_args()
    files=inputs()
    rows={}
    for path in files:
        key=path.as_posix()
        rows[key]=hashlib.sha256(path.read_bytes()).hexdigest()
        if args.require_head:
            require(git("rev-parse","HEAD:"+key)==git("hash-object","--",key),"Product differs from Git commit: "+key)
    removed=[(BASE/"Resources/BastionIVV/Models"/(key+".glb"+suffix)).as_posix() for key in CITY_V for suffix in ("",".meta")]
    for key in removed:
        require(not Path(key).exists(),"Legacy V source remains in Resources: "+key)
        if args.require_head:
            result=subprocess.run(["git","cat-file","-e","HEAD:"+key],capture_output=True)
            require(result.returncode!=0,"Retired resource remains in Git commit: "+key)
    result={"commit":git("rev-parse","HEAD"),"verifiedAgainstCommit":args.require_head,"files":rows,"removed":removed}
    args.manifest.write_text(json.dumps(result,indent=2)+"\n")
    if args.zip:
        with zipfile.ZipFile(args.zip,"w",compression=zipfile.ZIP_DEFLATED) as archive:
            for path in files:archive.write(path,path.as_posix())
            archive.write(args.manifest,"city-product-manifest.json")

if __name__=="__main__":main()
