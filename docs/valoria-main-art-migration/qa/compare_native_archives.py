"""Verify hashes, camera target and Editor viewport of paired native inventory archives."""
import argparse
from collections import Counter
from hashlib import sha256
import json
import re
import struct
import sys
import zipfile
from pathlib import Path

BASE = "d74f1a29d5472e9037d8534142768d4c13667ddd"
PAIR_FIELDS = ("suite", "state", "width", "height", "editorWidth", "editorHeight", "camera",
               "cameraTarget", "unity", "scene", "graphicsDevice", "mode")


def require(condition, message):
    if not condition:
        raise ValueError(message)


def decoded(data):
    return json.loads(data.decode("utf-8-sig"))


def index(archive, source):
    require(len(archive.namelist()) == len(set(archive.namelist())), "Duplicate ZIP member")
    manifest = decoded(archive.read("manifest.json"))
    require(manifest["status"] == "CAPTURED" and manifest["sourceCommit"] == source,
            "Incomplete archive or wrong source commit")
    states = {}
    for suite, run in manifest["runs"].items():
        require(run["exit"] == 0 and not run["missingExpected"], f"Incomplete suite {suite}")
        for entry in run["samples"]:
            key = f"{suite}/{entry['state']}"
            require(key not in states, f"Duplicate sample {key}")
            states[key] = entry
    require(states and {p.removesuffix(".sample.json") for p in archive.namelist()
                       if p.endswith(".sample.json")} == states.keys(), "Mismatched archive coverage")
    return states


def load(archive, source, key, entry):
    sample = decoded(archive.read(key + ".sample.json"))
    state = key.split("/", 1)[1]
    png = archive.read(key + ".png")
    inventory = archive.read(key + ".inventory.json")
    require(sample["sourceCommit"] == source and key == sample["suite"]+"/"+sample["state"] and
            sample["inventory"] == state+".inventory.json" and sample["screenshot"] == state+".png",
            "Sample identity mismatch at "+key)
    require(sha256(png).hexdigest() == entry["screenshotSha256"] == sample["screenshotSha256"] and
            sha256(inventory).hexdigest() == entry["inventorySha256"], "Hash mismatch at "+key)
    require(png[:16] == b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR", "Missing IHDR at "+key)
    size = (sample["width"],sample["height"])
    require(struct.unpack(">II", png[16:24]) == size == (entry["width"],entry["height"]),
            "Render target / PNG dimension mismatch at "+key)
    report = decoded(inventory)
    require(all(report[k] == sample[k] for k in ("sourceCommit","state","unity","scene","frame")) and
            (report["width"],report["height"]) == (sample["editorWidth"],sample["editorHeight"]),
            "Inventory identity or Editor viewport mismatch at "+key)
    cameras = [c for c in report["cameras"] if c["activeInHierarchy"] and c["enabled"] and
               c["path"].split("/")[-1].rsplit("[",1)[0] == sample["camera"]]
    require(len(cameras) == 1 and tuple(cameras[0]["pixelRect"][k] for k in ("width","height")) == size,
            "Source camera viewport mismatch at "+key)
    return sample,report


def paths(tree):
    if isinstance(tree,dict):
        for k,v in tree.items():
            if k in ("assetPath","sourceAssetPath") and v:
                yield v
            else:
                yield from paths(v)
    elif isinstance(tree,list):
        for child in tree:
            yield from paths(child)


def bound_assets(report, retired):
    require(report.get("resourceBindingVersion") == 1, "Candidate lacks versioned resource binding observations")
    result = []
    for bindings, expected in (("graphicBindings","graphics"),("rendererBindings","renderers")):
        def keys(rows):
            return Counter((r["path"],r["component"],r["componentOrdinal"]) for r in rows)
        require(keys(report[bindings]) == keys(report[expected]), "Incomplete "+bindings)
        for row in report[bindings]:
            hits = sorted(retired.intersection(paths(row)))
            if hits:
                result.append({"component": row["path"], "type": row["component"], "ordinal": row["componentOrdinal"],
                               "enabled": row["enabled"], "activeInHierarchy":row["activeInHierarchy"], "assets":hits})
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--candidate-sha", required=True)
    parser.add_argument("--baseline-sha", default=BASE)
    parser.add_argument("--retired", type=Path, required=True,
                        help="JSON list of obsolete Unity asset paths; exclude legitimate in-place replacements")
    args = parser.parse_args()
    require(re.fullmatch("[0-9a-f]{40}", args.candidate_sha) and re.fullmatch("[0-9a-f]{40}",args.baseline_sha) and args.baseline_sha != args.candidate_sha,
            "A distinct exact candidate SHA is required")
    retired = json.loads(args.retired.read_text())
    require(isinstance(retired,list) and all(isinstance(p,str) and p.startswith("Assets/") for p in retired), "Invalid retired path list")
    retired = set(retired)
    failures = 0
    with zipfile.ZipFile(args.baseline) as a, zipfile.ZipFile(args.candidate) as b:
        if args.baseline_sha != BASE:
            origin=decoded(a.read("capture-source.json"))
            require(origin.get("target")=="main" and origin.get("source")==args.baseline_sha and
                    origin.get("verifiedMainRepairPR",0)>0,"Missing verified merged repair provenance")
        left,right = index(a,args.baseline_sha),index(b,args.candidate_sha)
        require(left.keys()==right.keys(),"Unpaired archive states: "+str(sorted(left.keys()^right.keys())))
        for key in sorted(left):
            before,_ = load(a,args.baseline_sha,key,left[key])
            after,report = load(b,args.candidate_sha,key,right[key])
            require(all(before[k]==after[k] for k in PAIR_FIELDS), "Unmatched conditions at "+key)
            hits = bound_assets(report,retired)
            print(json.dumps({"state":key,"renderTarget":[after["width"],after["height"]],
                              "editorViewport":[after["editorWidth"],after["editorHeight"]],"oldBindings":hits}))
            failures += bool(hits)
    return int(bool(failures))


if __name__=="__main__":
    try:
        sys.exit(main())
    except (ValueError,KeyError,TypeError,OSError,zipfile.BadZipFile) as error:
        print(error,file=sys.stderr)
        sys.exit(2)
