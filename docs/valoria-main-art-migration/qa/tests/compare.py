"""Compare the original Main NUnit outcomes and full historic snapshots with the integration."""
import argparse
import xml.etree.ElementTree as ET
from pathlib import Path
from run import BASE, NAME_CASE, NAME_REVIEWED, digest, need, read, write
from council_check import verify_result


def checked_cases(suite,xml):
    need(suite.get("cases") and digest(xml)==suite["xmlSha256"],"Missing or changed "+xml.name)
    rows={row["id"]:row for row in suite["cases"]}
    cases=ET.parse(xml).findall(".//test-case")
    outcomes={case.attrib["fullname"]:case.get("result") for case in cases}
    need(len(rows)==len(suite["cases"])==len(cases)==len(outcomes) and
         {key:row["result"] for key,row in rows.items()}==outcomes,
         "NUnit case list differs from "+xml.name)
    return rows


def compare_cases(mode,old,new,reviewed):
    differences={}
    additions={}
    if reviewed:
        need(mode=="EditMode" and reviewed=={NAME_CASE:NAME_REVIEWED} and NAME_CASE in new,
             "Unexpected or absent reviewed NUnit case")
    for key in sorted(old.keys()|new.keys()):
        left,right=old.get(key),new.get(key)
        if left and right and left["result"]==right["result"]=="Passed":
            continue
        if (key in reviewed
                and left is None and right and right["result"]=="Passed"):
            additions[key]=right
        else:
            differences[key]={"baseline":left,"candidate":right}
    return differences,additions


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for key in ("baseline","candidate","output"):p.add_argument("--"+key,required=True,type=Path)
    p.add_argument("--baseline-sha",default=BASE)
    args=p.parse_args(); sources=[read(d/"manifest.json") for d in (args.baseline,args.candidate)]
    base,candidate=sources
    if args.baseline_sha!=BASE:
        import re
        origin=read(args.baseline/"capture-source.json")
        need(re.fullmatch(r"[0-9a-f]{40}",args.baseline_sha) and origin.get("source")==args.baseline_sha
             and origin.get("target")=="main" and origin.get("verifiedMainRepairPR",0)>0,
             "Repaired Main baseline requires its verified merge receipt")
    need(base["source"]==args.baseline_sha and candidate["source"]!=args.baseline_sha and
         base["contractSha256"]==candidate["contractSha256"],"Unmatched source or test contract.")
    result={"baseline":base["source"],"candidate":candidate["source"],"suites":{},"historical":{},"reviewedAdditions":{}}
    for mode in ("EditMode","PlayMode"):
        maps=[]
        for directory,receipt in zip((args.baseline,args.candidate),sources):
            suite=receipt["runs"][mode]
            maps.append(checked_cases(suite,directory/(mode+".xml")))
        old,new=maps
        reviewed=candidate["runs"][mode].get("reviewedAdditionalCases",{})
        result["suites"][mode],result["reviewedAdditions"][mode]=compare_cases(mode,old,new,reviewed)
    council=[]
    for directory,receipt in zip((args.baseline,args.candidate),sources):
        focused=receipt["runs"]["PlayMode"].get("activeCanvasCouncil")
        if focused:
            need(verify_result(directory/"PlayMode-council.xml")==focused,"Council result differs from its XML")
        council.append(focused)
    if args.baseline_sha!=BASE:
        need(all(council),"Missing active council verification for repaired Main or candidate")
    if any(council):
        expected=lambda r: (r["case"],r["result"]) if r else None
        result["council"]={"baseline":council[0],"candidate":council[1],"equal":expected(council[0])==expected(council[1])}
    for version in ("v2","v3"):
        states=[]
        for directory,receipt in zip((args.baseline,args.candidate),sources):
            path=directory/"historical"/version/"reopened.json"
            need(digest(path)==receipt["runs"]["historical"]["states"][version],"Historical receipt differs.")
            states.append(read(path))
        left,right=states
        result["historical"][version]={"equal":left==right,
            "differentTopLevelFields":sorted(k for k in left.keys()|right.keys() if (k not in left or k not in right or left[k]!=right[k]))}
    geography=[]
    for directory,receipt in zip((args.baseline,args.candidate),sources):
        capture=receipt["runs"]["geography"]
        need(capture["passed"] and set(capture["files"])=={"grid.bin","routes.bin"},"Incomplete geography evidence.")
        for name,expected in capture["files"].items():
            need(digest(directory/"geography"/name)==expected,"Changed geography bytes: "+name)
        geography.append(capture)
    result["geography"]={"equal":geography[0]==geography[1],"main":geography[0],"candidate":geography[1]}
    result["passed"]=(base["status"]==candidate["status"]=="VERIFIED" and
                      result.get("council",{}).get("equal",True) and result["geography"]["equal"] and not any(result["suites"].values()) and all(x["equal"] for x in result["historical"].values()))
    need(not args.output.exists(),"Use a fresh comparison output.")
    write(args.output,result)
    return 0 if result["passed"] else 1


if __name__=="__main__":raise SystemExit(main())
