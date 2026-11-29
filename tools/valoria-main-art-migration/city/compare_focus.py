"""Compare actual Main vs candidate observations from ValoriaCityFocusCapture."""
import argparse
import json
import math
from pathlib import Path

def equal(a,b,path,tol):
    if type(a) in (int,float) and type(b) in (int,float):
        if not math.isclose(a,b,abs_tol=tol,rel_tol=0):raise ValueError(f"{path}: {a} != {b}")
    elif isinstance(a,dict) and isinstance(b,dict):
        if a.keys()!=b.keys():raise ValueError(path+" keys")
        for key in a:equal(a[key],b[key],path+"."+key,tol)
    elif isinstance(a,list) and isinstance(b,list):
        if len(a)!=len(b):raise ValueError(path+" count")
        for i,(x,y) in enumerate(zip(a,b)):equal(x,y,path+f"[{i}]",tol)
    elif type(a)!=type(b) or a!=b:raise ValueError(f"{path}: {a!r} != {b!r}")

def read(p):return json.loads(p.read_text(encoding="utf-8-sig"))

def compare(base,candidate,expected,baseline_sha="d74f1a29d5472e9037d8534142768d4c13667ddd"):
    results={}
    if {p.name for p in base.glob("*.city-focus.json")}!={p.name for p in candidate.glob("*.city-focus.json")}:raise ValueError("Different focus frame sets")
    for f in sorted(base.glob("*.city-focus.json")):
        a=read(f);b=read(candidate/f.name)
        if a["sourceCommit"]!=baseline_sha or b["sourceCommit"]!=expected:raise ValueError("Unexpected commit "+f.name)
        for k in ("sample","scene","unity","selected","status","bastion","editorWidth","editorHeight","targetWidth","targetHeight","world","ready","camera","view","projection","pixelRect","orthographicSize","fov","orthographic"):
            equal(a[k],b[k],f.name+"."+k,1e-5)
        def byid(j):return {v["id"]:v for v in j["buildings"]}
        aa,bb=byid(a),byid(b)
        if aa.keys()!=bb.keys():raise ValueError("Different building identifiers")
        for key,x in aa.items():
            y=bb[key]
            for k in ("level","target","framed","viewportProjection","freeViewport","colliders"):
                equal(x[k],y[k],f.name+"."+key+"."+k,1e-5)
            order=lambda p:(p["x"],p["y"],p["z"])
            equal(sorted(x["actualFocusPoints"],key=order),sorted(y["actualFocusPoints"],key=order),f.name+"."+key+".corners",1e-5)
        if a["sample"].startswith("real-unity-contract-"):
            filename=a["sample"]+".picks.json"
            v,w=read(base/filename),read(candidate/filename)
            for frame,picks in [(a,v),(b,w)]:
                if (picks["sourceCommit"],picks["frame"],picks["sample"],picks["width"],picks["height"])!=(frame["sourceCommit"],frame["frame"],frame["sample"],frame["targetWidth"],frame["targetHeight"]):
                    raise ValueError("Unmatched canonical pick source "+filename)
            for name in ("camera","scene","width","height","sample","rays"):equal(v[name],w[name],filename+"."+name,1e-5)
        results[f.name]={"buildings":sorted(aa),"bastion":a["bastion"]}
    if not results:raise ValueError("No native focus evidence found")
    return results

if __name__=="__main__":
    p=argparse.ArgumentParser()
    for k in ("baseline","candidate","output"):p.add_argument(k,type=Path)
    p.add_argument("sha")
    a=p.parse_args();a.output.write_text(json.dumps(compare(a.baseline,a.candidate,a.sha),indent=2)+"\n")
