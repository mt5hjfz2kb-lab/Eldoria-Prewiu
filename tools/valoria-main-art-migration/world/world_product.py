"""Prepare/verify one offline World bake. Never updates a ref or contacts a service."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import tarfile
import zipfile

HERE = Path(__file__).resolve().parent
SPEC = json.loads((HERE / "contract.json").read_text())
STAGED = SPEC["staged"]
PRODUCT = set(SPEC["nativeOutputs"]) | {p for p,v in STAGED.items() if v["kind"] != "temporary"}
LANDSCAPE = SPEC["landscape"]
PRODUCT.add(LANDSCAPE["path"])
REMOVED = SPEC["removed"]
WORLD = "Unity/Assets/Eldoria/World4XCanon/"
WRAPPER = WORLD + "Editor/BakeValoriaWorldProduct.cs"
TEMPS = {k:v["sha256"] for k,v in STAGED.items() if v["kind"]=="temporary"}
KEYS = ["World4X/Creatures/" + n for n in ("RockBoarNear","RockBoarFar","SpawnlingNear","SpawnlingFar")] + ["World4X/Blender/RegionOneResources"]
def sha(b): return hashlib.sha256(b).hexdigest()
def blob(b): return hashlib.sha1(b"blob "+str(len(b)).encode()+b"\0"+b).hexdigest()
def require(test,msg):
    if not test: raise ValueError(msg)
def json_bytes(v): return (json.dumps(v,indent=2,sort_keys=True)+"\n").encode()
def git(root,*args,stdin=None):
    return subprocess.check_output(["git","-C",str(root),*args],input=stdin)
def pinned(a):
    require(re.fullmatch("[0-9a-f]{40}",a.sha) and git(a.checkout,"rev-parse","HEAD").decode().strip()==a.sha,"Pinned commit changed")
def source(root,rev):
    entries=git(root,"ls-tree","-rz",rev,"--","Unity/Assets/Eldoria/World4XCanon").split(b"\0")
    return {p.decode():h.decode().split()[2] for entry in entries if entry for h,p in [entry.split(b"\t",1)]}
def native_marker(a):
    j=json.loads((a.evidence/"world-native-result.json").read_text(encoding="utf-8-sig"))
    require(j["commit"]==a.sha and j["unityVersion"]=="6000.3.23f1" and j["keys"]==KEYS,"Incomplete native marker")
    require(j["assetPaths"]==[WORLD.removeprefix("Unity/")+"Resources/"+k+".prefab" for k in KEYS] and j["renderers"]==[1,1,1,1,9],"Wrong prefab authority")
    return j
def canonical(p,b):
    # Binary .asset may contain native geometry. Normalize only known text/YAML.
    if p.endswith((".meta",".cs",".shader",".mat",".prefab")) or (p.endswith(".asset") and b.startswith(b"%YAML")):
        return b.replace(b"\r\n",b"\n")
    return b
# Unity initializes its own Temp directory on cold startup. Keep the four hull
# inputs in the private checkout, outside the Unity project and player assets.
HULL_ARCHIVE_ROOT = "Unity/Temp/ValoriaCreatureBake/"
HULL_STAGE_ROOT = ".valoria-world-bake-hulls/"
CREATURE_RECIPE = WORLD + "Editor/BakeValoriaCreaturePaint.cs"
STAGED_RECIPE_SHA256 = "a74cf065a563e0befe50a82f77f3ea38d5454125c066f429d1a3995268d51ce6"

def staged_path(path):
    if path.startswith(HULL_ARCHIVE_ROOT):
        return HULL_STAGE_ROOT + path.removeprefix(HULL_ARCHIVE_ROOT)
    return path

def temp_table():
    inputs = {staged_path(p): h for p,h in TEMPS.items()}
    inputs[CREATURE_RECIPE] = STAGED_RECIPE_SHA256
    inputs[WRAPPER] = sha((HERE/"BakeValoriaWorldProduct.cs").read_bytes())
    return inputs
def changed(a):
    paths=set()
    for cmd in (("diff","--name-only","-z","HEAD"),("ls-files","-o","--exclude-standard","-z")):
        paths.update(s.decode() for s in git(a.checkout,*cmd,"--","Unity/Assets/Eldoria/World4XCanon").split(b"\0") if s)
    return paths
def stage(a):
    pinned(a)
    require(not (a.evidence/"world-stage.json").exists(),"Existing stage journal")
    base=source(a.checkout,a.sha); delta=changed(a)
    require(not delta,"Dirty world checkout: "+str(sorted(delta)))
    for p,h in REMOVED.items():
        require(base.get(p)==h and blob(canonical(p,(a.checkout/p).read_bytes()))==h,"Wrong retired preimage "+p)
    for p in SPEC["nativeOutputs"]:
        require(p not in base and not (a.checkout/p).exists(),"Output already exists "+p)
    require(not (a.checkout/HULL_STAGE_ROOT).exists(),"Hull staging directory already exists")
    for p in temp_table():
        for candidate in ((p,p+".meta") if p.endswith(".cs") else (p,)):
            require(not (a.checkout/candidate).exists() and candidate not in base,"Existing temporary path "+candidate)
    files={}
    for name, path in [("fauna",a.fauna),("nodes",a.nodes)]:
        require(sha(path.read_bytes())==SPEC["archives"][name],"Archive identity "+name)
        with tarfile.open(path) as tf:
            for p,v in STAGED.items():
                if v["archive"]!=name:continue
                m=tf.getmember(v["member"]); require(m.isfile(),"Expected regular input")
                b=tf.extractfile(m).read();require(sha(b)==v["sha256"] and blob(b)==v["blob"],"Input digest "+p)
                if p == CREATURE_RECIPE:
                    old = b'"Temp/ValoriaCreatureBake/"'
                    require(b.count(old) == 1, "Unexpected hull reader")
                    b = b.replace(old, b'"../.valoria-world-bake-hulls/"')
                    require(sha(b) == STAGED_RECIPE_SHA256, "Private hull reader differs")
                target = staged_path(p)
                f=a.checkout/target
                if v["kind"]=="look":
                    require(base.get(p) in (v["before"],v["blob"]) and blob(canonical(p,f.read_bytes()))==base[p],"Look preimage "+p)
                elif f.exists():require(blob(canonical(p,f.read_bytes()))==v["blob"],"Staged product collision "+p)
                files[target]=b
    terrain=LANDSCAPE["path"]
    patch=HERE/"landscape.patch"
    require(sha(patch.read_bytes())==LANDSCAPE["deltaSha256"],"Landscape delta differs")
    require(base.get(terrain)==LANDSCAPE["before"],"Landscape preimage differs")
    git(a.checkout,"apply","--check",str(patch))
    git(a.checkout,"apply",str(patch))
    result=(a.checkout/terrain).read_bytes()
    require(blob(result)==LANDSCAPE["after"] and sha(result)==LANDSCAPE["sha256"],"Landscape reconstruction differs")
    files[WRAPPER]=(HERE/"BakeValoriaWorldProduct.cs").read_bytes()
    a.evidence.mkdir(parents=True,exist_ok=True)
    (a.evidence/"world-stage.json").write_bytes(json_bytes({"commit":a.sha,"temporary":temp_table()}))
    originals=a.evidence/"world-importers/source"
    originals.mkdir(parents=True,exist_ok=False)
    original_names=set()
    for path in STAGED:
        if path.endswith(".meta"):
            filename=Path(path).name
            require(filename not in original_names,"Duplicate staged importer basename")
            original_names.add(filename)
            (originals/filename).write_bytes(files[path])
    for p,b in files.items():
        f=a.checkout/p
        if not f.exists() or canonical(p,f.read_bytes())!=b:
            f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(b)
def clean(a):
    pinned(a)
    j=json.loads((a.evidence/"world-stage.json").read_text())
    require(j=={"commit":a.sha,"temporary":temp_table()},"Staging journal mismatch")
    for p,h in j["temporary"].items():
        f=a.checkout/p
        if f.exists():require(sha(canonical(p,f.read_bytes()))==h,"Temporary input changed: "+p)
    for p in j["temporary"]:
        f=a.checkout/p;f.unlink(missing_ok=True)
        if p.endswith(".cs"):Path(str(f)+".meta").unlink(missing_ok=True)
    directory=a.checkout/HULL_STAGE_ROOT
    if directory.exists():directory.rmdir()
# Only these five approved donor importers can be canonically represented by
# their archived source bytes after Unity independently reimports and compares them.
TEXTURE_METAS = {p for p,v in STAGED.items() if v.get("donorPath") and p.endswith((".png.meta", ".jpg.meta"))}

def checked_importer(row, path, source_commit, actual_hash):
    image = path.removesuffix(".meta")
    require(row["path"]==path and row["commit"]==source_commit and row["unityVersion"]=="6000.3.23f1", "Wrong importer evidence source "+path)
    require(row["canonicalMeta"]==STAGED[path]["sha256"] and row["actualMeta"]==actual_hash and
            row["sourceImage"]==STAGED[image]["sha256"], "Importer or source pixels changed "+path)
    require(re.fullmatch("[0-9a-f]{32}",row["guid"]) and re.fullmatch("[0-9a-f]{32}",row["referenceGuid"]) and
            row["referenceGuid"]!=row["guid"],"Importer reference was not independently imported "+path)
    state=row["actual"]
    require(state==row["reference"] and re.fullmatch("[a-f0-9]{64}",state["decodedPixels"]) and
            state["width"]>0 and state["height"]>0 and state["mipLevels"]>=1 and state["textureFileId"]!=0,"Native decoded pixels, dimensions or settings differ "+path)
    require(len(json.loads(state["textureSettings"]))>=10 and
            {"sRGB","mips","filter","wrapU","wrapV","wrapW","alphaSource","alphaIsTransparency"}<=state.keys(),
            "Incomplete native texture settings "+path)
    platforms=state["platforms"]
    require({"DefaultTexturePlatform","Standalone","Android","iPhone","WebGL"}<={p["name"] for p in platforms} and
            all({"maximumSize","compression","overridden","format","quality","alphaSplit","resizeAlgorithm","crunch"}<=p.keys()
                for p in platforms),"Incomplete platform overrides "+path)
    return row

def recover_native(a):
    """Preserve exact generated assets and metadata differences before packaging or cleanup."""
    import difflib
    pinned(a)
    if not (a.evidence/"world-native-result.json").exists():return
    native_marker(a)
    folder=a.evidence/"world-importers"
    folder.mkdir(exist_ok=True)
    diagnostics={}
    with zipfile.ZipFile(a.evidence/"world-native-generated.zip","x",compression=zipfile.ZIP_DEFLATED) as z:
        for p in sorted(SPEC["nativeOutputs"]):
            f=a.checkout/p
            if f.is_file():z.write(f,p)
        for p,v in sorted(STAGED.items()):
            if not p.endswith(".meta"):continue
            f=a.checkout/p
            if not f.exists():continue
            raw=f.read_bytes()
            if sha(canonical(p,raw))==v["sha256"]:continue
            source=folder/"source"/Path(p).name
            # All staged metadata is saved from the verified input archives.
            expected=source.read_bytes()
            require(sha(expected)==v["sha256"],"Wrong stored input metadata "+p)
            z.writestr("changed/"+p,raw)
            diagnostics[p]=dict(inputSha256=sha(expected),nativeSha256=sha(raw),
                diff=list(difflib.unified_diff(expected.decode("utf-8-sig").splitlines(),raw.decode("utf-8-sig").splitlines(),
                                               fromfile="source",tofile="serialized",lineterm="")))
    (folder/"metadata-differences.json").write_bytes(json_bytes(diagnostics))

def choose_input_meta(a, path, raw, receipts):
    source_path=a.evidence/"world-importers/source"/Path(path).name
    original=source_path.read_bytes()
    require(sha(original)==STAGED[path]["sha256"] and blob(original)==STAGED[path]["blob"],"Archived donor importer differs "+path)
    proof=a.evidence/"world-importers/native"/(Path(path).name.removesuffix(".meta")+".json")
    row=checked_importer(json.loads(proof.read_bytes()),path,a.sha,sha(raw))
    guid=re.search(rb"(?m)^guid: ([0-9a-f]{32})\s*$",original)
    actual_guid=re.search(rb"(?m)^guid: ([0-9a-f]{32})\s*$",raw)
    require(guid and actual_guid and row["guid"]==guid[1].decode()==actual_guid[1].decode(),"Donor GUID differs "+path)
    receipts[path]=row
    return original

def pack(a):
    pinned(a);marker=native_marker(a)
    base=source(a.checkout,a.sha)
    for p in temp_table():
        require(not (a.checkout/p).exists() and not (a.checkout/(p+".meta")).exists(),"Temporary input remained: "+p)
    require(changed(a)<=PRODUCT|set(REMOVED),"Unexpected world product paths: "+str(changed(a)-PRODUCT-set(REMOVED)))
    folder_metas=0;ids={};known={};table={};payload={};rows=[];importers={}
    for p in sorted(PRODUCT):
        f=a.checkout/p
        require(f.is_file(),"Missing product "+p)
        raw=f.read_bytes();b=canonical(p,raw)
        if p in TEXTURE_METAS and blob(b)!=STAGED[p]["blob"]:
            b=choose_input_meta(a,p,raw,importers)
        h=blob(b)
        if p==LANDSCAPE["path"]:
            require(base.get(p)==LANDSCAPE["before"] and h==LANDSCAPE["after"] and sha(b)==LANDSCAPE["sha256"],"Landscape identity changed")
        if p in STAGED:
            require(h==STAGED[p]["blob"],"Input or importer changed: "+p)
        if p.endswith(".meta"):
            match=re.search(rb"(?m)^guid: ([0-9a-f]{32})\s*$",b);require(match,"Missing GUID "+p)
            guid=match[1].decode();require(guid not in ids,"Duplicate product GUID "+p);ids[guid]=p
            require((a.checkout/p[:-5]).exists(),"Orphan meta "+p)
            if (a.checkout/p[:-5]).is_dir():folder_metas+=1
        elif p.endswith((".png",".jpg",".prefab",".asset",".mat",".shader")):
            require((a.checkout/(p+".meta")).is_file(),"Missing importer "+p)
        v=STAGED.get(p,{})
        table[p]={"sha256":sha(b),"workingSha256":sha(raw),"gitBlob":h,"bytes":len(b),"previous":base.get(p)}
        if base.get(p)==h:continue
        rows.append({"path":p,"mode":"100644","type":"blob","sha":h})
        if v.get("donorPath"):known[h]={"ref":SPEC["donor"],"path":v["donorPath"]}
        else:payload[h]=b
    # Compare generated/fixed GUIDs against the entire materialized project, excluding old paths.
    for path in (a.checkout/"Unity/Assets").rglob("*.meta"):
        rel=path.relative_to(a.checkout).as_posix()
        if rel in PRODUCT:continue
        m=re.search(rb"(?m)^guid: ([0-9a-f]{32})\s*$",path.read_bytes())
        require(not m or m[1].decode() not in ids,"GUID collision with "+rel)
    for p,h in sorted(REMOVED.items()):
        require(base.get(p)==h and not (a.checkout/p).exists(),"Retired GLB or importer persists: "+p)
        rows.append({"path":p,"mode":"100644","type":"blob","sha":None})
    require(folder_metas==3,"Expected folder metas for near paint, Generated and creature paint")
    result={"version":1,"sourceCommit":a.sha,"originalMain":SPEC["main"],"native":marker,"files":table,
            "normalizedTextureImporters":importers,"removed":REMOVED,"entries":sorted(rows,key=lambda r:r["path"]),"donorBlobs":known}
    a.evidence.mkdir(parents=True,exist_ok=True)
    dest=a.evidence/"world-product.zip";temp=dest.with_suffix(".tmp")
    with zipfile.ZipFile(temp,"w",compression=zipfile.ZIP_DEFLATED,allowZip64=True) as z:
        z.writestr("world-product-manifest.json",json_bytes(result))
        for h,b in sorted(payload.items()):
            if h not in known:z.writestr("blobs/"+h,b)
    temp.replace(dest)
    (a.evidence/"world-product-manifest.json").write_bytes(json_bytes(result))
def verify(a):
    pinned(a);base=source(a.checkout,a.sha)
    with zipfile.ZipFile(a.evidence/"world-product.zip") as z:
        result=json.loads(z.read("world-product-manifest.json"));files=result["files"]
        require(result["version"]==1 and result["sourceCommit"]==a.sha and result["removed"]==REMOVED and set(files)==PRODUCT,"World manifest scope/commit")
        require(result["native"]==native_marker(a),"Native marker mismatch")
        importers=result.get("normalizedTextureImporters",{})
        require(set(importers)<=TEXTURE_METAS,"Unexpected importer normalization")
        for p,r in importers.items():
            checked_importer(r,p,a.sha,files[p]["workingSha256"])
            require(files[p]["sha256"]==STAGED[p]["sha256"] and files[p]["gitBlob"]==STAGED[p]["blob"],
                    "Published importer is not the donor source "+p)
        require(all(base.get(p)==h for p,h in REMOVED.items()),"Retirement preimages changed")
        rows=[];known={};needed=set()
        for p,info in STAGED.items():
            if info.get("donorPath") and p in files and files[p]["gitBlob"]!=base.get(p):
                known[info["blob"]]={"ref":SPEC["donor"],"path":info["donorPath"]}
        for p,v in sorted(files.items()):
            h=v["gitBlob"];require(re.fullmatch("[0-9a-f]{40}",h) and base.get(p)==v["previous"],"Path preimage "+p)
            if h==base.get(p):b=git(a.checkout,"cat-file","blob",h)
            else:
                rows.append({"path":p,"mode":"100644","type":"blob","sha":h})
                info=STAGED.get(p,{})
                if h in known:
                    source_info=known[h]
                    require(git(a.checkout,"rev-parse",source_info["ref"]+":"+source_info["path"]).decode().strip()==h,"Unresolved donor "+p)
                    b=git(a.checkout,"cat-file","blob",h)
                else:
                    needed.add(h);b=z.read("blobs/"+h)
            require(blob(b)==h and sha(b)==v["sha256"] and len(b)==v["bytes"],"Digest mismatch "+p)
            if p==LANDSCAPE["path"]:
                require(v["previous"]==LANDSCAPE["before"] and h==LANDSCAPE["after"] and sha(b)==LANDSCAPE["sha256"],"Landscape verification failed")
            if p in STAGED:require(h==STAGED[p]["blob"],"Staged art differs "+p)
        rows.extend({"path":p,"mode":"100644","type":"blob","sha":None} for p in REMOVED)
        require(result["entries"]==sorted(rows,key=lambda r:r["path"]) and result["donorBlobs"]==known,"Git tree entries differ")
        names=["world-product-manifest.json"]+["blobs/"+h for h in needed-known.keys()]
        require(sorted(z.namelist())==sorted(names),"Unexpected/duplicate/missing archive entries")
    print("Verified",len(PRODUCT),"product files,",len(REMOVED),"retirements,",len(rows),"tree entries at",a.sha)
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("action",choices=["stage","clean","capture","pack","verify"])
    for key in ("checkout","evidence"):parser.add_argument("--"+key,type=Path,required=True)
    parser.add_argument("--sha",required=True)
    for key in ("fauna","nodes"):parser.add_argument("--"+key,type=Path)
    a=parser.parse_args();a.checkout=a.checkout.resolve();a.evidence=a.evidence.resolve()
    require(not a.evidence.is_relative_to(a.checkout),"Evidence must be outside the checkout")
    {"stage":stage,"clean":clean,"capture":recover_native,"pack":pack,"verify":verify}[a.action](a)
if __name__=="__main__":main()
