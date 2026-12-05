"""Authenticate the archived product from this run before independent Git object verification."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import sys
from zipfile import ZipFile

def require(ok, message):
    if not ok:
        raise ValueError(message)

def unpack(folder, env):
    source = env["GITHUB_SHA"]
    run, attempt = env["GITHUB_RUN_ID"], env["GITHUB_RUN_ATTEMPT"]
    artifact = json.loads((folder / "artifact.json").read_bytes())
    archive = folder / "artifact.zip"
    expected = env["ARCHIVE_DIGEST"]
    require(artifact["id"] == int(env["ARCHIVE_ID"]) and artifact["expired"] is False, "Expired or mismatched artifact")
    require(artifact["name"] == f"valoria-inventory-integration-world-bake-{source}-{run}-{attempt}", "Wrong capture attempt")
    origin = artifact["workflow_run"]
    require(origin["id"] == int(run) and origin["head_sha"] == source and
            origin["head_branch"] == "integration/valoria-main-art-20261128" and
            origin["repository_id"] == int(env["GITHUB_REPOSITORY_ID"]) == origin["head_repository_id"], "Wrong workflow source")
    require(archive.stat().st_size == artifact["size_in_bytes"] and 0 < archive.stat().st_size < 1024**3, "Unexpected archive size")
    with archive.open("rb") as contents:
        digest = hashlib.file_digest(contents, "sha256").hexdigest()
    require(digest == expected and artifact["digest"] == "sha256:" + digest, "Artifact digest mismatch")
    with ZipFile(archive) as z:
        require(len(set(z.namelist())) == len(z.namelist()), "Duplicate archive members")
        require(z.getinfo("capture-source.json").file_size < 8192, "Invalid provenance size")
        receipt = json.loads(z.read("capture-source.json").decode("utf-8-sig"))
        require(receipt == dict(source=source, requestCommit=source, target="integration", run=run, attempt=attempt), "Capture provenance mismatch")
        for name, maximum in (("world-native-result.json", 1024**2), ("world-product.zip", 1024**3)):
            require(0 < z.getinfo(name).file_size < maximum, "Invalid product size for " + name)
            with z.open(name) as src, (folder / name).open("xb") as dst:
                shutil.copyfileobj(src, dst)
    return digest

if __name__ == "__main__":
    unpack(Path(sys.argv[1]), os.environ)
