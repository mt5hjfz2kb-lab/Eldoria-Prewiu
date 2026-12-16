import copy, json, os, shutil, subprocess, sys, tempfile
from pathlib import Path
src = Path(__file__).resolve().parent
os.chdir(src)
import verify_import as v

with tempfile.TemporaryDirectory() as tmp:
    t = Path(tmp); repo = t/"repo"; qa=t/"qa"; repo.mkdir();qa.mkdir()
    def git(*args):
        return subprocess.check_output(["git","-C",str(repo),*args],text=True).strip()
    def write(base,path,value):
        f=base/path;f.parent.mkdir(parents=True,exist_ok=True);f.write_text(value);return f
    git("init","-q");git("config","user.name","QA");git("config","user.email","qa@example.invalid")
    d=json.loads((src/"composition-dependencies.json").read_text())
    for i,a in enumerate(d["newAssets"]):
        a["blob"]=v.blob(write(repo,a["source"],"fixture image "+str(i)))
        a["meta"]=v.blob(write(repo,a["source"]+".meta","guid: "+a["guid"]+"\n  spriteMode: 1\n"))
    git("add",".");git("commit","-qm","fixture donor");d["donor"]=git("rev-parse","HEAD")
    git("rm","-qr",".")
    make_meta=lambda g:"fileFormatVersion: 2\nguid: "+g+"\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n"
    Folder2=str(Path(d["newAssets"][0]["destination"]).parent)+".meta"
    present_guid="f"*32
    write(repo,Folder2,make_meta(present_guid))
    d["existingDonorExact"]=[]
    git("add",".");git("commit","-qm","fixture base");d["base"]=git("rev-parse","HEAD")
    dest=v.UMBRAL_FOLDER; name="UmbralII.meta.txt"
    proposed_guid="a"*32
    def declare(g,content):
        f=write(qa,name,content)
        return dict(destination=dest,input=name,guid=g,blob=v.blob(f))
    d["proposedFolder"]=declare(proposed_guid, make_meta(proposed_guid))
    shutil.copy(src/"verify_import.py",qa/"verify_import.py")
    if len(sys.argv)>1: shutil.copy(Path(sys.argv[1]).resolve(),qa/"verify_import.orig.py")
    def run(name, changes, expect, script="verify_import.py"):
        (qa/"composition-dependencies.json").write_text(json.dumps(changes))
        p=subprocess.run([sys.executable,str(qa/script),str(repo)],capture_output=True,text=True)
        assert expect in p.stdout+p.stderr,(name,p.returncode,p.stdout,p.stderr)
        assert (p.returncode==0)==(expect=="PR201_CORONA_IMPORT_PREFLIGHT_PASS")
        print(name+": PASS")
    if len(sys.argv)>1: run("old contradiction",d,"folder metadata absent","verify_import.orig.py")
    run("clean pinned base with external proposed metadata",d,"PR201_CORONA_IMPORT_PREFLIGHT_PASS")
    x=copy.deepcopy(d); x["proposedFolder"]=declare(present_guid,make_meta(present_guid))
    run("reject tracked GUID collision",x,"proposed folder GUID collision")
    x=copy.deepcopy(d); g=x["newAssets"][1]["guid"]; x["proposedFolder"]=declare(g,make_meta(g))
    run("reject sprite GUID collision",x,"proposed folder GUID collision")
    write(qa,name,make_meta(proposed_guid)+"# changed\n")
    run("reject modified metadata",d,"proposed folder metadata mismatch")
    declare(proposed_guid,make_meta(proposed_guid))
    x=copy.deepcopy(d);x["proposedFolder"]["destination"]=Folder2
    run("reject different destination",x,"unexpected proposed folder destination")
    x=copy.deepcopy(d); x["base"]=d["donor"];run("reject wrong HEAD",x,"wrong base")
    f=write(repo,dest,make_meta(proposed_guid));run("reject dirty base",d,"checkout not clean");f.unlink()
    x=copy.deepcopy(d);x["proposedFolder"]=declare(proposed_guid,make_meta(proposed_guid).replace("folderAsset: yes","folderAsset: no"))
    run("reject non-folder metadata",x,"proposed folder metadata mismatch")
    x=copy.deepcopy(d);x["proposedFolder"]=declare(proposed_guid,make_meta(proposed_guid).replace("DefaultImporter:","TextureImporter:"))
    run("reject wrong importer",x,"proposed folder metadata mismatch")
