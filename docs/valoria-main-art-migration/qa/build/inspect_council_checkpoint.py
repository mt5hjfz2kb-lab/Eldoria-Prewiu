"""Read-only diagnostics for the retained third-tier journey checkpoint on PR 201."""
import hashlib
import json
import os
import shutil
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import zipfile
from pathlib import Path

ARTIFACT = 15317023994
RUN = 46273369162
BYTES = 19316718
SHA = "2a9301c24eea8201e1c1f09021dc39c6ac09480a4d279379c0b8a3b445d628a4"
SOURCE = "fada4e9e673e0e01939a959e9ef1606a65af91ab"


def need(value, message):
    if not value:
        raise ValueError(message)


class StopRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def download(path):
    api = "https://api.github.com/repos/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/artifacts/" + str(ARTIFACT)
    headers = {"Authorization": "Bearer " + os.environ["READ_TOKEN"], "User-Agent": "Eldoria-checkpoint-inspector",
               "Accept": "application/vnd.github+json"}
    opener = urllib.request.build_opener(StopRedirect)
    def request(url):
        return opener.open(urllib.request.Request(url, headers=headers), timeout=45)
    with request(api) as response:
        meta = json.load(response)
    need((meta["id"], meta["workflow_run"]["id"], meta["workflow_run"]["head_sha"], meta["size_in_bytes"],
          meta["digest"], meta["expired"]) == (ARTIFACT, RUN, SOURCE, BYTES, "sha256:"+SHA, False), "Wrong source archive")
    try:
        response = request(api + "/zip?check=" + str(time.time_ns()))
    except urllib.error.HTTPError as error:
        need(error.code in (301, 302, 303, 307, 308), "Archive redirect unavailable")
        url = error.headers["Location"]
        error.close()
        parts = urllib.parse.urlsplit(url)
        need(parts.scheme == "https" and parts.hostname and not parts.username and not parts.password, "Invalid TLS target")
        response = urllib.request.urlopen(url, timeout=90)
    with response, path.open("xb") as stream:
        shutil.copyfileobj(response, stream)
    with path.open("rb") as stream:
        need(path.stat().st_size == BYTES and hashlib.file_digest(stream, "sha256").hexdigest() == SHA,
             "Archive differs from GitHub digest")


def emit(label, value):
    print(label + " " + json.dumps(value, ensure_ascii=True, separators=(",", ":")))


def inspect(path, scratch):
    with zipfile.ZipFile(path) as z:
        names = z.namelist()
        need(len(names) == len(set(names)) and z.testzip() is None, "Corrupt archive")
        members = {}
        for name in sorted(names):
            body = z.read(name)
            members[name] = [len(body), hashlib.sha256(body).hexdigest()]
        emit("COUNCIL_MEMBERS", members)
        events = [json.loads(line) for line in z.read("ordinary-journey/events.ndjson").decode().splitlines()]
        captures = {}
        for index, event in enumerate(events):
            if event["kind"] == "evidence":
                data = event["payload"]
                image = "ordinary-journey/" + data["image"]
                need(members[image][1] == data["sha256"], "Image hash mismatch")
                captures[data["label"]] = (index, image)
        emit("COUNCIL_MILESTONES", list(captures))
        emit("COUNCIL_PRIOR_RECEIPT", json.loads(z.read("ordinary-journey/receipt.json")))
        emit("COUNCIL_REOPEN", json.loads(z.read("ordinary-journey/observed-reopen.json")))
        start = captures["lyra-recruited"][0]
        tail = [e for e in events[start:] if e["kind"] in ("evidence", "click", "navigate", "dialogue")]
        emit("COUNCIL_LYRA_INPUT", tail[-35:])
        for label in ("lyra-recruitment-portrait", "lyra-recruited", "navigation-incomplete"):
            if label not in captures:
                continue
            image = scratch / (label + ".png")
            image.write_bytes(z.read(captures[label][1]))
            # Source frames stay in the original archive. Expose only game text and geometry.
            lines = subprocess.check_output(["tesseract", str(image), "stdout", "--psm", "11", "tsv"],
                                           stderr=subprocess.DEVNULL, text=True, timeout=35).splitlines()[1:]
            words = []
            for line in lines:
                col = line.split("\t", 11)
                if len(col) == 12 and col[0] == "5" and col[11].strip() and float(col[10]) >= 30:
                    words.append([*map(int,col[6:10]), col[11].strip()])
            emit("COUNCIL_FRAME_WORDS", [label, words])


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as temp:
        scratch = Path(temp)
        path = scratch / "previous.zip"
        try:
            download(path)
        except Exception as exc:
            raise SystemExit("Authenticated archive retrieval failed ("+type(exc).__name__+")") from None
        inspect(path, scratch)
