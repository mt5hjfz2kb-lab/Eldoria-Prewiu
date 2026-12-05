"""Read every tracked Assets/Packages meta from the exact immutable Git tree."""
import hashlib,json,re,subprocess
from collections import Counter
from pathlib import Path
DATA=json.loads(Path("composition-dependencies.json").read_bytes())
def git(*a):
    return subprocess.check_output(["git","-C","scan.git",*a])
tree=git("ls-tree","-r","-z",DATA["base"],"Unity/Assets","Unity/Packages")
paths={}
for row in tree.split(b"\0"):
    if not row: continue
    info,p=row.split(b"\t",1)
    if p.endswith(b".meta"):
        h=info.split()[2].decode()
        paths[p.decode()]=h
p=subprocess.Popen(["git","-C","scan.git","cat-file","--batch","--buffer","--batch-all-objects"],stdout=subprocess.PIPE)
want=set(paths.values()); guids={}
with p.stdout as rs:
    while line:=rs.readline():
        h,typ,size=line.strip().decode().split()
        if int(size)>10_000_000: raise RuntimeError("unexpected oversized local object")
        obj=rs.read(int(size)); assert rs.read(1)==b"\n"
        if h in want:
            assert typ=="blob" and len(obj)==int(size) and hashlib.sha1(f"blob {size}\0".encode()+obj).hexdigest()==h
            m=re.findall(rb"^guid:[ \t]*([0-9a-f]{32})[ \t\r]*$",obj,re.M)
            assert len(m)==1,(h,m)
            guids[h]=m[0].decode()
assert p.wait()==0 and guids.keys()==want
g=Counter(guids[h] for h in paths.values())
f=DATA["proposedFolder"]
new={f["guid"]}|{a["guid"] for a in DATA["newAssets"]}
assert len(new)==len(DATA["newAssets"])+1
assert not new.intersection(g)
assert f["destination"] not in paths
assert all(a["destination"]+".meta" not in paths for a in DATA["newAssets"])
print(json.dumps({"base":DATA["base"],"metadataPaths":len(paths),"metadataBlobs":len(guids),"proposedGuidCollisions":0,"collisionsExistingNotNew":sum(x>1 for x in g.values()),"proposedFolderAbsent":True,"proposedFiles":len(new),"unityCompiled":False},indent=2))
