"""Validate exact private WebGL runtime evidence for the open council repair."""
import argparse
import json
import re
from pathlib import Path

from private_build import digest, measure, need, read

MILESTONES = {
    "name": 1, "bastion-2": 2, "bastion-3": 3, "bastion-4": 4,
    "iv-council-open": 4, "iv-production-chosen": 4, "bastion-5": 5,
    "v-objectives-complete": 5, "v-objectives-reopened": 5,
}


def verify(package, source, evidence, request):
    package, evidence = package.resolve(), evidence.resolve()
    need(package != evidence and not package.is_relative_to(evidence) and not evidence.is_relative_to(package),
         "Package and profile must remain outside exported evidence")
    need(re.fullmatch(r"[0-9a-f]{40}", source) and request["repair_pr"] == 202 and
         (request["source_commit"], request["target"], request["suite"]) == (source, "council", "council-player"),
         "Unexpected source, PR, or suite")
    manifest = read(package / "manifest.json")
    need((manifest["source"], manifest["target"], manifest["status"]) == (source, "WebGL", "PRIVATE_PACKAGE_VERIFIED")
         and all(manifest[k] == v for k,v in measure(package / "player").items()), "Private WebGL package changed")
    identity = digest(package / "manifest.json")
    browser_receipts = {}
    for name, folder in (("chromium","browser"), ("webkit","webkit")):
        path = evidence / folder / "playtest.json"
        r = read(path)
        need((r["source"], r["packageManifestSha256"], r["engine"], r["status"], r["physicalIphone"])
             == (source, identity, name, "OBSERVED", False), "Browser receipt mismatch: "+name)
        need(set(r["sessions"]) == {"fresh", "reopened"}, "Incomplete browser sessions: "+name)
        for session in r["sessions"].values():
            need(session["mainDocumentNavigations"] == 1 and not session["pageErrors"] and session["contextEvents"] == [],
                 "Browser session failed: "+name)
        browser_receipts[name] = digest(path)
    journey = evidence / "ordinary-journey"
    route = read(journey / "receipt.json")
    need((route["source"], route["packageIdentity"], route["status"], route["stageRequested"], route["continuousJourneyVerified"])
         == (source, identity, "CONTINUOUS_I_V_REOPENED", "v", True) and re.fullmatch(r"http://127\.0\.0\.1:[0-9]+", route["origin"]),
         "Missing continuous journey on the private player")
    need(route["reopenedPriority"] == "production" and route["reopenedState"]["bastion"] == 5 and
         route["reopenedState"]["objective"] == "b5.complete", "Lost council choice or progress after closing and reopening")
    observations = {}
    for line in (journey / "events.ndjson").read_text(encoding="utf-8").splitlines():
        event = json.loads(line)
        if event.get("kind") != "evidence":
            continue
        row = event["payload"]
        label = row["label"]
        if label not in MILESTONES:
            continue
        need(label not in observations and row["state"]["bastion"] == MILESTONES[label] and
             row["state"]["clock"] == "SystemClock" and row["state"]["timeScale"] == 1,
             "Unexpected milestone, clock or tier: "+label)
        name = row["image"]
        need(re.fullmatch(r"[0-9]+-"+re.escape(label)+r"\.png", name), "Invalid milestone image")
        image = journey / name
        need(image.read_bytes()[:8] == b"\x89PNG\r\n\x1a\n" and digest(image) == row["sha256"], "Missing or changed image: "+label)
        if label != "v-objectives-reopened":
            stamp = route["milestones"][label]
            need(stamp["sha256"] == row["sha256"] and stamp["tier"] == MILESTONES[label], "Journey checkpoint mismatch: "+label)
        observations[label] = row["sha256"]
    need(list(observations) == list(MILESTONES), "Council selection, transitions or reopening evidence missing or out of order")
    return {"status": "COUNCIL_PRIVATE_PLAYER_VERIFIED", "repairPR": 202, "source": source, "requestId":request["request_id"],
            "packageManifestSha256": identity, "browsers": browser_receipts, "journeyReceiptSha256": digest(journey / "receipt.json"),
            "milestones": observations, "physicalIphone": False}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("package","evidence","request"):
        parser.add_argument("--"+name, type=Path, required=True)
    parser.add_argument("--source", required=True)
    args = parser.parse_args()
    result = verify(args.package, args.source, args.evidence, read(args.request))
    dest = args.evidence / "council-player.json"
    with dest.open("x",encoding="utf-8") as handle:
        json.dump(result, handle, indent=2)
        handle.write("\n")
