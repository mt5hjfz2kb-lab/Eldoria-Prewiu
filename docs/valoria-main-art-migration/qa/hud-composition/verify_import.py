"""Check proposed import on a real, clean candidate checkout; no writes."""
import hashlib, json, pathlib, re, subprocess, sys
HERE = pathlib.Path(__file__).resolve().parent
def blob(path):
    b = path.read_bytes()
    return hashlib.sha1(f"blob {len(b)}\0".encode()+b).hexdigest()
def main():
    root=pathlib.Path(sys.argv[1]).resolve()
    data=json.loads((HERE/"composition-dependencies.json").read_text())
    actual=subprocess.check_output(["git","-C",str(root),"rev-parse","HEAD"],text=True).strip()
    if actual!=data["base"]: raise SystemExit("wrong base: "+actual)
    if subprocess.check_output(["git","-C",str(root),"status","--porcelain","-z","--untracked-files=all"]):
        raise SystemExit("checkout not clean; do not adopt assets")
    tracked=subprocess.check_output(["git","-C",str(root),"ls-files","-z"],text=True).split("\0")
    guids={}
    for rel in tracked:
        if not rel.startswith(("Unity/Assets/","Unity/Packages/")) or not rel.endswith(".meta"): continue
        p=root/rel
        match=re.search(r"^guid:\s*([0-9a-f]{32})\s*$",p.read_text(encoding="utf-8-sig"),re.M)
        if not match: raise SystemExit("invalid metadata: "+rel)
        guids.setdefault(match.group(1),[]).append(rel)
    errors=[]
    for a in data["newAssets"]:
        dest=root/a["destination"]
        if dest.exists() or pathlib.Path(str(dest)+".meta").exists(): errors.append("destination already exists: "+a["destination"])
        if a["guid"] in guids: errors.append("GUID already present: "+str(guids[a["guid"]]))
        folder=pathlib.Path(str(dest.parent)+".meta")
        if not folder.is_file(): errors.append("folder metadata absent: "+str(folder.relative_to(root)))
        # The donor objects must be available locally from the pinned commit.
        for rel,want in [(a["source"],a["blob"]),(a["source"]+".meta",a["meta"])]:
            obj=subprocess.check_output(["git","-C",str(root),"rev-parse",data["donor"]+":"+rel],text=True).strip()
            if obj!=want: errors.append("donor mismatch: "+rel)
        meta=subprocess.check_output(["git","-C",str(root),"show",data["donor"]+":"+a["source"]+".meta"],text=True)
        if not re.search(r"^guid:\s*"+a["guid"]+r"\s*$",meta,re.M) or not re.search(r"^\s*spriteMode:\s*1\s*$",meta,re.M):
            errors.append("donor importer mismatch: "+a["source"])
    for a in data["existingDonorExact"]:
        if blob(root/a["path"])!=a["blob"]: errors.append("existing donor mismatch: "+a["path"])
    for e in errors: print(e)
    print("PR201_CORONA_IMPORT_PREFLIGHT_"+("BLOCKED" if errors else "PASS"),"checked_meta",sum(map(len,guids.values())))
    return int(bool(errors))
if __name__=="__main__": raise SystemExit(main())
