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

def match_focus_points(a,b,path,tol=1e-5):
    """Require a one-to-one match of unordered geometric points at the SAME tolerance.

    Sorting float coordinates can swap two points with nearly equal x and very
    different y/z. Match the multiset instead; no point may be reused, dropped,
    averaged or moved. The per-axis absolute tolerance is the original one.
    """
    if len(a)!=len(b):raise ValueError(path+" count")
    def point(p):
        if not isinstance(p,dict) or set(p)!={"x","y","z"} or any(
            type(p[k]) not in (int,float) or not math.isfinite(p[k]) for k in ("x","y","z")):
            raise ValueError(path+" invalid focus point")
        return tuple(p[k] for k in ("x","y","z"))
    left,right=list(map(point,a)),list(map(point,b))
    edges=[[j for j,y in enumerate(right) if all(math.isclose(u,v,abs_tol=tol,rel_tol=0)
        for u,v in zip(x,y))] for x in left]
    owners={}
    def assign(i,seen):
        for j in edges[i]:
            if j in seen:continue
            seen.add(j)
            if j not in owners or assign(owners[j],seen):
                owners[j]=i
                return True
        return False
    for i in sorted(range(len(left)),key=lambda i:(len(edges[i]),i)):
        if not assign(i,set()):
            raise ValueError(path+f" no one-to-one match for point {i}: {left[i]!r}; tolerance={tol}")
    return sorted((i,j) for j,i in owners.items())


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
            match_focus_points(x["actualFocusPoints"],y["actualFocusPoints"],f.name+"."+key+".corners",1e-5)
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
