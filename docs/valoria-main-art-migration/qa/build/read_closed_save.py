"""Observe the copied private Unity save and its native offline-production commits."""
import argparse
import base64
import copy
import hashlib
import json
import os
import plistlib
import re
import shutil
import tempfile
from contextlib import contextmanager
from datetime import datetime, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
from xml.etree import ElementTree

from copy_journey_checkpoint import census, extended
from resume_receipts import DELIVERY, ORIGIN, RUN_III, RUN_V, RUN_FINAL, SOURCE, read, record, require, sha

PREF = "eldoria.save.eldoria-unity-slice-owner-i-ii-v1.json"
SOURCE_DIR = "Unity/Assets/Eldoria/Scripts/"
BASE = dict(source=SOURCE, origin=ORIGIN, packageIdentity=DELIVERY)
LIMIT = 8 << 20

# Enumerate existing databases only. Abort an unexpected version creation and
# never ask the neutral browser to run Unity or fetch a page outside loopback.
CLOSED_JS = r"""async () => {
  const files = [], databases = await indexedDB.databases();
  for (const entry of databases) {
    if (!entry.name || !/^\/?idbfs(?:\/|$)/i.test(entry.name)) continue;
    const db = await new Promise((ok, fail) => {
      const q = indexedDB.open(entry.name);
      q.onupgradeneeded = () => { q.transaction.abort(); };
      q.onsuccess = () => ok(q.result); q.onerror = () => fail(Error("Cannot read existing DB"));
    });
    try {
      if (!db.objectStoreNames.contains("FILE_DATA")) continue;
      await new Promise((ok, fail) => {
        const tx = db.transaction("FILE_DATA", "readonly");
        tx.oncomplete = ok; tx.onerror = tx.onabort = () => fail(Error("IDB read failed"));
        const cursor = tx.objectStore("FILE_DATA").openCursor();
        cursor.onsuccess = () => {
          const c = cursor.result; if (!c) return;
          if (typeof c.key === "string" && /\/playerprefs$/i.test(c.key)) {
            const bytes = c.value.contents;
            if (!(bytes instanceof Uint8Array) || bytes.byteLength > 8388608) { tx.abort(); return; }
            let body = "";
            for (let i=0;i<bytes.length;i+=16384) body += String.fromCharCode(...bytes.subarray(i,i+16384));
            files.push({db:entry.name, key:c.key, body:btoa(body)});
          }
          c.continue();
        };
      });
    } finally { db.close(); }
  }
  return files;
}"""

# Capture only the IDBFS PlayerPrefs value after the original request succeeds.
# Copy its native bytes at put time; preserve arguments, receiver, return and
# exceptions. No transaction or game command is initiated by this observer.
WATCH_JS = r"""(() => {
  const samples = [], errors = [];
  let active = true;
  const inputs = {game:0, launcher:0};
  for (const event of ["pointerdown","touchstart","keydown","click","wheel"]) {
    addEventListener(event, e => {
      if (!active || !e.isTrusted) return;
      const button = e.target instanceof Element ? e.target.closest("button#play") : null;
      if (button && !button.closest("canvas")) inputs.launcher++;
      else inputs.game++;
    },true);
  }
  for (const method of ["put","add"]) {
    const proto = IDBObjectStore.prototype, descriptor = Object.getOwnPropertyDescriptor(proto,method);
    const original = descriptor.value;
    function observed(value, key) {
      const request = Reflect.apply(original,this,arguments);
      if (active) {
        try {
          if (this.name === "FILE_DATA" && typeof key === "string" && /\/playerprefs$/i.test(key)) {
            const bytes = value.contents;
            if (!(bytes instanceof Uint8Array) || bytes.byteLength > 8388608 || samples.length >= 100)
              throw Error("unsupported PlayerPrefs write");
            const snapshot = bytes.slice(), db = this.transaction.db.name;
            let body = "";
            for (let i=0;i<snapshot.length;i+=16384) body += String.fromCharCode(...snapshot.subarray(i,i+16384));
            const sample = {db,key,index:samples.length,body:btoa(body),committed:false};
            samples.push(sample);
            this.transaction.addEventListener("complete",()=>{sample.committed=true;},{once:true});
            this.transaction.addEventListener("abort",()=>{errors.push("native transaction aborted");},{once:true});
          }
        } catch (_) { errors.push("failed to observe native write"); }
      }
      return request;
    }
    Object.defineProperty(proto,method,{...descriptor,value:observed});
  }
  Object.defineProperty(window,"__eldoriaClosedSaveProbe",{value:(stop) => {
    if (stop) active=false;
    return {errors,inputs,samples:samples.filter(s=>s.committed)};
  }});
})();"""


def watch_reopen(context):
    context.add_init_script(script=WATCH_JS)


def fingerprint(value):
    return sha(json.dumps(value, ensure_ascii=True, sort_keys=True, separators=(",", ":")).encode())


def pref_value(raw):
    require(0 < len(raw) <= LIMIT, "Unexpected PlayerPrefs length")
    if raw.startswith(b"bplist00"):
        value = plistlib.loads(raw)[PREF]
        return json.loads(value)
    if raw.lstrip().startswith((b"<?xml", b"<unity_prefs", b"<plist")):
        dom = ElementTree.fromstring(raw)
        values = [e.text or "" for e in dom.iter() if e.get("name") == PREF]
        for dictionary in dom.iter("dict"):
            children = list(dictionary)
            values.extend(children[i+1].text or "" for i,e in enumerate(children[:-1])
                          if e.tag == "key" and e.text == PREF and children[i+1].tag in ("string", "data"))
        require(len(values) == 1, "Expected one canonical preference")
        value = values[0].strip()
        src = value if value.startswith("{") else base64.b64decode(value, validate=True).decode()
        return json.loads(src)
    # Unity binary preferences store the key next to its length-prefixed value.
    # JsonUtility writes pretty UTF-8 beginning with SchemaVersion. Never select
    # a different key or a JSON object elsewhere in the file.
    key = PREF.encode()
    require(raw.count(key) == 1, "Expected one canonical owner key in PlayerPrefs")
    tail = raw.split(key, 1)[1]
    match = re.search(rb'\{\s*"SchemaVersion"\s*:', tail[:256])
    require(match is not None and match.start() < 96 and
            not re.search(rb'[a-zA-Z]{4,}', tail[:match.start()]), "Unrecognized canonical PlayerPrefs encoding")
    value, _ = json.JSONDecoder().raw_decode(tail[match.start():].decode("utf-8", errors="surrogateescape"))
    return value


@contextmanager
def neutral_origin():
    class Empty(BaseHTTPRequestHandler):
        def do_GET(self):
            if self.path != "/closed-proof":
                self.send_error(404)
                return
            self.send_response(200)
            self.send_header("Content-Type", "text/html")
            self.send_header("Content-Security-Policy", "default-src 'none'")
            self.end_headers()
            self.wfile.write(b"<!doctype html><title>Private local checkpoint reader</title>")
        def log_message(self, *_):
            pass
    with ThreadingHTTPServer(("127.0.0.1", 8211), Empty) as server:
        worker = Thread(target=server.serve_forever, daemon=True)
        worker.start()
        try:
            yield
        finally:
            server.shutdown()
            worker.join()


def capture_closed(state, output, evidence):
    from playwright.sync_api import sync_playwright
    from webgl_player import find_browser

    state = extended(state)
    require(extended(output).parent == state, "Private save proof must stay in its own checkpoint")
    require(not output.exists() and not evidence.exists(), "Occupied proof destination")
    root = state / "profile/Default/IndexedDB"
    observed = read((evidence.parent/"resume-origin.json").read_bytes())
    require(observed["previousRun"] in (RUN_III,RUN_V,RUN_FINAL) and
            read((state/"identity.json").read_bytes()) == BASE, "Wrong private checkpoint")
    before = census(state)
    public_copy = evidence.parent.parent / "checkpoint-copy.json"
    require(public_copy.is_file() and sha(public_copy.read_bytes()) == observed["closedCheckpointCopySha256"] and
            fingerprint(before) == read(public_copy.read_bytes())["treeSha256"], "Closed checkpoint tree mismatch")
    with tempfile.TemporaryDirectory(prefix="closed-save-proof-") as tmp:
        clone = Path(tmp)/"profile"
        target = clone/"Default/IndexedDB"
        target.mkdir(parents=True)
        for name in ("http_127.0.0.1_8211.indexeddb.leveldb", "http_127.0.0.1_8211.indexeddb.blob"):
            if (root/name).exists():
                shutil.copytree(root/name,target/name)
        with neutral_origin(), sync_playwright() as playwright:
            exe = find_browser(playwright)
            require(exe, "Pinned private browser unavailable")
            ctx = playwright.chromium.launch_persistent_context(str(clone), executable_path=str(exe),
                    headless=True, service_workers="block", args=["--disable-background-networking","--no-sandbox"])
            try:
                ctx.route("**/*",lambda r: r.continue_() if r.request.url == ORIGIN+"/closed-proof" else r.abort())
                page = ctx.pages[0] if ctx.pages else ctx.new_page()
                page.goto(ORIGIN+"/closed-proof",wait_until="load")
                found = page.evaluate(CLOSED_JS)
            finally:
                ctx.close()
    require(census(state) == before, "Inspection changed the measured profile")
    candidates = []
    for entry in found:
        raw = base64.b64decode(entry["body"], validate=True)
        # A binary plist can encode the key as UTF-16BE. Verify membership with its parser.
        if PREF.encode() in raw or (raw.startswith(b"bplist00") and PREF in plistlib.loads(raw)):
            candidates.append((entry, raw, pref_value(raw)))
    require(len(candidates) == 1, "Expected one owner save in measured IDBFS; preference files="+str(len(found))+
            ", identified="+str(len(candidates)))
    entry, raw, value = candidates[0]
    if observed["previousRun"] in (RUN_V,RUN_FINAL):
        from resume_v import check_closed_v
        from resume_final import check_closed
        if observed["previousRun"]==RUN_FINAL:check_closed_v=check_closed
        route=read((evidence.parent/"prior-incomplete-receipt.json").read_bytes())
        events=[json.loads(line) for line in (evidence.parent/"events.ndjson").read_bytes().splitlines()]
        literal=check_closed_v(value,observed,route,events)
        proof=dict(**BASE, db=entry["db"], path=entry["key"], treeSha256=fingerprint(before),
            playerPrefsSha256=sha(raw),saveSha256=fingerprint(value),revision=value["Revision"],
            wood=value["Resources"]["Wood"],stone=value["Resources"]["Stone"],canonicalKey=PREF,
            observedWith="readonly IndexedDB on a separate offline clone",previousRun=observed["previousRun"],
            closedCopySha256=sha(public_copy.read_bytes()),literalStop=literal)
        record(output,dict(public=proof,save=value));record(evidence,proof)
        return
    require((value["PlayerName"], value["BastionLevel"], value["ChapterProgress"]["TrainedArchers"],
            value["March"]["Phase"], value["ChapterThree"]["LyraRecruited"]) ==
            ("Valoria QA",3,40,"idle",True), "Closed save identity/progression mismatch")
    old_copy = Path(__file__).with_name("previous-closed-copy.json")
    require(read(old_copy.read_bytes()) == read(public_copy.read_bytes()),
            "Historical closed checkpoint from run 46280786892/2 differs")
    known = (observed["lastObserved"], observed["lastScreenshotObservation"])
    literal = any((v["revision"], v["wood"], v["stone"]) ==
                  (value["Revision"], value["Resources"]["Wood"], value["Resources"]["Stone"]) for v in known)
    if not literal:
        # Both independent closed copies have the exact same bytes. Only admit
        # a further native flush in the authenticated no-input shutdown interval.
        route = read((evidence.parent/"prior-incomplete-receipt.json").read_bytes())
        events = (evidence.parent/"events.ndjson").read_bytes().splitlines()
        tail = json.loads(events[-1])
        require(tail["kind"] == "evidence" and tail["payload"]["label"] == "navigation-incomplete",
                "Missing terminal screenshot event")
        t0, t1 = utc_ticks(tail["utc"]), utc_ticks(route["ended"])
        until = value["ChapterThree"]["EconomyUtcTicks"]
        require(t0 <= until <= t1 and value["Revision"] > known[1]["revision"] and
                value["Resources"]["Stone"] == known[1]["stone"] and
                value["Resources"]["Wood"] == known[1]["wood"] and
                value["ChapterThree"]["StoneworksLevel"] == 0,
                "Closed preimage differs outside authenticated shutdown")

    proof = dict(**BASE, db=entry["db"], path=entry["key"], treeSha256=fingerprint(before),
                 playerPrefsSha256=sha(raw), saveSha256=fingerprint(value), revision=value["Revision"],
                 wood=value["Resources"]["Wood"],stone=value["Resources"]["Stone"],
                 canonicalKey=PREF, observedWith="readonly IndexedDB on a separate offline clone",
                 previousRun=RUN_III, exactPriorClosedCopySha256=sha(old_copy.read_bytes()), literalStop=literal)
    record(output, dict(public=proof, save=value))
    record(evidence, proof)


def utc_ticks(text):
    # .NET date rounds/truncates to 100 ns. Preserve the seventh fractional digit.
    m = re.fullmatch(r"(.+?)(?:\.(\d{1,7}))?(Z|[+-]\d\d:\d\d)", text)
    require(m is not None, "Invalid observed UTC time")
    stamp = datetime.fromisoformat(m[1]+("+00:00" if m[3]=="Z" else m[3])).astimezone(timezone.utc)
    delta = stamp - datetime(1,1,1,tzinfo=timezone.utc)
    return (delta.days*86400 + delta.seconds)*10_000_000 + int((m[2] or "").ljust(7,"0"))


def differing(a, b, prefix=""):
    if isinstance(a, dict) and isinstance(b, dict):
        return [p for k in sorted(set(a)|set(b))
                for p in ([prefix+k] if k not in a or k not in b else differing(a[k], b[k], prefix+k+"."))]
    if isinstance(a,list) and isinstance(b,list) and len(a)==len(b):
        return [p for i,(l,r) in enumerate(zip(a,b)) for p in differing(l,r,prefix+str(i)+".")]
    return [] if a == b else [prefix.rstrip(".")]


def replay_interval(prior, actual):
    """Check only the observed durable endpoints of a no-input economic interval."""

    expected = copy.deepcopy(prior)
    ledger, raw = expected["ChapterThree"], actual["ChapterThree"]
    start, end = ledger["EconomyUtcTicks"], raw["EconomyUtcTicks"]
    commits = actual["Revision"] - prior["Revision"]
    elapsed_ticks = end - start
    require(1 <= commits <= elapsed_ticks//10_000_000, "Revision delta inconsistent with production ticks")
    # A single offline Advance has one 48h cap. Across hidden commits the cap
    # could have restarted; do not manufacture a settlement schedule.
    require(commits == 1 or elapsed_ticks <= 48*3600*10_000_000,
            "Coalesced interval crosses the offline production limit")
    require(ledger["EconomyVersion"] == 2 and start > 0 and end-start >= 10_000_000 and
            (prior["SawmillLevel"],ledger["StoneworksLevel"],ledger["GranaryLevel"]) in ((3,0,3),(5,4,5)),
            "Unsupported or missing economic commit")
    require(not any(prior[k] for k in ("BuildingCompletesUtcTicks","BastionUpgradeCompletesUtcTicks",
                                       "RecruitmentCompletesUtcTicks")) and
            ledger["InvestigationEndsUtcTicks"] == 0 and prior["March"]["Phase"] == "idle",
            "Pending interactive task at the measured checkpoint")
    elapsed = min(end-start,48*3600*10_000_000)
    # Integrate in fixed-point microunits, with the same two integer divisions as C#.
    rates=((750000,380000,640000) if (prior["SawmillLevel"],ledger["StoneworksLevel"],ledger["GranaryLevel"])==(5,4,5) else (360000,0,310000))
    for resource, rate in zip(("Wood","Stone","Food"),rates):
        key = resource+"ProductionMicro"
        whole, remainder = divmod(elapsed,10_000_000)
        units, ledger[key] = divmod(ledger[key]+whole*rate+remainder*rate//10_000_000,1_000_000)
        expected["Resources"][resource] += units
    ledger["EconomyUtcTicks"] = end
    for name in ("Meat","Wolf","Boar","AshStalker"):
        timer = name+"RespawnUtcTicks"
        if 0 < ledger[timer] <= end:
            ledger[timer] = 0
            ledger[name+"Generation"] += 1
            if name == "Meat":
                ledger["MeatRemaining"] = 1100
    # SystemClock is the WebGL UTC wall clock. For merged puts the linear
    # integral is an upper bound even if an intermediate integer division lost
    # precision. Equality is jointly feasible: n-1 one-second integrations
    # have no fraction loss for any resource, leaving one final integration.
    # This is an endpoint proof, not an assertion about the real hidden ticks.
    # Require exact wallet AND remainder equality for every resource.
    # The revision delta is observed; individual omitted states are not inferred.
    expected["Revision"] = actual["Revision"]
    differences = differing(expected, actual)
    require(not differences, "Unexplained saved fields at native revision "+str(actual["Revision"])+": "+
            ", ".join(differences[:15]))
    return dict(fromRevision=prior["Revision"],revision=actual["Revision"],coalesced=(commits>1),
                revisionDelta=commits,fromUtcTicks=start,throughUtcTicks=end,elapsedTicks=end-start,
                observedTicksOnMillisecondGrid=(start%10000==0 and end%10000==0),
                saveSha256=fingerprint(actual), resources=actual["Resources"])


def verify_elapsed(out, private, page, frame, save, proof):
    from time import monotonic

    local = read((private/"closed-save-proof.json").read_bytes())
    closed = local["public"]
    require(closed == read((out/"closed-save-evidence.json").read_bytes()) and
            all(closed[k] == v for k,v in BASE.items()) and fingerprint(local["save"]) == closed["saveSha256"],
            "Wrong measured PlayerPrefs preimage")
    observed = {k:frame[k] for k in proof["lastObserved"]}
    late=proof.get("previousRun")==RUN_FINAL
    stable = set(observed) - ({"wood","revision","stone","selected"} if late else {"wood","revision"})
    if late:require(not frame["selected"],"Unexpected selection at V reopening")
    require(all(observed[k] == proof["lastObserved"][k] for k in stable) and
            (frame["wood"],frame["revision"],frame["stone"]) ==
            (save["Resources"]["Wood"],save["Revision"],save["Resources"]["Stone"]),
            "Reopened HUD differs from unchanged checkpoint fields")
    start = local["save"]
    require(save["Revision"] >= start["Revision"], "Reopened revision predates closed profile")
    by_revision = {start["Revision"]:start}
    hashes = {}
    deadline = monotonic() + 20
    seen_samples = set()
    last_put_revision = start["Revision"]
    try:
        while True:
            capture = page.evaluate("() => window.__eldoriaClosedSaveProbe(false)")
            require(not capture["errors"] and capture["inputs"]["game"] == 0,
                    "Native persistence observer failed or game input preceded the checkpoint")
            for sample in capture["samples"]:
                if sample["index"] in seen_samples:
                    continue
                seen_samples.add(sample["index"])
                if (sample["db"],sample["key"]) != (closed["db"],closed["path"]):
                    continue
                raw = base64.b64decode(sample["body"],validate=True)
                state = pref_value(raw)
                rev = state["Revision"]
                if start["Revision"] <= rev <= save["Revision"]:
                    require(rev >= last_put_revision, "Durable PlayerPrefs revision reversed before input")
                    last_put_revision = rev
                    require(rev not in by_revision or by_revision[rev]==state, "Different native saves at the same revision")
                    by_revision[rev] = state
                    hashes[rev] = sha(raw)
            if save["Revision"] in hashes or monotonic() >= deadline:
                break
            page.wait_for_timeout(100)
    finally:
        page.evaluate("() => { window.__eldoriaClosedSaveProbe(true); }")
    available = sorted(by_revision)
    final = save["Revision"]
    require(final in hashes or (final == start["Revision"] and closed["playerPrefsSha256"]),
            "The frozen input-free frame has no matching durable PlayerPrefs revision; observed="+str(available))
    transitions = [replay_interval(by_revision[lo],by_revision[hi]) for lo,hi in zip(available,available[1:])]
    delta = differing(by_revision[available[-1]], save)
    require(not delta, "Telemetry snapshot differs from durable native save at "+", ".join(delta[:15]))
    require(utc_ticks(frame["utc"]) >= save["ChapterThree"]["EconomyUtcTicks"],
            "Economic settlement after frozen gameplay observation")
    return dict(observed=observed, closedSha256=closed["saveSha256"], revisionChain=available,
                nativePlayerPrefsSha256ByRevision=hashes, transitions=transitions,
                observedTrustedInputCounts=capture["inputs"],
                sourceFiles=[SOURCE_DIR+"Application/LocalGateway.cs", SOURCE_DIR+"Domain/EconomyProductionV2.cs"],
                sourceRevision=SOURCE)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    for key in ("state","output","evidence"):
        parser.add_argument("--"+key,type=Path,required=True)
    args = parser.parse_args()
    capture_closed(args.state,args.output,args.evidence)
