"""Verify exact native results and store immutable objects without writing Git references."""
import argparse
import base64
import json
import os
from pathlib import Path
import urllib.request
import hashlib
import subprocess
import tempfile
from zipfile import ZipFile

import world_product as product

REPOSITORY = "mt5hjfz2kb-lab/Eldoria-Prewiu"

def api(path, data=None):
    body = None if data is None else json.dumps(data).encode()
    request = urllib.request.Request(
        "https://api.github.com/repos/" + REPOSITORY + "/" + path, data=body,
        headers={"Authorization": "Bearer " + os.environ["GITHUB_TOKEN"],
                 "Accept": "application/vnd.github+json", "Content-Type": "application/json",
                 "X-GitHub-Api-Version": "2022-11-28"})
    with urllib.request.urlopen(request, timeout=180) as response:
        return json.load(response)

def store_margin(archive):
    # The baked object remains the native product. This separate prepared object
    # can only be installed later, after a verified promotion of its preimage.
    before = "9b276dd984d67c6dbc0abba4dd0db00316e56e8e"
    after = "1a6e50315aa4c912d30c191828a580a01196deec"
    data = archive.read("blobs/" + before)
    patch = Path(__file__).with_name("world-margin.patch")
    product.require(product.blob(data) == before and hashlib.sha256(patch.read_bytes()).hexdigest() ==
                    "385f8611c676ceed6681b8f3370faf338b38a4120636ed06f8d7f956688a4e88", "World margin input identity")
    with tempfile.TemporaryDirectory() as scratch:
        target = Path(scratch) / "world.glb"
        target.write_bytes(data)
        subprocess.run(["git", "apply", str(patch.resolve())], cwd=scratch, check=True)
        data = target.read_bytes()
    product.require(product.blob(data) == after and hashlib.sha256(data).hexdigest() ==
                    "01b94f75a30d72797c1eb7d51927052a969b1a8ad5a5f6387f353de6885b231d" and len(data) < 100*1024*1024, "World margin output identity")
    result = api("git/blobs", {"encoding":"base64","content":base64.b64encode(data).decode()})
    product.require(result["sha"] == after, "Stored world margin object differs")
    return {"before":before,"after":after,"sha256":hashlib.sha256(data).hexdigest()}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--checkout", type=Path, required=True)
    parser.add_argument("--evidence", type=Path, required=True)
    parser.add_argument("--sha", required=True)
    args = parser.parse_args()
    product.verify(args)
    pull = api("pulls/201")
    product.require(pull["draft"] and pull["state"]=="open" and pull["head"]["sha"]==args.sha
                    and pull["head"]["repo"]["full_name"]==REPOSITORY,
                    "Draft PR #201 advanced or changed")
    uploaded = []
    with ZipFile(args.evidence / "world-product.zip") as archive:
        for name in sorted(archive.namelist()):
            if not name.startswith("blobs/"):
                continue
            data = archive.read(name)
            git = name.removeprefix("blobs/")
            product.require(product.blob(data)==git and len(data)<100*1024*1024,"Unexpected native blob")
            result = api("git/blobs", {"encoding":"base64","content":base64.b64encode(data).decode()})
            product.require(result["sha"]==git,"Server returned a different Git object")
            uploaded.append(git)
        margin = store_margin(archive)
    receipt = {"source": args.sha, "storedBlobs": uploaded, "preparedMargin": margin}
    (args.evidence / "world-immutable-objects.json").write_bytes(product.json_bytes(receipt))

if __name__=="__main__":
    main()
