"""Run official embedded RenderDoc replay with a private Qt application profile.

The v1.47 UI asks about analytics BEFORE running --python on first start.
Avoid touching the operator's regular qrenderdoc configuration.
"""
import ctypes
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess


def roaming_appdata():
    buf = ctypes.create_unicode_buffer(32768)
    # CSIDL_APPDATA: actual current user's roaming known folder, not a
    # guessed APPDATA override. Qt AppDataLocation uses this on Windows.
    result = ctypes.windll.shell32.SHGetFolderPathW(None, 0x001A, None, 0, buf)
    if result != 0 or not buf.value:
        raise OSError("Unable to resolve private Qt profile parent")
    return Path(buf.value)


def prepare_private_replay(home, location, output):
    if os.name != "nt":
        raise RuntimeError("D3D11 replay requires Windows")
    run = os.environ["GITHUB_RUN_ID"]
    attempt = os.environ["GITHUB_RUN_ATTEMPT"]
    if not re.fullmatch(r"[0-9]+", run) or not re.fullmatch(r"[0-9]+", attempt):
        raise ValueError("Invalid run identity")
    name = "valoria-pr201-replay-" + run + "-" + attempt
    original = home / "qrenderdoc.exe"
    private = home / (name + ".exe")
    if private.exists():
        raise FileExistsError(private)
    shutil.copyfile(original, private)
    if hashlib.sha256(original.read_bytes()).digest() != hashlib.sha256(private.read_bytes()).digest():
        raise ValueError("Private executable differs from official tool")
    # RenderDoc v1.47 obtains UI.config through Qt AppDataLocation.
    # Qt uses the executable basename by default. Fresh unique directory
    # avoids modifying any normal RenderDoc profile or another attempt.
    profile = roaming_appdata() / name
    profile.mkdir(exist_ok=False)
    config = profile / "UI.config"
    with config.open("x", encoding="utf-8") as f:
        json.dump({"rdocConfigData": 1, "Analytics_TotalOptOut": True,
                   "CheckUpdate_AllowChecks": False}, f)
    marker = output / "replay-preflight.json"
    script = location / "replay-preflight.py"
    script.write_text(
        "import os, json, renderdoc\n"
        "with open(os.environ['VALORIA_REPLAY_PREFLIGHT'], 'x', encoding='utf-8') as f:\n"
        "    json.dump({'status':'EMBEDDED_PYTHON_STARTED','version':renderdoc.GetVersionString()},f)\n"
        "raise SystemExit()\n", encoding="utf-8")
    env = dict(os.environ, VALORIA_REPLAY_PREFLIGHT=str(marker))
    with (output / "replay-preflight.log").open("xb") as log:
        subprocess.run([str(private), "--python", str(script)], cwd=str(home),
                       env=env, stdout=log, stderr=subprocess.STDOUT,
                       timeout=90, check=True)
    observed = json.loads(marker.read_text(encoding="utf-8"))
    saved = json.loads(config.read_text(encoding="utf-8-sig"))
    if observed["status"] != "EMBEDDED_PYTHON_STARTED" or observed["version"] != "1.47":
        raise ValueError("Unexpected embedded replay engine")
    # QRenderDoc saves the loaded configuration when exiting. Require proof
    # that it actually loaded our private profile (rather than a different one).
    if saved.get("Analytics_TotalOptOut") is not True or len(saved) <= 3:
        raise ValueError("Private Qt profile was not observed on exit")
    return private


def replay_one(executable, script, receipt, raw, result):
    env = dict(os.environ, VALORIA_GPU_STANDALONE="0", VALORIA_GPU_RESULT=str(result),
               VALORIA_GPU_RECEIPT=str(receipt), VALORIA_GPU_CAPTURE=str(raw))
    log = result.with_suffix(".log")
    with log.open("xb") as stream:
        subprocess.run([str(executable), "--python", str(script)], cwd=str(executable.parent),
                       env=env, stdout=stream, stderr=subprocess.STDOUT, timeout=600, check=True)
