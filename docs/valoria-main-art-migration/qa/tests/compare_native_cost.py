"""Compare matched Editor samples, retaining unavailable measurements and capture-method differences."""
import argparse
import re
import hashlib
import json
from pathlib import Path
from statistics import median
from math import ceil

STATES=[f"{view}-{cycle}" for cycle in range(3) for view in ("city","world")]
HARDWARE=("scene","unity","environment","device","api","driver","qualityLevel","vSync","targetFPS",
          "width","height","editorWidth","editorHeight","explicitCameraRender","frameTimingsEnabled",
          "graphicsPipeline","cpu","cpuCount","ramMB","videoRamMB")


def need(ok,message):
    if not ok:raise ValueError(message)


def load(folder,rev):
    receipt=json.loads((folder/"manifest.json").read_text(encoding="utf-8-sig"))
    need(receipt["source"]==rev,"Wrong regression source")
    proof=receipt["runs"]["native-frame-costs"]
    need(proof["passed"] and set(proof["states"])==set(STATES),"Incomplete measurement receipt")
    result={}
    for state in STATES:
        raw=(folder/"native-frame-costs"/(state+".json")).read_bytes()
        need(hashlib.sha256(raw).hexdigest()==proof["states"][state],"Changed source observation "+state)
        r=json.loads(raw.decode("utf-8-sig"));frames=r["frames"]
        need(r["source"]==rev and r["state"]==state and len(frames)==48,"Capture identity mismatch")
        need(len({f["unityFrame"] for f in frames})==len(frames),"Duplicate frame index")
        need(all(f["targetRenders"]==1 for f in frames),"Unmatched frame-to-camera cadence "+state)
        need(all(f["drawCalls"]>0 for f in frames),"Missing valid editor draw counter "+state)
        result[state]=r
    return proof["observerSha256"],result


def summary(values):
    values=sorted(x for x in values if x>=0)
    if not values:return {"samples":0}
    return {"samples":len(values),"median":median(values),"p95":values[ceil(.95*len(values))-1]}


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for name in ("main","candidate","output"):p.add_argument("--"+name,type=Path,required=True)
    p.add_argument("--baseline-sha", default="d74f1a29d5472e9037d8534142768d4c13667ddd")
    p.add_argument("--source",required=True);args=p.parse_args()
    if args.baseline_sha != "d74f1a29d5472e9037d8534142768d4c13667ddd":
        receipt = json.loads((args.main / "capture-source.json").read_text(encoding="utf-8-sig"))
        need(re.fullmatch(r"[0-9a-f]{40}", args.baseline_sha)
             and receipt.get("target") == "main" and receipt.get("source") == args.baseline_sha
             and receipt.get("verifiedMainRepairPR") == 202,
             "Missing provenance for the verified merge of Council PR 202")

    need(args.source!=args.baseline_sha and not args.output.exists(),"Use the distinct candidate and fresh output")
    a,main=load(args.main,args.baseline_sha);b,candidate=load(args.candidate,args.source)
    need(a==b,"Observer differs")
    result={"main":args.baseline_sha,"candidate":args.source,"observerSha256":a,"states":{}}
    for state in STATES:
        left,right=main[state],candidate[state]
        need(all(left[k]==right[k] for k in HARDWARE),"Capture conditions differ at "+state)
        row={};result["states"][state]=row
        for side,r in (("main",left),("candidate",right)):
            s={k:summary([f[k] for f in r["frames"]]) for k in
               ("loopIntervalMs","cpuFrameMs","gpuFrameMs","targetCameraGpuMs","drawCalls","setPass","batches","triangles")}
            s.update({k:r[k] for k in ("before","after","enterPlayToReadyMs","navigationToCameraReadyMs")})
            row[side]=s
        row["medianDelta"]={k:row["candidate"][k]["median"]-v["median"] for k,v in row["main"].items()
                            if isinstance(v,dict) and "median" in v and "median" in row["candidate"][k]}
    args.output.write_text(json.dumps(result,indent=2),encoding="utf-8")


if __name__=="__main__":main()
