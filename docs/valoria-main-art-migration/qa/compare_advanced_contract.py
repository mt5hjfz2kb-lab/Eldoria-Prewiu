"""Fail closed on changed world hotspot contract in matched native captures."""
import argparse
import contextlib
import hashlib
import json
from pathlib import Path
import re
import sys
import zipfile

LABELS = ("city-level-4", "city-level-5", "bastion-before-priority",
          "council-before-priority", "objective-expanded", "world-preset-2",
          "world-preset-1", "world-preset-0", "three-active-marches", "regional-boar", "regional-spawnling")
EXPECTED = {f"real-unity-{label}-{size}" for label in LABELS
            for size in ("390x844", "844x390")}


def need(condition, message):
    if not condition:
        raise ValueError(message)


@contextlib.contextmanager
def reader(path):
    if path.is_dir():
        yield lambda name: (path / name).read_bytes()
    else:
        with zipfile.ZipFile(path) as archive:
            yield archive.read


def capture(read, sha, target, request, run, attempt):
    def obj(name):
        return json.loads(read(name).decode("utf-8-sig"))
    manifest = obj("manifest.json")
    provenance = obj("capture-source.json")
    need(manifest["sourceCommit"] == sha and manifest["status"] == "CAPTURED",
         "Unverified native source")
    need((provenance["source"], provenance["target"], provenance["requestCommit"],
          str(provenance["run"]), str(provenance["attempt"])) ==
         (sha, target, request, run, attempt), "Incorrect capture provenance")
    if target == "main":
        need(provenance.get("verifiedMainRepairPR") == 202, "Incorrect Main reference")
    suite = manifest["runs"]["advanced"]
    need(set(manifest["runs"]) == {"advanced"} and suite["exit"] == 0 and
         not suite["missingExpected"], "Advanced suite did not complete")
    rows = suite["samples"]
    need(len(rows) == len(EXPECTED) and {r["state"] for r in rows} == EXPECTED,
         "Advanced matrix incomplete")
    states = {}
    for row in rows:
        state = row["state"]
        base = "advanced/" + state
        raw = read(base + ".inventory.json")
        png = read(base + ".png")
        need(hashlib.sha256(raw).hexdigest() == row["inventorySha256"] and
             hashlib.sha256(png).hexdigest() == row["screenshotSha256"],
             "Changed native evidence: " + state)
        inventory = json.loads(raw.decode("utf-8-sig"))
        sample = obj(base + ".sample.json")
        need(sample["sourceCommit"] == inventory["sourceCommit"] == sha and
             sample["state"] == inventory["state"] == state and
             sample["frame"] == inventory["frame"] and
             sample["screenshotSha256"] == row["screenshotSha256"] and
             (sample["width"], sample["height"]) == (row["width"], row["height"]),
             "Mismatched observation: " + state)
        states[state] = (sample, inventory)
    kit = {k: manifest[k] for k in ("projectVersion", "driverSha256", "cityProbeSha256",
                                     "probeSha256", "launcherSha256")}
    return kit, states


def index(rows, keys):
    result = {tuple(row[k] for k in keys): row for row in rows}
    need(len(rows) == len(result), "Duplicate spatial identity")
    return result


def differences(left, right):
    """All hotspot identities and fields must match, even when inactive."""
    result = []
    for group, keys in (("hotspots", ("id", "key", "kind", "ordinal")),
                        ("projectedMarchRoutes", ("key", "kind", "ordinal"))):
        a, b = index(left[group], keys), index(right[group], keys)
        if group == "hotspots":
            need(bool(a) and bool(b), "Missing hotspot observations")
        for key in sorted(a.keys() | b.keys()):
            if key not in a or key not in b:
                result.append({"group": group, "key": key, "missing": "main" if key not in a else "candidate"})
            elif a[key] != b[key]:
                fields = {k: [a[key].get(k), b[key].get(k)] for k in a[key].keys() | b[key].keys()
                          if a[key].get(k) != b[key].get(k)}
                result.append({"group": group, "key": key, "fields": fields})
    # Validate direct collider ownership and layer independent of renderer paths.
    # Full numeric collider geometry remains covered by the spatial comparator.
    def direct(rows):
        selected = [r for r in rows if r.get("directHotspotIds")]
        return index(selected, ("key", "kind", "ordinal"))
    a, b = direct(left["colliders3D"]), direct(right["colliders3D"])
    need(bool(a) and bool(b), "Missing directly owned pick surfaces")
    fields = ("directHotspotIds", "layer", "active", "enabled", "isTrigger",
              "includeLayers", "excludeLayers", "layerOverridePriority")
    for key in sorted(a.keys() | b.keys()):
        if key not in a or key not in b:
            result.append({"group": "pickCollider", "key": key, "missing": "main" if key not in a else "candidate"})
        else:
            changed = {k: [a[key][k], b[key][k]] for k in fields if a[key][k] != b[key][k]}
            if changed:
                result.append({"group": "pickCollider", "key": key, "fields": changed})
    return result


def compare(main, candidate, base_sha, candidate_sha, run, attempt):
    need(all(re.fullmatch(r"[0-9a-f]{40}", s) for s in (base_sha, candidate_sha)) and
         base_sha != candidate_sha, "Distinct exact commits required")
    with reader(main) as read:
        main_kit, a = capture(read, base_sha, "main", candidate_sha, run, attempt)
    with reader(candidate) as read:
        candidate_kit, b = capture(read, candidate_sha, "integration", candidate_sha, run, attempt)
    need(main_kit == candidate_kit, "Different measurement kit")
    report = {"main": base_sha, "candidate": candidate_sha, "run": run,
              "attempt": attempt, "states": {}}
    for state in sorted(EXPECTED):
        x, y = a[state], b[state]
        for k in ("suite", "state", "camera", "cameraTarget", "scene", "unity", "graphicsDevice",
                  "width", "height", "editorWidth", "editorHeight", "mode"):
            need(x[0][k] == y[0][k], "Different capture conditions: " + state + "/" + k)
        report["states"][state] = differences(x[1], y[1])
    report["status"] = "FAIL" if any(report["states"].values()) else "PASS_HOTSPOT_AND_ROUTE_CONTRACT"
    return report


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    for name in ("main", "candidate", "output"):
        p.add_argument(name, type=Path)
    for name in ("base_sha", "candidate_sha", "run", "attempt"):
        p.add_argument(name)
    a = p.parse_args()
    need(not a.output.exists(), "Use a fresh output")
    report = compare(a.main, a.candidate, a.base_sha, a.candidate_sha, a.run, a.attempt)
    a.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(report["status"])
    sys.exit(report["status"] == "FAIL")
