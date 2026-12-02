"""Verify private city-contract directories before comparing the actual camera, picks and portraits."""
import argparse
import hashlib
import json
from pathlib import Path
import re
from PIL import Image
from compare_focus import compare as focus
from compare_portraits import compare as portraits

STANDALONE_MODE="Unity Windows standalone; actual framebuffer; disposable fixture save"

def qa_module(name):
    import importlib.util
    directory=Path(__file__).resolve().parent
    path=directory.parents[2]/"docs/valoria-main-art-migration/qa/native/city-contract"/(name+".py")
    spec=importlib.util.spec_from_file_location("city_qa_"+name,path)
    module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module)
    return module

def story_module():
    return qa_module("narrative_quiet")

BASE="d74f1a29d5472e9037d8534142768d4c13667ddd"
IDS=("overview","bastion","sawmill","barracks","granary","stoneworks")
SIZES=("390x844","844x390")
STATES={f"real-unity-contract-{n}-{i}-{s}" for n in range(1,6) for i in IDS for s in SIZES}
def read(p):return json.loads(p.read_text(encoding="utf-8-sig"))
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def checked(directory,sha):
    m=read(directory/"manifest.json")
    if m["status"]!="CAPTURED" or m["sourceCommit"]!=sha or set(m["runs"])!={"city-contract"}:raise ValueError("Unverified city-contract capture")
    run=m["runs"]["city-contract"];folder=directory/"city-contract"
    if run["exit"] or run["missingExpected"] or {r["state"] for r in run["samples"]}!=STATES or len(run["samples"])!=len(STATES):
        raise ValueError("City matrix incomplete")
    seen=set();pics=set()
    for r in run["samples"]:
        s=r["state"]
        for suffix,k in [(".city-focus.json","cityFocusSha256"),(".picks.json","pickSha256"),(".png","screenshotSha256"),(".inventory.json","inventorySha256")]:
            if digest(folder/(s+suffix))!=r[k]:raise ValueError("Evidence changed "+s+suffix)
        f=read(folder/(s+".city-focus.json"));sample=read(folder/(s+".sample.json"))
        with Image.open(folder/(s+".png")) as image:
            if image.size!=(r["width"],r["height"]) or image.size!=(sample["width"],sample["height"]):raise ValueError("Full screenshot size mismatch "+s)
            image.verify()
        if len(f["buildings"])!=len(IDS)-1 or {v["id"] for v in f["buildings"]}!=set(IDS[1:]):raise ValueError("Missing city building in focus frame "+s)
        if not (sample["sourceCommit"]==sha==f["sourceCommit"] and sample["state"]==s==f["sample"] and sample["frame"]==f["frame"] and sample["scene"]==f["scene"] and sample["screenshotSha256"]==r["screenshotSha256"]):
            raise ValueError("Screenshot not from observed scene/frame "+s)
        for k in ["vigilia","royal"]:
            row=run["portraits"][s+"/"+k];file=row["json"]
            if Path(file).name!=file or file in seen or digest(folder/"portraits"/file)!=row["sha256"]:raise ValueError("Portrait evidence changed")
            seen.add(file)
            observed=read(folder/"portraits"/file)
            if (observed["kind"],observed["sha"],observed["sample"],observed["frame"],observed["scene"],observed["selection"])!=(k,sha,s,f["frame"],f["scene"],f["selected"] or ""):
                raise ValueError("Mismatched portrait scene or selection "+s)
            if observed["visible"]:
                png=row["png"]
                if Path(png).name!=png or png!=observed["framePng"] or digest(folder/"portraits"/png)!=row["pngSha256"]:raise ValueError("Portrait PNG changed")
                pics.add(png)
    if not pics or seen!={p.name for p in (folder/"portraits").glob("*.json")} or pics!={p.name for p in (folder/"portraits").glob("*.png")}:raise ValueError("Unexpected/missing native portrait artifacts")
    if m.get("mode") == STANDALONE_MODE:
        log=directory/"city-contract.log"
        if digest(log)!=run["focusTrace"]["logSha256"]:
            raise ValueError("Changed native narrative/focus log")
        frames={state:read(folder/(state+".city-focus.json")) for state in STATES}
        qa_module("interior_coverage").verify_receipt(folder,frames,run)
        if story_module().narrative_quiet_trace(log.read_text(encoding="utf-8-sig"),frames)!=run.get("narrativeQuietTrace"):
            raise ValueError("Narrative trace does not match the observed native log")
    return folder,m

def compare(a,b,sha,baseline_sha=BASE,focus_output=None):
    if not re.fullmatch("[0-9a-f]{40}",sha) or not re.fullmatch("[0-9a-f]{40}",baseline_sha) or sha==baseline_sha:raise ValueError("Expected distinct exact candidate SHA")
    if baseline_sha!=BASE:
        provenance=read(a/"capture-source.json")
        if (provenance.get("source")!=baseline_sha or provenance.get("target")!="main" or
                not isinstance(provenance.get("verifiedMainRepairPR"),int) or provenance["verifiedMainRepairPR"]<1):
            raise ValueError("Missing verified council merge provenance")
    a,am=checked(a,baseline_sha);b,bm=checked(b,sha)
    for k in ("cityProbeSha256","driverSha256","launcherSha256","probeSha256","projectVersion"):
        if am[k]!=bm[k]:raise ValueError("Unmatched measurement configuration "+k)
    if am["runs"]["city-contract"]["measurementInputs"]!=bm["runs"]["city-contract"]["measurementInputs"]:raise ValueError("Measurement kit differs")
    for state in STATES:
        x=read(a/(state+".sample.json"));y=read(b/(state+".sample.json"))
        for k in ("suite","state","camera","scene","unity","graphicsDevice","width","height","editorWidth","editorHeight","mode"):
            if x[k]!=y[k]:raise ValueError("Unmatched measurement "+state+"/"+k)
    proof={"baseline":baseline_sha,"candidate":sha}
    if am.get("mode")==STANDALONE_MODE or bm.get("mode")==STANDALONE_MODE:
        if am.get("mode")!=bm.get("mode"):
            raise ValueError("Unmatched measurement mode")
        proof["narrative"]=story_module().compare_narrative(am["runs"]["city-contract"]["narrativeQuietTrace"],
                                             bm["runs"]["city-contract"]["narrativeQuietTrace"])
    proof["focusAndPicks"]=focus(a,b,sha,baseline_sha)
    if focus_output is not None:
        with focus_output.open("x",encoding="utf-8") as f:
            json.dump(dict(proof,status="FOCUS_AND_PICKS_ONLY"),f,indent=2)
            f.write("\n")
    proof["portraits"]=portraits(a/"portraits",b/"portraits",sha,STATES,baseline_sha)
    return proof
if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    for key in ("baseline","candidate","output"):parser.add_argument(key,type=Path)
    parser.add_argument("sha")
    parser.add_argument("--baseline-sha",default=BASE)
    parser.add_argument("--focus-output",type=Path)
    args=parser.parse_args()
    if args.output.exists():parser.error("Use a fresh report path")
    report=compare(args.baseline,args.candidate,args.sha,args.baseline_sha,args.focus_output)
    args.output.write_text(json.dumps(report,indent=2)+"\n")
