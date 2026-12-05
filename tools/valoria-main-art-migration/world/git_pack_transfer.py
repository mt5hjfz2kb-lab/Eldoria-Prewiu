"""Recover a verified Unity art product via Git transport to the sole draft integration branch."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time
from zipfile import ZipFile

REPO = "mt5hjfz2kb-lab/Eldoria-Prewiu"
BRANCH = "integration/valoria-main-art-20261128"
SOURCE = "60f974b56d68c30fbabc0485348a3147f622ecbf"
NATIVE_RUN = 46267300253
ARTIFACT = 15313834494
DIGEST = "a36dbb99d81214443c5213e41cf68dd8d83b0cd2cce6f7c5d4dce992c8a7a433"
MARGIN = "1a6e50315aa4c912d30c191828a580a01196deec"
MARGIN_SHA256 = "01b94f75a30d72797c1eb7d51927052a969b1a8ad5a5f6387f353de6885b231d"
NATIVE_LAND = "9b276dd984d67c6dbc0abba4dd0db00316e56e8e"
KIT = "tools/valoria-main-art-migration/world/"
REGISTRY = "pipeline/active-workstreams.json"
WORLD = "Unity/Assets/Eldoria/World4XCanon/"

def require(test, reason):
    if not test:raise ValueError(reason)

def sha(data):return hashlib.sha256(data).hexdigest()

def git(*args, data=None, env=None):
    return subprocess.check_output(["git",*args],input=data,env=env)

def api(path):
    return json.loads(subprocess.check_output(["gh","api","repos/"+REPO+"/"+path]))

def tree_paths(commit):
    result={}
    for entry in git("ls-tree","-rz",commit,"--",WORLD).split(b"\0"):
        if entry:
            header,path=entry.split(b"\t",1)
            result[path.decode()]=header.split()[2].decode()
    return result

def changed_paths(a,b):
    return {p.decode() for p in git("diff","--no-renames","--name-only","-z",a,b).split(b"\0") if p}

def ownership(expected_tip):
    refs={line.split()[1]:line.split()[0] for line in git("ls-remote","origin","refs/heads/main","refs/heads/"+BRANCH).decode().splitlines()}
    require(refs["refs/heads/"+BRANCH]==expected_tip,"Integration writer changed")
    main=refs["refs/heads/main"]
    git("fetch","--quiet","--no-tags","--filter=blob:none","origin",main,os.environ["AUDITED_MAIN"])
    if main!=os.environ["AUDITED_MAIN"]:
        require(changed_paths(os.environ["AUDITED_MAIN"],main)=={REGISTRY},"Main changed outside scope reservation")
    require(git("rev-parse",main+":"+REGISTRY).decode().strip()==os.environ["REGISTRY_BLOB"],"Live ownership ledger changed")
    for attempt in range(6):
        record=api("pulls/201")
        if record["head"]["sha"]==expected_tip:break
        if attempt<5:time.sleep(2)
    require(record["draft"] and record["state"]=="open" and record["head"]["ref"]==BRANCH and
            record["head"]["sha"]==expected_tip and record["head"]["repo"]["full_name"]==REPO,"Draft changed")
    peers={}
    for n in range(1,32):
        batch=api(f"pulls?state=open&per_page=100&page={n}")
        peers.update({str(pr["number"]):pr["head"]["sha"] for pr in batch if pr["number"]!=201})
        if len(batch)<100:break
    else:raise ValueError("Incomplete open PR listing")
    require(peers==json.loads(os.environ["AUDITED_PEERS"]),"Parallel PR changed")
    return main

def commit_rows(parent,rows,message,index,expected_before):
    require(set(rows)==set(expected_before),"Incomplete preimages")
    base=tree_paths(parent)
    for path,old in expected_before.items():
        require(path.startswith(WORLD) and base.get(path)==old and rows[path]!=old,"Preimage "+path)
    env=dict(os.environ,GIT_INDEX_FILE=str(index))
    git("read-tree",parent,env=env)
    records=b"".join(((("100644 "+v) if v is not None else ("0 "+"0"*40))+"\t"+k).encode()+b"\0" for k,v in sorted(rows.items()))
    git("update-index","-z","--index-info",data=records,env=env)
    # The sparse clone intentionally has no local content for untouched game
    # blobs. Every changed object must exist and all other paths inherit the parent.
    for blob in set(v for v in rows.values() if v is not None):
        require(git("cat-file","-t",blob).strip()==b"blob","Missing transferred content "+blob)
    tree=git("write-tree","--missing-ok",env=env).decode().strip()
    head=git("commit-tree",tree,"-p",parent,"-m",message).decode().strip()
    require(changed_paths(parent,head)==set(rows),"Unexpected Git paths")
    after=tree_paths(head)
    require(all(after.get(k)==v for k,v in rows.items()),"Git tree content differs")
    return head

def push(parent,commit):
    ownership(parent)
    require(git("rev-parse",commit+"^").decode().strip()==parent,"Only a fast forward is permitted")
    ref="refs/heads/"+BRANCH
    subprocess.run(["git","push","--porcelain","--force-with-lease="+ref+":"+parent,"origin",commit+":"+ref],check=True)
    require(git("ls-remote","origin",ref).decode().split()[0]==commit,"Remote commit differs")

def main():
    request=os.environ["GITHUB_SHA"]
    require(os.environ["GITHUB_REPOSITORY"]==REPO and os.environ["GITHUB_REF"]=="refs/heads/"+BRANCH and
            re.fullmatch("[a-f0-9]{40}",request),"Wrong repository or request")
    require(all(re.fullmatch("[a-f0-9]{40}",os.environ[n]) for n in ["AUDITED_MAIN","REGISTRY_BLOB","SOURCE_PARENT"]),"Invalid lease")
    parent=os.environ["SOURCE_PARENT"]
    git("fetch","--quiet","--no-tags","--filter=blob:none","origin",SOURCE,parent,"6057c2604de84ae27f47ede44eafa294c96bcd24")
    require(git("rev-parse",request+"^").decode().strip()==parent and
            changed_paths(parent,request)=={KIT+"git_pack_transfer.py",".github/workflows/valoria-world-product-transfer.yml"},"Unreviewed request change")
    ownership(request)
    tmp=Path(tempfile.mkdtemp(prefix="world-pack-",dir=os.environ["RUNNER_TEMP"]))
    folder=tmp/"evidence";folder.mkdir()
    record=api("actions/artifacts/"+str(ARTIFACT));native=api(f"actions/runs/{NATIVE_RUN}/jobs?per_page=100")
    require(record["name"]==f"valoria-inventory-integration-world-bake-{SOURCE}-{NATIVE_RUN}-1" and not record["expired"]
            and record["digest"]=="sha256:"+DIGEST and record["workflow_run"]["id"]==NATIVE_RUN and
            record["workflow_run"]["head_sha"]==SOURCE and record["workflow_run"]["head_branch"]==BRANCH and
            record["workflow_run"]["head_repository_id"]==record["workflow_run"]["repository_id"]==int(os.environ["GITHUB_REPOSITORY_ID"]),"Untrusted archive owner")
    require(native["total_count"]==len(native["jobs"]) and any(j["name"]=="capture world-bake" and j["conclusion"]=="success" for j in native["jobs"]),"Native capture did not pass")
    archive=tmp/"capture.zip"
    with archive.open("xb") as f:
        subprocess.run(["gh","api","repos/"+REPO+f"/actions/artifacts/{ARTIFACT}/zip"],stdout=f,check=True)
    require(archive.stat().st_size==record["size_in_bytes"] and sha(archive.read_bytes())==DIGEST,"Archive digest differs")
    with ZipFile(archive) as z:
        require(json.loads(z.read("capture-source.json").decode("utf-8-sig"))==dict(source=SOURCE,requestCommit=SOURCE,target="integration",run=str(NATIVE_RUN),attempt="1"),"Incorrect Unity provenance")
        for name in ["world-product.zip","world-native-result.json"]:
            (folder/name).write_bytes(z.read(name))
    # The native's verifier is executed from the measured commit, even if later QA tools changed.
    native_checkout=tmp/"native-checkout"
    git("worktree","add","--quiet","--no-checkout","--detach",str(native_checkout),SOURCE)
    tool=tmp/"native-tools";tool.mkdir()
    for name in ["world_product.py","contract.json"]:
        (tool/name).write_bytes(git("show",SOURCE+":"+KIT+name))
    subprocess.run([sys.executable,tool/"world_product.py","verify","--checkout",native_checkout,"--evidence",folder,"--sha",SOURCE],check=True)
    with ZipFile(folder/"world-product.zip") as product:
        manifest=json.loads(product.read("world-product-manifest.json"))
        for entry in product.namelist():
            if entry.startswith("blobs/"):
                actual=git("hash-object","-w","--stdin",data=product.read(entry)).decode().strip()
                require(actual==entry[6:],"Packed object differs")
        rows={e["path"]:e["sha"] for e in manifest["entries"]}
        previous={k:(manifest["removed"][k] if v is None else manifest["files"][k]["previous"]) for k,v in rows.items()}
        landscape,= [k for k,v in rows.items() if v==NATIVE_LAND]
        before=product.read("blobs/"+NATIVE_LAND)
    # Prepare and verify the derived texture-only landscape before changing any reference.
    patch=Path(KIT+"world-margin.patch").resolve()
    scratch=tmp/"margin";scratch.mkdir();model=scratch/"world.glb";model.write_bytes(before)
    subprocess.run(["git","apply",patch],cwd=scratch,check=True)
    pixels=model.read_bytes()
    require(sha(pixels)==MARGIN_SHA256 and git("hash-object","-w","--stdin",data=pixels).decode().strip()==MARGIN,"Margin differs")
    git("config","user.name","github-actions[bot]")
    git("config","user.email","41898282+github-actions[bot]@users.noreply.github.com")
    product_commit=commit_rows(request,rows,"Install the verified native Unity world art product on Main's existing presentation paths",tmp/"product.index",previous)
    for path,item in manifest["files"].items():
        require(git("rev-parse",product_commit+":"+path).decode().strip()==item["gitBlob"] and
                sha(git("cat-file","blob",item["gitBlob"]))==item["sha256"],"Native product bytes differ "+path)
    margin_commit=commit_rows(product_commit,{landscape:MARGIN},"Apply donor pigments to verified world terrain and retain Main geometry",tmp/"margin.index",{landscape:NATIVE_LAND})
    # Each commit gets a separate CAS and subsequent remote read. The second is permitted only after the first succeeds.
    push(request,product_commit)
    push(product_commit,margin_commit)
    receipt=dict(source=SOURCE,captureDigest=DIGEST,request=request,nativeCommit=product_commit,marginCommit=margin_commit,
                 changedNativeFiles=len(rows),nativeFiles=len(manifest["files"]),removed=len(manifest["removed"]),
                 preparedMargin=dict(before=NATIVE_LAND,after=MARGIN,sha256=MARGIN_SHA256),transportRun=os.environ["GITHUB_RUN_ID"])
    (Path(os.environ["RUNNER_TEMP"])/"world-pack-transfer.json").write_text(json.dumps(receipt,indent=2)+"\n")
if __name__=="__main__":main()
