"""Check proposed import on a real, clean candidate checkout; no writes."""
import hashlib, json, pathlib, re, subprocess, sys
HERE = pathlib.Path(__file__).resolve().parent
def blob(path):
    b = path.read_bytes()
    return hashlib.sha1(f"blob {len(b)}\0".encode()+b).hexdigest()
def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], text=True)


UMBRAL_FOLDER = "Unity/Assets/Eldoria/Resources/ValoriaModular25D/UI/UmbralII.meta"


def folder_guid(path):
    if path.is_symlink() or not path.is_file():
        return None
    content = path.read_text(encoding="utf-8-sig")
    matches = re.findall(r"^guid:[ \t]*([0-9a-f]{32})[ \t]*$", content, re.M)
    if (len(matches) != 1
        or re.findall(r"^folderAsset:[ \t]*(\w+)[ \t]*$",content,re.M) != ["yes"]
        or not re.search(r"^DefaultImporter:[ \t]*$",content,re.M)):
        return None
    return matches[0]


def validate_proposed_folder(root, data, tracked, guids, proposed, errors):
    item = data.get("proposedFolder")
    if item is None:
        return None
    if item.get("destination") != UMBRAL_FOLDER or item.get("input") != "UmbralII.meta.txt":
        errors.append("unexpected proposed folder destination or input")
        return None
    path = HERE / item["input"]
    dest = root / UMBRAL_FOLDER
    if UMBRAL_FOLDER in tracked or dest.exists() or dest.is_symlink():
        errors.append("proposed folder already exists: " + UMBRAL_FOLDER)
        return None
    guid = folder_guid(path)
    if not guid or blob(path) != item.get("blob") or guid != item.get("guid"):
        errors.append("proposed folder metadata mismatch")
        return None
    if guid in guids or guid in proposed:
        errors.append("proposed folder GUID collision: " + guid)
        return None
    return UMBRAL_FOLDER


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
    proposed = {}
    seen_destinations = set()
    for a in data["newAssets"]:
        dest = a["destination"]
        guid = a["guid"]
        if not re.fullmatch(r"[0-9a-f]{32}", guid):
            errors.append("invalid proposed sprite GUID: "+dest)
        if guid in proposed:
            errors.append("duplicate proposed sprite GUID: "+guid)
        if dest in seen_destinations:
            errors.append("duplicate proposed sprite destination: "+dest)
        proposed[guid] = dest
        seen_destinations.add(dest)
    proposed_folder = validate_proposed_folder(root, data, set(tracked), guids, proposed, errors)
    for a in data["newAssets"]:
        dest=root/a["destination"]
        if dest.exists() or pathlib.Path(str(dest)+".meta").exists(): errors.append("destination already exists: "+a["destination"])
        if a["guid"] in guids: errors.append("GUID already present: "+str(guids[a["guid"]]))
        folder=pathlib.Path(str(dest.parent)+".meta")
        rel_folder = folder.relative_to(root).as_posix()
        if rel_folder != proposed_folder and (rel_folder not in tracked or not folder_guid(folder)):
            errors.append("folder metadata absent or invalid: "+rel_folder)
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
