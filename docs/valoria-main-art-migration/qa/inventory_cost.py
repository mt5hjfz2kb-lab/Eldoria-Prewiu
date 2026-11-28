"""Summarize editor residency and projected UGUI rectangle overlap from observed native frames."""
import argparse
from collections import Counter
import json
from pathlib import Path
from math import ceil
import zipfile
from compare_native_archives import index, load, require


def inspect(sample,report):
    canvases={c["path"] for c in report["canvases"] if c["enabled"] and c["activeInHierarchy"]}
    width,height=sample["width"],sample["height"]
    # Scan a fixed 96x96 grid of cell centres against the four corners of each projected RectTransform.
    side=96
    start_end=[[0]*(side+1) for _ in range(side)]
    contributing=[]
    for g in report["graphics"]:
        if not (g["enabled"] and g["activeInHierarchy"] and not g["culled"] and g["canvas"] in canvases):
            continue
        corners=g["screenCorners"]
        if len(corners)!=4:continue
        edges=list(zip(corners,corners[1:]+corners[:1]))
        hit=False
        for j,line in enumerate(start_end):
            y=(j+.5)*height/side
            intersections=sorted(a["x"]+(y-a["y"])*(b["x"]-a["x"])/(b["y"]-a["y"])
                  for a,b in edges if min(a["y"],b["y"])<=y<max(a["y"],b["y"]))
            if len(intersections)!=2:continue
            lo=max(0,ceil(intersections[0]*side/width-.5));hi=min(side,ceil(intersections[1]*side/width-.5))
            if hi>lo:
                line[lo]+=1;line[hi]-=1;hit=True
        if hit:contributing.append(g["path"])
    counts=Counter()
    for row in start_end:
        n=0
        for change in row[:-1]:
            n+=change;counts[n]+=1
    components=report["loadedEditorObjects"]
    ids={r["instanceId"] for r in components}
    require(len(ids)==len(components),"Duplicate resident object instance")
    resident=Counter();attributed=Counter()
    for r in components:
        resident[r["kind"]]+=r["runtimeBytes"]
        if r["assetPath"].startswith("Assets/"):attributed[r["kind"]]+=r["runtimeBytes"]
    return {"renderTarget":[width,height],"editor":[report["width"],report["height"]],
            "contributingUGUIRects":len(contributing),"sampleGrid":[side,side],
            "overlappingRectCounts":dict(sorted(counts.items())),
            "meanRectsPerScreenSample":sum(v*k for k,v in counts.items())/(side*side),
            "editorResidentObjectCount":len(ids),"editorResidentBytesByKind":dict(resident),
            "projectAssetResidentBytesByKind":dict(attributed)}


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("archive",type=Path);p.add_argument("--source",required=True);p.add_argument("--output",type=Path,required=True)
    args=p.parse_args();require(not args.output.exists(),"Output exists")
    states={}
    with zipfile.ZipFile(args.archive) as archive:
        for key,entry in index(archive,args.source).items():
            states[key]=inspect(*load(archive,args.source,key,entry))
    args.output.write_text(json.dumps({"source":args.source,"states":states},indent=2),encoding="utf-8")


if __name__=="__main__":main()
