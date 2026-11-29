"""Verify Council run 46259971429 and carry its measured evidence to an isolated continuation."""
from contextlib import contextmanager
import argparse
import ast
import hashlib
import json
import re
import stat
import tempfile
import zipfile
from datetime import datetime
from pathlib import Path

RUN = 46259971429
ARCHIVE = "4f33c5cb6020f002f3f8026bc68ad78bc3d3e9a637889fd8c34d02ef34dc4bc3"
SOURCE = "0e648caac31f272e9b09b385839f847f3581a9ac"
DELIVERY = "2dfab14f5fcdffdf33d2f766ec9851d783c22587fc15a8fdab65ec62d8fdce37"
RAW = "28251bb3a96d52133b6c7534f768f0909045d549ac547c11731f2cfc1b0344f1"
ORIGIN = "http://127.0.0.1:8211"
EXPECTED = ("name", "sawmill-1", "bastion-2")


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def file_sha(path):
    dig = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(4 << 20), b""):
            dig.update(chunk)
    return dig.hexdigest()


def record(path, data):
    with path.open("x", encoding="utf-8") as handle:
        json.dump(data, handle, indent=2)
        handle.write("\n")


def read(data):
    return json.loads(data.decode("utf-8-sig"))


def member_map():
    encoded = Path(__file__).with_name("resume-46259971429-members.json").read_bytes()
    require(sha(encoded) == "482b45ded27cd73c473103fac0986161b6a52bd302a4494e15d51fd809543584", "Unexpected prior artifact member manifest")
    return read(encoded)


class ExtractedArchive:
    def __init__(self, folder, members):
        self.folder = folder
        self.members = members

    def namelist(self):
        return list(self.members)

    def read(self, name):
        size, expected = self.members[name]
        data = (self.folder / name).read_bytes()
        require(len(data) == size and sha(data) == expected, "Artifact member changed: " + name)
        return data


@contextmanager
def authenticated_archive(path):
    if path.is_file():
        require(file_sha(path) == ARCHIVE, "Unexpected prior archive bytes")
        with zipfile.ZipFile(path) as archive:
            yield archive
        return
    require(path.is_dir() and not path.is_symlink(), "Missing prior evidence directory")
    members = member_map()
    allowed_directories = {str(parent) for name in members for parent in Path(name).parents}
    require(not (getattr(path.lstat(), "st_file_attributes", 0) & 0x400), "Linked archive root")
    found = set()
    for child in path.rglob("*"):
        info = child.lstat()
        require(not stat.S_ISLNK(info.st_mode) and not (getattr(info, "st_file_attributes", 0) & 0x400),
                "Linked archive member")
        name = child.relative_to(path).as_posix()
        if stat.S_ISDIR(info.st_mode):
            require(str(child.relative_to(path)) in allowed_directories, "Unexpected artifact directory: " + name)
            continue
        require(stat.S_ISREG(info.st_mode) and name in members, "Unexpected artifact member: " + name)
        expected_size, expected_hash = members[name]
        require(info.st_size == expected_size and file_sha(child) == expected_hash, "Altered artifact member: " + name)
        found.add(name)
    require(found == set(members), "Missing prior artifact members")
    yield ExtractedArchive(path, members)


def small_png(z, name, expected):
    require(re.fullmatch(r"(?:ordinary-journey/[0-9]+|(?:browser|webkit)/(?:fresh|reopened))-[a-z0-9-]+\.png", name),
            "Unexpected screenshot path")
    d = z.read(name)
    require(d.startswith(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR") and sha(d) == expected, "Screenshot hash mismatch: " + name)


def verify_browser(z, directory, engine, package_bytes):
    name = directory + "/playtest.json"
    session_set = read(z.read(name))
    require((session_set["engine"], session_set["source"], session_set["status"], session_set["packageManifestSha256"],
             session_set["packageBytes"], session_set["physicalIphone"]) ==
            (engine, SOURCE, "OBSERVED", DELIVERY, package_bytes, False), "Browser receipt identity mismatch")
    require(set(session_set["sessions"]) == {"fresh", "reopened"}, "Missing browser session")
    paths = {name}
    for phase, session in session_set["sessions"].items():
        require(not session["pageErrors"] and session["contextEvents"] == [] and
                session["mainDocumentNavigations"] == 1 and session["checkpoints"], "Historical browser observation failed")
        for cp in session["checkpoints"]:
            pic = f"{directory}/{phase}-{cp['label']}.png"
            small_png(z, pic, cp["screenshotSha256"])
            paths.add(pic)
        for activity, values in session["measurements"].items():
            if isinstance(values, dict):
                require(re.fullmatch(r"[a-z0-9-]+", activity), "Invalid measurement name")
                raw = f"{directory}/{phase}-{activity}-draws.json"
                require(sha(z.read(raw)) == values["rawSha256"], "GPU observation hash mismatch")
                paths.add(raw)
    require({n for n in z.namelist() if n.startswith(directory + "/")} == paths, "Unpaired browser evidence")
    return paths, session_set


def prepare(archive, source, delivery, previous_sha256, previous_run, out, state):
    require((source, previous_sha256, previous_run) == (SOURCE, ARCHIVE, RUN),
            "Unexpected prior run, source or archive")
    require(not out.exists() or (out.is_dir() and not any(out.iterdir())), "Continuation evidence destination occupied")
    require(all(not path.is_relative_to(other) for path in (out.resolve(), state.resolve(), delivery.resolve())
                for other in (out.resolve(), state.resolve(), delivery.resolve()) if path != other)
            and len({out.resolve(), state.resolve(), delivery.resolve()}) == 3, "Overlapping private/evidence directories")
    require(file_sha(delivery / "manifest.json") == DELIVERY, "Wrong local packaged delivery")
    manifest = read((delivery / "manifest.json").read_bytes())
    require(manifest["source"] == SOURCE and manifest["status"] == "PRIVATE_PACKAGE_VERIFIED" and
            manifest["target"] == "WebGL" and manifest["rawPackageManifestSha256"] == RAW, "Delivery source mismatch")
    identity = read((state / "identity.json").read_bytes())
    ledger_bytes = (state / "journey-origin.json").read_bytes()
    ledger = read(ledger_bytes)
    require(identity == {"source": SOURCE, "origin": ORIGIN, "packageIdentity": DELIVERY} and
            ledger["identity"] == identity and ledger["startedUnnamed"] is True, "Copied journey origin differs")
    indexed = state / "profile/Default/IndexedDB"
    require(any(p.is_dir() and p.name == "http_127.0.0.1_8211.indexeddb.leveldb" for p in indexed.iterdir()),
            "Original private database absent")
    with authenticated_archive(archive) as z:
        names = z.namelist()
        require(len(names) == len(set(names)) and sha(z.read("manifest.json")) == DELIVERY
                and sha(z.read("raw-manifest.json")) == RAW, "Archive manifests differ")
        for name, expected in (("packed-assets.json", manifest["packedSha256"]), ("web-build.json", manifest["receiptSha256"]),
                               ("delivery-integrity.json", manifest["deliveryIntegritySha256"])):
            require(file_sha(delivery / name) == sha(z.read(name)) == expected, "Local delivery evidence differs: " + name)
        files, chromium = verify_browser(z, "browser", "chromium", manifest["packageBytes"])
        wk_files, wk = verify_browser(z, "webkit", "webkit", manifest["packageBytes"])
        files |= wk_files
        receipt_path = "ordinary-journey/receipt.json"
        route = read(z.read(receipt_path))
        require((route["status"],route["source"],route["origin"],route["packageIdentity"],route["stageRequested"]) ==
                ("INCOMPLETE", SOURCE, ORIGIN, DELIVERY, "v"), "Prior journey identity mismatch")
        require(route["error"].startswith("enter world {"), "Unexpected stopping point")
        last = ast.literal_eval(route["error"].removeprefix("enter world "))
        require((last["bastion"],last["objective"],last["revision"],last["clock"],last["timeScale"]) ==
                (2, "b2.build-barracks", 35, "SystemClock", 1), "Unexpected last observed state")
        events_path = "ordinary-journey/events.ndjson"
        events = [json.loads(ln) for ln in z.read(events_path).splitlines() if ln]
        require(events[0]["kind"] == "start" and events[0]["payload"]["bastion"] == 1 and
                events[0]["payload"]["objective"] == "b1.build-sawmill", "Prior progression did not start in Bastion I")
        stamps = [datetime.fromisoformat(e["utc"]) for e in events]
        require(stamps == sorted(stamps), "Prior event order changed")
        milestones = [e["payload"] for e in events if e["kind"] == "evidence"]
        require(tuple(row["label"] for row in milestones) == EXPECTED and set(ledger["milestones"]) == set(EXPECTED),
                "Mismatch between prior event log and private progression ledger")
        for row in milestones:
            label = row["label"]
            saved = ledger["milestones"][label]
            require(re.fullmatch(r"[0-9]+-" + re.escape(label) + r"\.png", row["image"]), "Invalid milestone filename")
            require(row["sha256"] == saved["sha256"] and row["state"]["bastion"] == saved["tier"]
                    and row["state"]["clock"] == "SystemClock" and row["state"]["timeScale"] == 1, "Milestone mismatch: " + label)
            pic = "ordinary-journey/" + row["image"]
            small_png(z, pic, saved["sha256"])
            files.add(pic)
        files.add(events_path)
        require({n for n in names if n.startswith("ordinary-journey/")} == {n for n in files if n.startswith("ordinary-journey/")} | {receipt_path},
                "Unlinked prior journey evidence")
        proof = dict(previousArchiveTransport=("verified-zip" if archive.is_file() else "verified-extracted-members"),
                     memberManifestSha256="482b45ded27cd73c473103fac0986161b6a52bd302a4494e15d51fd809543584", previousRun=RUN, previousArtifact=15310183432, previousArchiveSha256=ARCHIVE, source=SOURCE,
                     packageIdentity=DELIVERY, rawPackageIdentity=RAW, origin=ORIGIN,
                     milestones=list(EXPECTED), previousEventsSha256=sha(z.read(events_path)),
                     previousJourneyReceiptSha256=sha(z.read(receipt_path)), copiedLedgerSha256=sha(ledger_bytes),
                     lastObserved=last, playerName="Valoria QA", previousChromiumReceiptSha256=sha(z.read("browser/playtest.json")),
                     previousWebKitReceiptSha256=sha(z.read("webkit/playtest.json")), physicalIphone=False)
        require(chromium["sessions"]["reopened"]["checkpoints"][0]["playerName"] == wk["sessions"]["reopened"]["checkpoints"][0]["playerName"] == proof["playerName"], "Unexpected test name")
        out.parent.mkdir(exist_ok=True, parents=True)
        with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
            stage = Path(tmp) / "evidence"
            for name in sorted(files):
                dest = stage / name
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(z.read(name))
            (stage / "ordinary-journey/prior-incomplete-receipt.json").write_bytes(z.read(receipt_path))
            record(stage / "ordinary-journey/resume-origin.json", proof)
            if out.exists():
                require(not any(out.iterdir()), "Destination changed during verification")
                out.rmdir()
            stage.rename(out)


def verify_observed_reopen(out, frame, save, source, package_identity):
    proof = read((Path(out) / "resume-origin.json").read_bytes())
    require((source, package_identity, proof["source"], proof["previousArchiveSha256"], proof["packageIdentity"]) ==
            (SOURCE, DELIVERY, SOURCE, ARCHIVE, DELIVERY), "Wrong resumed player")
    last = proof["lastObserved"]
    keys = ("bastion", "objective", "revision", "wood", "stone", "trained", "march", "clock", "timeScale")
    observed = {key: frame[key] for key in keys}
    require(all(observed[k] == last[k] for k in keys), "Reopened progression differs from prior observation: " + str(observed))
    require(save["PlayerName"] == proof["playerName"] and frame["sawmill"] == 1 and frame["barracks"] == 0,
            "Copied protagonist or buildings differ before input")
    record(Path(out) / "observed-reopen.json", dict(source=source, packageIdentity=package_identity,
           previousRun=RUN, observedBeforeInput=observed, sawmill=1, barracks=0, playerName=save["PlayerName"]))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    for k in ("archive","delivery","out","state"):
        p.add_argument("--"+k,type=Path,required=True)
    p.add_argument("--source",required=True)
    p.add_argument("--previous-run",required=True,type=int)
    p.add_argument("--previous-sha256",required=True)
    a=p.parse_args()
    prepare(a.archive,a.source,a.delivery,a.previous_sha256,a.previous_run,a.out,a.state)
