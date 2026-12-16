"""Compare private player observations captured with matching browser and measurement settings."""
import argparse
import re
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path
from webgl_player import read, digest, need, write


# Private Main delivery authenticated by run 46878973860, attempt 1 (Council PR 202).
REFERENCE_SHA="bc4c367300dfec18661887ece3fc5796dfe6b2af"
REFERENCE_MANIFEST="10cd7057f5b795175eb2263c82306029234f58a467309e833d726a54d0f3efd5"


def observe_reference(package, output, engine):
    manifest=package/"manifest.json"
    need(digest(manifest)==REFERENCE_MANIFEST and read(manifest)["source"]==REFERENCE_SHA,
         "Original private Main package is missing or changed")
    output.parent.mkdir(parents=True,exist_ok=True)
    copy=output.parent/"manifest.json"
    if copy.exists():
        need(digest(copy)==REFERENCE_MANIFEST,"Stored reference manifest changed")
    else:
        shutil.copyfile(manifest,copy)
    env=os.environ.copy()
    # The current driver locates the actual name field on each presentation.
    env.pop("VALORIA_QA_INTEGRATED_NAME_LAYOUT",None)
    subprocess.run([sys.executable,str(Path(__file__).with_name("webgl_player.py")),
                    "--engine",engine,"--package",str(package),"--source",REFERENCE_SHA,
                    "--output",str(output)],env=env,check=True)


def inspect(folder):
    r=read(folder/"playtest.json")
    need(r["status"]=="OBSERVED","An unfinished exercise cannot be compared")
    sibling=folder.parent/"manifest.json"
    need(digest(sibling)==r["packageManifestSha256"] and read(sibling)["source"]==r["source"],
         "Missing or mismatched sibling package manifest")
    for phase,session in r["sessions"].items():
        for point in session["checkpoints"]:
            need(digest(folder/(phase+"-"+point["label"]+".png"))==point["screenshotSha256"], "Screenshot changed")
        for name,m in session["measurements"].items():
            if isinstance(m,dict):
                need(digest(folder/(phase+"-"+name+"-draws.json"))==m["rawSha256"],"Draw data changed")
    return r


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for label in ("main","candidate","output"):p.add_argument("--"+label,required=True,type=Path)
    p.add_argument("--baseline-sha", default="d74f1a29d5472e9037d8534142768d4c13667ddd")
    p.add_argument("--observe-reference-package",type=Path)
    p.add_argument("--engine",choices=("chromium","webkit"))
    p.add_argument("--candidate-sha",required=True);args=p.parse_args()
    if args.observe_reference_package:
        need(args.baseline_sha==REFERENCE_SHA and args.engine,"Unexpected remeasurement source or engine")
        observe_reference(args.observe_reference_package,args.main,args.engine)
    elif args.baseline_sha != "d74f1a29d5472e9037d8534142768d4c13667ddd":
        receipt = json.loads((args.main.parent / "capture-source.json").read_text(encoding="utf-8-sig"))
        need(re.fullmatch(r"[0-9a-f]{40}", args.baseline_sha)
             and receipt.get("target") == "main" and receipt.get("source") == args.baseline_sha
             and receipt.get("verifiedMainRepairPR") == 202,
             "Missing provenance for the verified merge of Council PR 202")

    base,candidate=(inspect(d) for d in (args.main,args.candidate))
    need(base["source"]==args.baseline_sha and
         base["source"]!=args.candidate_sha==candidate["source"],"Wrong baseline or candidate SHA")
    need(all(base[k]==candidate[k] for k in ("driverSha256","observerSha256","browserSha256","playwright","softwareRequested")),
         "Driver, browser or measurement settings differ")
    engine=base.get("engine","chromium")
    need(engine==candidate.get("engine","chromium"),"Different browser engines")
    result={"main":base["source"],"candidate":candidate["source"],"engine":engine,"metrics":{}}
    for phase in ("fresh","reopened"):
        before,after=(r["sessions"][phase] for r in (base,candidate))
        if engine=="chromium":
            need(before["gpu"]==after["gpu"] and before["gpu"],"Different or unidentified GPU")
        else:
            need(before["browserVersion"]==after["browserVersion"],"Desktop WebKit versions or user agents differ")
        observed=[[(cp["label"],cp["state"]["inWorld"],cp["state"]["sawmill"],cp["playerName"])
                   for cp in s["checkpoints"]] for s in (before,after)]
        need(observed[0]==observed[1],"Player checkpoint or progression mismatch")
        result["metrics"][phase]={"gpu":before["gpu"]}
        metrics=result["metrics"][phase]
        def add(label,old,new):metrics[label]={"main":old,"candidate":new,"delta":new-old}
        for key in ("browserStartToReadyMs","pageEntryToReadyAfterDOMMs"):
            add(key,before[key],after[key])
        need(before["measurements"].keys()==after["measurements"].keys(),"Different measured activities")
        for name,old in before["measurements"].items():
            new=after["measurements"][name]
            if isinstance(old,(int,float)):add(name,old,new);continue
            for key in ("drawBearingIntervalsPerSecond","medianCoreDrawCallsPerDrawBearingInterval"):
                add(name+"."+key,old[key],new[key])
            for key in sorted(old["chromiumHeapUsageInBytes"].keys() & new["chromiumHeapUsageInBytes"].keys()):
                add(name+".chromiumHeapBytes."+key,old["chromiumHeapUsageInBytes"][key],new["chromiumHeapUsageInBytes"][key])
    need(not args.output.exists(),"Select a fresh output")
    write(args.output,result)


if __name__=="__main__":main()
