"""Compare isolated portrait frames and unchanged functional inputs from actual runs."""
import argparse
import json
import math
from pathlib import Path
from PIL import Image,ImageChops
from compare_focus import equal

def read(path):return json.loads(path.read_text(encoding="utf-8-sig"))
def records(folder,sha):
    found={}
    for path in sorted(folder.glob("*.json")):
        row=read(path)
        if "selection" not in row or "framePng" not in row:continue
        if row["sha"]!=sha:raise ValueError("Unexpected portrait source "+str(path))
        key=tuple(row[k] for k in ("sample","kind","selection","key","bastion","sawmill","barracks","granary","stoneworks","visible"))
        if key in found:raise ValueError("Duplicate portrait observation "+str(key))
        found[key]=row
    return found

def examine(folder,row):
    image=Image.open(folder/row["framePng"]).convert("RGBA")
    if image.size!=(row["width"],row["height"]):raise ValueError("Wrong raw portrait dimensions")
    if row["kind"]=="vigilia":
        mask=image.getchannel("A").point(lambda v:255 if v>12 else 0)
    else:
        rgb=image.convert("RGB");back=Image.new("RGB",image.size,rgb.getpixel((0,0)))
        mask=ImageChops.difference(rgb,back).convert("L").point(lambda v:255 if v>8 else 0)
    bounds=mask.getbbox()
    if not bounds:raise ValueError("Empty portrait "+row["framePng"])
    return {"pixels":mask.histogram()[255],"bbox":bounds,"image":row["framePng"]}

def compare(a,b,sha,samples,baseline_sha="d74f1a29d5472e9037d8534142768d4c13667ddd"):
    if len(sha)!=40 or sha==baseline_sha:raise ValueError("Expected exact distinct candidate SHA")
    left=records(a,baseline_sha);right=records(b,sha)
    if not left or left.keys()!=right.keys():raise ValueError("Unmatched state records: "+str(left.keys()^right.keys()))
    observed={row["sample"] for row in left.values()}
    missing=set(samples)-observed
    if set(samples)!=observed:raise ValueError("Missing native portrait scenarios "+str(sorted(missing)))
    results=[]
    for key,original in left.items():
        candidate=right[key]
        for k in ("presenterPresent","imagePresent","uv","visible","targetActive","raycastTarget","scene","rect","corners","width","height","mask","orthographic"):
            equal(original[k],candidate[k],str(key)+"."+k,1e-5)
        proof={"sample":key[0],"kind":key[1],"selection":key[2],"visible":key[-1]}
        if original["visible"]:
            # Preview stages are 10 km below the world in both Main cameras.
            # The float32 ulp at that origin is ~0.001 world unit.
            equal(original["view"],candidate["view"],str(key)+".view",.002)
            equal(original["projection"],candidate["projection"],str(key)+".projection",1e-5)
            proof["main"]=examine(a,original);proof["candidate"]=examine(b,candidate)
            x,y,mx,my=proof["candidate"]["bbox"]
            if key[1]=="vigilia" and min(x,y,candidate["width"]-mx,candidate["height"]-my)<6:
                raise ValueError("Painted Vigilia portrait clipped "+str(key))
        results.append(proof)
    return results

if __name__=="__main__":
    p=argparse.ArgumentParser()
    for key in ("baseline","candidate","required_samples","output"):p.add_argument(key,type=Path)
    p.add_argument("sha");x=p.parse_args()
    x.output.write_text(json.dumps(compare(x.baseline,x.candidate,x.sha,read(x.required_samples)),indent=2)+"\n")
