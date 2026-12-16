"""Exercise product packaging and anti-collision rules with synthetic Unity outputs."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile
import world_product as m

repo=Path(sys.argv[1]).resolve()
fauna=Path(sys.argv[2]).resolve()
nodes=Path(sys.argv[3]).resolve()
def run(cwd,*args):
    return subprocess.check_output(["git","-C",str(cwd),*args])
class Args: pass
with tempfile.TemporaryDirectory() as folder:
    root=Path(folder);tree=root/"repo";tree.mkdir()
    run(tree,"init","-q")
    # Share only read-only source objects using a Git alternate, in a new disposable repo.
    obj=run(repo,"rev-parse","--path-format=absolute","--git-path","objects").decode().strip()
    (tree/".git/objects/info/alternates").write_text(obj+"\n")
    run(tree,"config","user.name","QA");run(tree,"config","user.email","qa@local")
    a=Args();a.checkout=tree;a.evidence=root/"evidence";a.nodes=nodes;a.fauna=fauna
    for p,h in {**m.REMOVED,m.LANDSCAPE["path"]:m.LANDSCAPE["before"]}.items():
        f=tree/p;f.parent.mkdir(parents=True,exist_ok=True)
        with f.open("wb") as out:subprocess.run(["git","-C",str(repo),"cat-file","blob",h],stdout=out,check=True)
    look=next(p for p,v in m.STAGED.items() if v["kind"]=="look")
    import tarfile
    with tarfile.open(nodes) as z:(tree/look).write_bytes(z.extractfile("./look-before.cs").read())
    run(tree,"add","Unity");run(tree,"commit","-qm","fixture")
    a.sha=run(tree,"rev-parse","HEAD").decode().strip()
    m.stage(a)
    assert all((tree/p).is_file() for p in m.temp_table())
    # Simulated renderer result, never use as native acceptance evidence.
    marker={"commit":a.sha,"unityVersion":"6000.3.23f1","keys":m.KEYS,"renderers":[1,1,1,1,9],
        "assetPaths":[m.WORLD.removeprefix("Unity/")+"Resources/"+k+".prefab" for k in m.KEYS]}
    (a.evidence/"world-native-result.json").write_text(json.dumps(marker))
    for p in m.REMOVED:(tree/p).unlink()
    for p in m.SPEC["nativeOutputs"]:
        f=tree/p;f.parent.mkdir(parents=True,exist_ok=True)
        data=(("fileFormatVersion: 2\nguid: "+hashlib.sha256(p.encode()).hexdigest()[:32]+"\n") if p.endswith(".meta") else "%YAML 1.1\nfixture: "+p+"\n").encode()
        f.write_bytes(data)
    for p in m.temp_table():
        if p.endswith(".cs"):(tree/(p+".meta")).write_text("temporary")
    def must_fail(fn):
        try:fn(a)
        except (ValueError,FileNotFoundError):return
        raise RuntimeError("Invalid state accepted")
    must_fail(m.pack)
    m.clean(a)
    # Accidental stale input cannot enter the package.
    x=tree/(m.WORLD+"Nested.png");x.write_bytes(b"stale");must_fail(m.pack);x.unlink()
    # Reject changed source pixels or importer settings.
    p=tree/(m.WORLD+"NearResourcePaint/Timber.png.meta");old=p.read_bytes();p.write_bytes(old+b"editor rewrite\n");must_fail(m.pack);p.write_bytes(old)
    m.pack(a);m.verify(a)
    with zipfile.ZipFile(a.evidence/"world-product.zip") as z:
        manifest=json.loads(z.read("world-product-manifest.json"))
        assert len(manifest["removed"])==10
        assert all(not n.endswith((".glb",".cs")) for n in z.namelist())
        assert all("blobs/"+k not in z.namelist() for k in manifest["donorBlobs"])
        assert len(z.namelist())==len(set(z.namelist()))
    # A reserialized importer is accepted only with a matching dual-import receipt.
    rel=p.relative_to(tree).as_posix()
    rewritten=old+b"\n# fixture serializer\n";p.write_bytes(rewritten)
    native=a.evidence/"world-importers/native";native.mkdir()
    fake={"textureSettings":json.dumps({str(i):i for i in range(12)}),"width":128,"height":64,"mipLevels":4,
          "textureFileId":2800000,"decodedPixels":"f"*64,"sRGB":True,"mips":True,"filter":"Bilinear",
          "wrapU":"Clamp","wrapV":"Clamp","wrapW":"Clamp","alphaSource":"FromInput","alphaIsTransparency":True,
          "platforms":[dict(name=name,maximumSize=2048,format=-1,compression=0,quality=100,alphaSplit=False,
                            resizeAlgorithm=0,crunch=False,overridden=False) for name in ["DefaultTexturePlatform","Android","iPhone","WebGL","Standalone"]]}
    import re,copy
    receipt=dict(path=rel,commit=a.sha,unityVersion="6000.3.23f1",sourceImage=m.STAGED[rel[:-5]]["sha256"],
                 actualMeta=m.sha(rewritten),canonicalMeta=m.sha(old),guid=re.search(rb"(?m)^guid: ([0-9a-f]+)",old)[1].decode(),
                 referenceGuid="0"*31+"1",actual=copy.deepcopy(fake),reference=copy.deepcopy(fake))
    report=native/"Timber.png.json"
    for mutate in (lambda r:r["reference"].update(decodedPixels="0"*64),
                   lambda r:r["reference"]["platforms"][1].update(overridden=True),
                   lambda r:r.update(sourceImage="0"*64),
                   lambda r:r.update(actualMeta="0"*64),
                   lambda r:r.update(guid="0"*32)):
        invalid=copy.deepcopy(receipt);mutate(invalid);report.write_text(json.dumps(invalid));must_fail(m.pack)
    report.write_text(json.dumps(receipt))
    m.recover_native(a)
    with zipfile.ZipFile(a.evidence/"world-native-generated.zip") as z:
        assert set(m.SPEC["nativeOutputs"])<=set(z.namelist()) and z.read("changed/"+rel)==rewritten
    diffs=json.loads((a.evidence/"world-importers/metadata-differences.json").read_bytes())
    assert diffs[rel]["inputSha256"]==m.sha(old) and diffs[rel]["nativeSha256"]==m.sha(rewritten)
    m.pack(a);m.verify(a)
    with zipfile.ZipFile(a.evidence/"world-product.zip") as z:
        rows=json.loads(z.read("world-product-manifest.json"))
        assert rows["normalizedTextureImporters"]=={rel:receipt}
        assert rows["files"][rel]["gitBlob"]==m.blob(old) and rows["files"][rel]["workingSha256"]==m.sha(rewritten)
    # Failure must be detected even if an unexpected upload is named like a valid blob.
    with zipfile.ZipFile(a.evidence/"world-product.zip","a") as z:z.writestr("blobs/"+("a"*40),"new")
    must_fail(m.verify)
    print("Synthetic pack test passed. No Unity execution or release evidence generated.")
