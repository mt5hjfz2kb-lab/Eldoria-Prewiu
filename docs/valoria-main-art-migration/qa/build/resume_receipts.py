"""Authenticate and carry retained private Council checkpoints to isolated continuations."""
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


from resume_v import RUN_V, ARCHIVE_V, MEMBERS_V
from resume_final import RUN_FINAL, ARCHIVE_FINAL, MEMBERS_FINAL

RUN_III = 46273369162
ARCHIVE_III = "2a9301c24eea8201e1c1f09021dc39c6ac09480a4d279379c0b8a3b445d628a4"
ARCHIVES = {RUN: ARCHIVE, RUN_III: ARCHIVE_III, RUN_V: ARCHIVE_V, RUN_FINAL: ARCHIVE_FINAL}
MEMBER_HASHES = {RUN_FINAL: MEMBERS_FINAL, RUN_V: MEMBERS_V, RUN: "482b45ded27cd73c473103fac0986161b6a52bd302a4494e15d51fd809543584",
                 RUN_III: "b6bee70e62f2a9391c242a54a3ca58c09f6faa7868c8e7db8e87a364475a576d"}
TIERS_III = {
    "name": 1,
    "sawmill-1": 1,
    "bastion-2": 2,
    "barracks-1": 2,
    "trained-20": 2,
    "ii-second-recruitment-offer": 2,
    "trained-40": 2,
    "sawmill-2": 2,
    "barracks-2": 2,
    "army-confirmed": 2,
    "engendro-victory": 2,
    "bastion-3": 3,
    "granary-1": 3,
    "granary-2": 3,
    "sawmill-3": 3,
    "barracks-3": 3,
    "granary-3": 3,
    "lyra-recruited": 3,
    "lyra-recruitment-portrait": 3,
    "navigation-incomplete": 3,
}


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


def member_map(run=RUN):
    encoded = Path(__file__).with_name(f"resume-{run}-members.json").read_bytes()
    require(sha(encoded) == MEMBER_HASHES[run], "Unexpected prior artifact member manifest")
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
def authenticated_archive(path, previous_run=RUN):
    require(previous_run in ARCHIVES, "Unrecognized archive run")
    if path.is_file():
        require(file_sha(path) == ARCHIVES[previous_run], "Unexpected prior archive bytes")
        with zipfile.ZipFile(path) as archive:
            yield archive
        return
    require(path.is_dir() and not path.is_symlink(), "Missing prior evidence directory")
    members = member_map(previous_run)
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


def verify_closed_copy(state, receipt_path):
    from copy_journey_checkpoint import census, durable_roots, extended

    require(receipt_path is not None and receipt_path.is_file(), "Missing offline copy receipt")
    root = extended(state)
    require(not (root / "runner.lock").exists() and
            not any((root / "profile" / name).exists() or (root / "profile" / name).is_symlink()
                    for name in ("SingletonLock", "SingletonSocket", "SingletonCookie")),
            "Copied profile is already in use")
    files = census(root)
    packed = json.dumps(files, sort_keys=True, separators=(",", ":")).encode()
    expected = dict(scope="original-origin-indexeddb-and-durable-settings", roots=durable_roots(root),
                    files=len(files), bytes=sum(size for size, _ in files.values()), treeSha256=sha(packed))
    require(read(receipt_path.read_bytes()) == expected, "Closed profile differs from offline copy receipt")


def verify_inherited(z, last, route, events, files, original):
    journey = "ordinary-journey/"
    origin_path = journey + "resume-origin.json"
    reopened_path = journey + "observed-reopen.json"
    old_receipt = journey + "prior-incomplete-receipt.json"
    event_path = journey + "events.ndjson"
    origin = read(z.read(origin_path))
    reopened = read(z.read(reopened_path))
    old_route = read(z.read(old_receipt))
    require((origin["previousRun"], origin["previousArtifact"], origin["previousArchiveSha256"],
             origin["memberManifestSha256"], origin["milestones"]) ==
            (RUN, 15310183432, ARCHIVE, MEMBER_HASHES[RUN], list(EXPECTED)), "Wrong ancestor checkpoint")
    require((origin["source"], origin["origin"], origin["packageIdentity"], origin["rawPackageIdentity"],
             origin["physicalIphone"]) == (SOURCE, ORIGIN, DELIVERY, RAW, False), "Wrong ancestor identity")
    require(sha(z.read(old_receipt)) == origin["previousJourneyReceiptSha256"] == original[journey+"receipt.json"][1],
            "Ancestor receipt changed")
    require((old_route["source"], old_route["origin"], old_route["packageIdentity"], old_route["status"]) ==
            (SOURCE, ORIGIN, DELIVERY, "INCOMPLETE") and old_route["error"].startswith("enter world {"),
            "Ancestor stopping receipt changed")
    old_last = ast.literal_eval(old_route["error"].removeprefix("enter world "))
    require(origin["lastObserved"] == old_last and (reopened["source"], reopened["packageIdentity"],
            reopened["previousRun"], reopened["playerName"], reopened["sawmill"], reopened["barracks"]) ==
            (SOURCE, DELIVERY, RUN, "Valoria QA", 1, 0), "Ancestor reopening differs")
    require(reopened["observedBeforeInput"] == {k: old_last[k] for k in
            ("bastion", "objective", "revision", "wood", "stone", "trained", "march", "clock", "timeScale")},
            "Ancestor state did not reopen")
    length, prefix_sha = original[event_path]
    data = z.read(event_path)
    require(len(data) > length and sha(data[:length]) == origin["previousEventsSha256"] == prefix_sha,
            "Ancestor event prefix changed")
    appended = [json.loads(line) for line in data[length:].splitlines() if line]
    require(appended and appended[0]["kind"] == "start" and
            all(appended[0]["payload"][k] == v for k,v in reopened["observedBeforeInput"].items()),
            "Continued event log did not begin on the verified ancestor")
    for name in original:
        if name in files and name != event_path:
            require(sha(z.read(name)) == original[name][1], "Ancestor evidence changed: " + name)
    for key, name in (("previousChromiumReceiptSha256", "browser/playtest.json"),
                      ("previousWebKitReceiptSha256", "webkit/playtest.json")):
        require(origin[key] == original[name][1], "Ancestor browser receipt differs")
    copy = read(z.read("checkpoint-copy.json"))
    require(copy["scope"] == "original-origin-indexeddb-and-durable-settings" and copy["files"] > 0 and
            copy["bytes"] > 0 and re.fullmatch("[a-f0-9]{64}", copy["treeSha256"]), "Invalid prior offline copy")
    # TimeoutError kept the last tick at 1397; the screenshot sampled the next tick.
    # The exact log records one final capture after the last ordinary input.
    tail = events[-2:]
    require(len(tail) == 2 and tail[0]["kind"] == "click" and
            tail[0]["payload"] == {"point":[48,760], "revisionBefore":1331} and
            tail[1]["kind"] == "evidence" and tail[1]["payload"]["label"] == "navigation-incomplete",
            "Unexpected terminal input sequence")
    alternate = tail[1]["payload"]["state"]
    require((last["wood"], last["stone"], last["trained"], last["march"]) == (1242, 1332, 40, "idle") and
            alternate == dict(last, revision=1398) and
            datetime.fromisoformat(route["began"]) <= datetime.fromisoformat(tail[0]["utc"]) <=
            datetime.fromisoformat(tail[1]["utc"]) <= datetime.fromisoformat(route["ended"]),
            "Terminal observations disagree")
    historical = journey + f"history/{RUN_III}/"
    return alternate, {origin_path: historical+"resume-origin.json", reopened_path: historical+"observed-reopen.json",
                       old_receipt: historical+"prior-incomplete-receipt.json",
                       "checkpoint-copy.json": historical+"checkpoint-copy.json"}


def prepare(archive, source, delivery, previous_sha256, previous_run, out, state, copy_receipt=None):
    if previous_run in (RUN_V,RUN_FINAL):
        from resume_v import prepare as prepare_v
        return prepare_v(archive, source, delivery, previous_sha256, previous_run, out, state, copy_receipt)
    require(previous_run in ARCHIVES and (source, previous_sha256) == (SOURCE, ARCHIVES[previous_run]),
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
    with authenticated_archive(archive, previous_run) as z:
        names = z.namelist()
        require(len(names) == len(set(names)), "Duplicate archive entries")
        tier_three = previous_run == RUN_III
        original_members = member_map(RUN)
        if tier_three:
            require(set(names) == set(member_map(RUN_III)), "Unexpected tier III archive roster")
            verify_closed_copy(state, copy_receipt)
            require(file_sha(delivery / "raw-manifest.json") == RAW, "Wrong local raw receipt")
        else:
            require(sha(z.read("manifest.json")) == DELIVERY and sha(z.read("raw-manifest.json")) == RAW,
                    "Archive manifests differ")
        for name, expected in (("packed-assets.json", manifest["packedSha256"]), ("web-build.json", manifest["receiptSha256"]),
                               ("delivery-integrity.json", manifest["deliveryIntegritySha256"])):
            require(file_sha(delivery / name) == expected and original_members[name][1] == expected and
                    (tier_three or sha(z.read(name)) == expected), "Local delivery evidence differs: " + name)
        files, chromium = verify_browser(z, "browser", "chromium", manifest["packageBytes"])
        wk_files, wk = verify_browser(z, "webkit", "webkit", manifest["packageBytes"])
        files |= wk_files
        receipt_path = "ordinary-journey/receipt.json"
        route = read(z.read(receipt_path))
        require((route["status"],route["source"],route["origin"],route["packageIdentity"],route["stageRequested"]) ==
                ("INCOMPLETE", SOURCE, ORIGIN, DELIVERY, "v"), "Prior journey identity mismatch")
        prefix = "return to city " if tier_three else "enter world "
        require(route["error"].startswith(prefix + "{"), "Unexpected stopping point")
        last = ast.literal_eval(route["error"].removeprefix(prefix))
        expected_stop = (3, "b3.complete", 1397) if tier_three else (2, "b2.build-barracks", 35)
        require((last["bastion"], last["objective"], last["revision"]) == expected_stop and
                (last["clock"], last["timeScale"]) == ("SystemClock", 1), "Unexpected last observed state")
        events_path = "ordinary-journey/events.ndjson"
        events = [json.loads(ln) for ln in z.read(events_path).splitlines() if ln]
        require(events[0]["kind"] == "start" and events[0]["payload"]["bastion"] == 1 and
                events[0]["payload"]["objective"] == "b1.build-sawmill", "Prior progression did not start in Bastion I")
        stamps = [datetime.fromisoformat(e["utc"]) for e in events]
        require(stamps == sorted(stamps), "Prior event order changed")
        milestones = [e["payload"] for e in events if e["kind"] == "evidence"]
        expected = tuple(TIERS_III) if tier_three else EXPECTED
        require(tuple(row["label"] for row in milestones) == expected and set(ledger["milestones"]) == set(expected),
                "Mismatch between prior event log and private progression ledger")
        for row in milestones:
            label = row["label"]
            saved = ledger["milestones"][label]
            require(re.fullmatch(r"[0-9]+-" + re.escape(label) + r"\.png", row["image"]), "Invalid milestone filename")
            require(row["sha256"] == saved["sha256"] and row["state"]["bastion"] == saved["tier"]
                    and row["state"]["clock"] == "SystemClock" and row["state"]["timeScale"] == 1, "Milestone mismatch: " + label)
            if tier_three:
                require(saved["tier"] == TIERS_III[label], "Wrong ledger tier: " + label)
            pic = "ordinary-journey/" + row["image"]
            small_png(z, pic, saved["sha256"])
            files.add(pic)
        files.add(events_path)
        inherited = {}
        if tier_three:
            alternate, inherited = verify_inherited(z, last, route, events, files, original_members)
        require({n for n in names if n.startswith("ordinary-journey/")} ==
                {n for n in files | set(inherited) if n.startswith("ordinary-journey/")} | {receipt_path},
                "Unlinked prior journey evidence")
        proof = dict(previousArchiveTransport=("verified-zip" if archive.is_file() else "verified-extracted-members"),
                     memberManifestSha256=MEMBER_HASHES[previous_run], previousRun=previous_run,
                     previousArtifact=15317023994 if tier_three else 15310183432, previousArchiveSha256=previous_sha256, source=SOURCE,
                     packageIdentity=DELIVERY, rawPackageIdentity=RAW, origin=ORIGIN,
                     milestones=list(expected), previousEventsSha256=sha(z.read(events_path)),
                     previousJourneyReceiptSha256=sha(z.read(receipt_path)), copiedLedgerSha256=sha(ledger_bytes),
                     lastObserved=last, playerName="Valoria QA", previousChromiumReceiptSha256=sha(z.read("browser/playtest.json")),
                     previousWebKitReceiptSha256=sha(z.read("webkit/playtest.json")), physicalIphone=False)
        if tier_three:
            proof["lastScreenshotObservation"] = alternate
            proof["lastScreenshotSha256"] = events[-1]["payload"]["sha256"]
            proof["closedCheckpointCopySha256"] = file_sha(copy_receipt)
        require(chromium["sessions"]["reopened"]["checkpoints"][0]["playerName"] == wk["sessions"]["reopened"]["checkpoints"][0]["playerName"] == proof["playerName"], "Unexpected test name")
        out.parent.mkdir(exist_ok=True, parents=True)
        with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
            stage = Path(tmp) / "evidence"
            for name in sorted(files):
                dest = stage / name
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(z.read(name))
            for name, target in inherited.items():
                dest = stage / target
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(z.read(name))
            (stage / "ordinary-journey/prior-incomplete-receipt.json").write_bytes(z.read(receipt_path))
            record(stage / "ordinary-journey/resume-origin.json", proof)
            if out.exists():
                require(not any(out.iterdir()), "Destination changed during verification")
                out.rmdir()
            stage.rename(out)


def verify_observed_reopen(out, frame, save, source, package_identity, private_state=None, page=None):
    proof = read((Path(out) / "resume-origin.json").read_bytes())
    run = proof["previousRun"]
    require(run in ARCHIVES and (source, package_identity, proof["source"], proof["previousArchiveSha256"],
            proof["packageIdentity"], proof["origin"]) == (SOURCE, DELIVERY, SOURCE, ARCHIVES[run], DELIVERY, ORIGIN),
            "Wrong resumed player")
    last = proof["lastObserved"]
    require(save["PlayerName"] == proof["playerName"] == "Valoria QA", "Copied protagonist differs before input")
    if run in (RUN_III,RUN_V,RUN_FINAL):
        from read_closed_save import verify_elapsed
        require(private_state is not None and page is not None, "Missing closed checkpoint and persistence observer")
        measured = verify_elapsed(Path(out), Path(private_state), page, frame, save, proof)
        observed = measured["observed"]
        chapter = save["ChapterThree"]
        expected_levels=(5,5,5,True) if run==RUN_FINAL else (3,3,3,True)
        require((frame["sawmill"],frame["barracks"],chapter["GranaryLevel"],chapter["LyraRecruited"])==expected_levels,"Buildings or Lyra differ before input")
        if run==RUN_FINAL:
            require((frame["bastion"],chapter["StoneworksLevel"],chapter["DevelopmentPriority"],chapter["AshStalkerDefeated"])==(5,4,"production",True),"Late V progression differs before input")
        if run == RUN_V:
            require((frame["bastion"],chapter["StoneworksLevel"],chapter["DevelopmentPriority"]) == (5,0,"production"), "V priority or quarry changed before input")
        extra = dict(matchedEvidence="closed-save-evidence.json", matchedEvidenceSha256=measured["closedSha256"],
                     measuredOfflineProduction=measured, granary=chapter["GranaryLevel"],
                     lyraRecruited=chapter["LyraRecruited"])
    else:
        keys = ("bastion", "objective", "revision", "wood", "stone", "trained", "march", "clock", "timeScale")
        observed = {key: frame[key] for key in keys}
        require(all(observed[k] == last[k] for k in keys), "Reopened progression differs: " + str(observed))
        require(frame["sawmill"] == 1 and frame["barracks"] == 0, "Copied buildings differ before input")
        extra = {}
    record(Path(out) / "observed-reopen.json", dict(source=source, packageIdentity=package_identity,
           previousRun=run, observedBeforeInput=observed, sawmill=frame["sawmill"], barracks=frame["barracks"],
           playerName=save["PlayerName"], **extra))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    for k in ("archive","delivery","out","state"):
        p.add_argument("--"+k,type=Path,required=True)
    p.add_argument("--source",required=True)
    p.add_argument("--previous-run",required=True,type=int)
    p.add_argument("--previous-sha256",required=True)
    p.add_argument("--copy-receipt", type=Path)
    a=p.parse_args()
    prepare(a.archive,a.source,a.delivery,a.previous_sha256,a.previous_run,a.out,a.state,a.copy_receipt)
