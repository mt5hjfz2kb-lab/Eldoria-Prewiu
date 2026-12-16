"""Prepare a private, pinned RenderDoc toolset; do not install or alter the runner globally."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import urllib.request

VERSION = "1.47"
URL = "https://renderdoc.org/stable/1.47/RenderDoc_1.47_64.msi"
SHA256 = "240e12535dd52c44e05bc134526bbb7e06390ae8e1fba8104e881c9998397725"
MAX_BYTES = 200 * 1024 * 1024

def digest(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f,"sha256").hexdigest()

def prepare(folder):
    """Extract only the hash-pinned official MSI into the existing private QA workspace."""
    if os.name != "nt":
        raise RuntimeError("RenderDoc D3D11 capture needs the Windows native runner")
    folder = folder.resolve()
    folder.mkdir(parents=True, exist_ok=False)
    package = folder / "RenderDoc.msi"
    h = hashlib.sha256()
    count = 0
    with urllib.request.urlopen(URL, timeout=60) as src, package.open("xb") as dst:
        while chunk := src.read(1024*1024):
            count += len(chunk)
            if count > MAX_BYTES:
                raise ValueError("Unexpected RenderDoc package size")
            h.update(chunk)
            dst.write(chunk)
    if h.hexdigest() != SHA256:
        raise ValueError("Official RenderDoc package hash mismatch; refusing extraction")
    image = folder / "image"
    msiexec = Path(os.environ["SystemRoot"]) / "System32" / "msiexec.exe"
    # /a creates an administrative source image, not a machine installation (/i).
    subprocess.run([str(msiexec), "/a", str(package), "/qn", "/norestart",
                    "TARGETDIR="+str(image), "/L*v", str(folder/"extract.log")],
                   check=True, timeout=240)
    homes = [p.parent for p in image.rglob("renderdoccmd.exe")
             if (p.parent/"qrenderdoc.exe").is_file() and (p.parent/"renderdoc.dll").is_file()]
    if len(homes) != 1:
        raise ValueError("Unambiguous extracted RenderDoc x64 toolset not found")
    return homes[0]

def launch_args(home, unity_args, root, capture_prefix):
    # Launch only the new QA Unity process, never attach to an unrelated process.
    return [str(home/"renderdoccmd.exe"),"capture","--wait-for-exit",
            "--working-dir",str(root),"--capture-file",str(capture_prefix),
            *map(str,unity_args)]
