"""Compare the original Main NUnit outcomes and full historic snapshots with the integration."""
import argparse
from pathlib import Path
from run import BASE, digest, need, read, write


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for key in ("baseline","candidate","output"):p.add_argument("--"+key,required=True,type=Path)
    args=p.parse_args(); sources=[read(d/"manifest.json") for d in (args.baseline,args.candidate)]
    base,candidate=sources
    need(base["source"]==BASE and candidate["source"]!=BASE and
         base["contractSha256"]==candidate["contractSha256"],"Unmatched source or test contract.")
    result={"baseline":base["source"],"candidate":candidate["source"],"suites":{},"historical":{}}
    for mode in ("EditMode","PlayMode"):
        maps=[]
        for directory,receipt in zip((args.baseline,args.candidate),sources):
            suite=receipt["runs"][mode]
            need(suite.get("cases") and digest(directory/(mode+".xml"))==suite["xmlSha256"],"Missing or changed "+mode+" evidence.")
            maps.append({row["id"]:row for row in suite["cases"]})
        old,new=maps
        result["suites"][mode]={id:{"baseline":old.get(id),"candidate":new.get(id)} for id in sorted(old.keys()|new.keys())
                                if id not in old or id not in new or old[id]["result"]!="Passed" or new[id]["result"]!="Passed"}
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
                      result["geography"]["equal"] and not any(result["suites"].values()) and all(x["equal"] for x in result["historical"].values()))
    need(not args.output.exists(),"Use a fresh comparison output.")
    write(args.output,result)
    return 0 if result["passed"] else 1


if __name__=="__main__":raise SystemExit(main())
