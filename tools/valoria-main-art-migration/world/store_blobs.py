"""Verify exact native results and store immutable objects without writing Git references."""
import argparse
import base64
import json
import os
from pathlib import Path
import urllib.request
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
    receipt = {"source": args.sha, "storedBlobs": uploaded}
    (args.evidence / "world-immutable-objects.json").write_bytes(product.json_bytes(receipt))

if __name__=="__main__":
    main()
