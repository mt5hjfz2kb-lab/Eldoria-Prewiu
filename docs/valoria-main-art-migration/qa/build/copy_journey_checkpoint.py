"""Make a byte-identical private copy of an inactive, authenticated browser checkpoint."""
import argparse
import hashlib
import json
import os
import shutil
import tempfile
from contextlib import contextmanager
from pathlib import Path


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def nonlink(path):
    if path.is_symlink() or getattr(path.lstat(), "st_file_attributes", 0) & 0x400:
        raise ValueError("Linked or reparse-point checkpoint entry")


@contextmanager
def lock_existing(path):
    nonlink(path)
    with path.open("r+b") as stream:
        if stream.read(1) != b"0":
            raise ValueError("Unknown checkpoint lock")
        stream.seek(0)
        if os.name == "nt":
            import msvcrt
            msvcrt.locking(stream.fileno(), msvcrt.LK_NBLCK, 1)
        else:
            import fcntl
            fcntl.flock(stream.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
        yield


def census(root):
    names = ("identity.json", "journey-origin.json", "profile")
    result = {}
    def visit(path):
        nonlink(path)
        if path.is_dir():
            for child in sorted(path.iterdir()):
                visit(child)
        elif path.is_file():
            result[path.relative_to(root).as_posix()] = (path.stat().st_size, sha(path))
        else:
            raise ValueError("Unsupported checkpoint entry")
    for name in names:
        visit(root/name)
    return result


def copy_checkpoint(original, destination):
    nonlink(original)
    if destination.exists() or destination.parent.resolve() != original.parent.resolve():
        raise ValueError("Expected a fresh sibling checkpoint destination")
    with lock_existing(original/"runner.lock"):
        profile = original/"profile"
        if any((profile/name).exists() or (profile/name).is_symlink() for name in ("SingletonLock", "SingletonSocket", "SingletonCookie")):
            raise ValueError("Browser profile may still be open")
        initial = census(original)
        if not any(path.startswith("profile/Default/IndexedDB/http_127.0.0.1_8211.indexeddb.leveldb/") for path in initial):
            raise ValueError("Missing original loopback IndexedDB")
        with tempfile.TemporaryDirectory(dir=destination.parent,prefix="cp-journey-") as scratch:
            temp=Path(scratch)/"state"
            temp.mkdir()
            for name in ("identity.json", "journey-origin.json"):
                shutil.copyfile(original/name, temp/name)
            shutil.copytree(profile, temp/"profile")
            if census(temp) != initial or census(original) != initial:
                raise ValueError("Private source changed or copy was incomplete")
            if destination.exists():
                raise ValueError("Concurrent checkpoint destination")
            temp.rename(destination)
        packed=json.dumps(initial,sort_keys=True,separators=(",",":")).encode()
        return {"files":len(initial),"bytes":sum(size for size,_ in initial.values()),"treeSha256":hashlib.sha256(packed).hexdigest()}


if __name__ == "__main__":
    p=argparse.ArgumentParser()
    for opt in ("original","destination","receipt"):
        p.add_argument("--"+opt,type=Path,required=True)
    args=p.parse_args()
    proof=copy_checkpoint(args.original,args.destination)
    with args.receipt.open("x",encoding="utf-8") as f:
        json.dump(proof,f)
