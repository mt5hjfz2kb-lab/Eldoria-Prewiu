"""Authenticate both transports of the original private WebGL build from run 43428539668."""
import hashlib
import json
from pathlib import Path
import stat

ZIP_SIZE = 480127184
ZIP_SHA = "6cd0be1f1894ac470302e84dd131b89f07360f399bb3ee078c669e3249c2957f"
MEMBER_SHA = "99af28f67bf5d2e05a7c7e46c91aa66810cb2f42890c6e445e40558024be23ef"


def file_sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def member_map():
    encoded = Path(__file__).with_name("original-43428539668-members.json").read_bytes()
    if hashlib.sha256(encoded).hexdigest() != MEMBER_SHA:
        raise ValueError("Historical member index changed")
    return json.loads(encoded)


def validate(path):
    if path.is_file() and not path.is_symlink():
        if path.stat().st_size != ZIP_SIZE or file_sha(path) != ZIP_SHA:
            raise ValueError("Incorrect historical ZIP")
        return "verified-zip"
    if not path.is_dir() or path.is_symlink() or getattr(path.lstat(), "st_file_attributes", 0) & 0x400:
        raise ValueError("Historical package missing or linked")
    expected = member_map()
    dirs = {parent for name in expected for parent in Path(name).parents}
    seen = set()
    for member in path.rglob("*"):
        rel = member.relative_to(path)
        info = member.lstat()
        if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & 0x400:
            raise ValueError("Linked historical entry")
        if stat.S_ISDIR(info.st_mode):
            if rel not in dirs:
                raise ValueError("Extra historical directory")
            continue
        name = rel.as_posix()
        if not stat.S_ISREG(info.st_mode) or name not in expected:
            raise ValueError("Extra or non-regular historical file")
        size, digest = expected[name]
        if info.st_size != size or file_sha(member) != digest:
            raise ValueError("Historical file differs: " + name)
        seen.add(name)
    if seen != set(expected):
        raise ValueError("Historical members missing")
    return "verified-extracted-members"
