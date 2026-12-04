"""Run a bounded, private, same-origin upgrade test with the already-built WebGL player."""
import argparse
from historical_archive import validate
import json
import os
from pathlib import Path
import re
import signal
import subprocess
import sys
import tempfile


REPOSITORY = "mt5hjfz2kb-lab/Eldoria-Prewiu"
ARTIFACT = 14041881312
RUN = 43428539668
ZIP_BYTES = 480127184
ZIP_SHA = "6cd0be1f1894ac470302e84dd131b89f07360f399bb3ee078c669e3249c2957f"


def retrieve(destination):
    endpoint = f"repos/{REPOSITORY}/actions/artifacts/{ARTIFACT}"
    metadata = json.loads(subprocess.check_output(["gh", "api", endpoint], timeout=45))
    if (metadata["id"], metadata["workflow_run"]["id"], metadata["size_in_bytes"]) != (ARTIFACT, RUN, ZIP_BYTES):
        raise ValueError("Unexpected GitHub historical artifact")
    with destination.open("xb") as output:
        subprocess.run(["gh", "api", endpoint + "/zip"], stdout=output, check=True, timeout=300)


def execute(args):
    if not re.fullmatch(r"[0-9a-f]{40}", args.source) or not re.fullmatch(r"[0-9a-f]{64}", args.manifest):
        raise ValueError("Exact candidate source and pinned manifest digest required")
    if args.out.exists():
        raise FileExistsError(args.out)
    with tempfile.TemporaryDirectory(prefix="eldoria-cert-") as temp:
        work = Path(temp)
        archive = args.archive
        if archive is None and not args.prior_package:
            archive = work / "original.zip"
            retrieve(archive)
        if archive:
            validate(archive)
        env = dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work))
        cmd = [sys.executable, str(Path(__file__).with_name("upgrade_save.py")),
               *(["--prior-package", str(args.prior_package)] if args.prior_package else ["--archive", str(archive)]), "--package", str(args.package), "--source", args.source,
               "--manifest", args.manifest, "--out", str(args.out)]
        proc = subprocess.Popen(cmd, env=env, start_new_session=os.name != "nt")
        try:
            status = proc.wait(timeout=1200)
        except (subprocess.TimeoutExpired, KeyboardInterrupt):
            if os.name == "nt":
                subprocess.run(["taskkill", "/PID", str(proc.pid), "/T", "/F"], timeout=30, check=False)
            else:
                os.killpg(proc.pid, signal.SIGKILL)
            proc.wait(timeout=30)
            raise
        if status:
            raise RuntimeError(f"Upgrade probe exited with {status}")
        report = json.loads((args.out / "observation.json").read_text())
        if report["status"] != "EXISTING_SAVE_UPGRADE_PASSED" or report["targetSource"] != args.source:
            raise ValueError("Final cross-build receipt missing")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", type=Path, required=True)
    parser.add_argument("--source", required=True)
    parser.add_argument("--manifest", required=True)
    parser.add_argument("--out", type=Path, required=True)
    historical = parser.add_mutually_exclusive_group()
    historical.add_argument("--prior-package", type=Path, help="Pinned earlier PR201 delivery verified by its complete file manifest")
    historical.add_argument("--archive", type=Path, help="Optional previously downloaded authenticated ZIP or exact extracted members")
    execute(parser.parse_args())
