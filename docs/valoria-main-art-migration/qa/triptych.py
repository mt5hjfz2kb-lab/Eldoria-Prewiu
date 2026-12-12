"""Assemble three actual captures only when the supplied manifest hashes match."""
import argparse
import hashlib
import io
import json
import zipfile
from pathlib import Path, PurePosixPath

from PIL import Image, ImageDraw, ImageFont

def read_frame(package, name, expected):
    key=PurePosixPath(name)
    if key.is_absolute() or '..' in key.parts:
        raise ValueError(f"Invalid archive entry {name}")
    with zipfile.ZipFile(package) as z:
        data=z.read(name)
    if hashlib.sha256(data).hexdigest()!=expected:
        raise ValueError(f"Frame differs from recorded SHA256 {name}")
    image=Image.open(io.BytesIO(data))
    if image.format!='PNG':
        raise ValueError(f"Expected an original PNG capture: {name}")
    image.load()
    return image.convert("RGB")

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest",type=Path)
    parser.add_argument("output",type=Path)
    args=parser.parse_args()
    manifest=json.loads(args.manifest.read_text())
    labels=("Main","Experimental","Integración")
    roles=("main","donor","integration")
    if not manifest["state"] or not manifest["matchNotes"]:
        raise ValueError("Declare the sampled state and camera/progression correspondence")
    sources=[manifest[k] for k in roles]
    for src in sources:
        if len(src["source"])!=40 or not src.get("run"):
            raise ValueError("Missing source commit or run")
    frames=[read_frame(args.manifest.parent/src["zip"],src["frame"],src["sha256"]) for src in sources]
    if frames[0].size!=frames[2].size:
        raise ValueError("Mismatched original and integration capture target")
    views=[]
    for frame in frames:
        frame.thumbnail((740,940),Image.Resampling.LANCZOS)
        views.append(frame)
    width=max(f.width for f in views)
    height=max(f.height for f in views)
    pad=16; top=46
    canvas=Image.new("RGB",(3*width+4*pad,top+height+pad),(24,26,30))
    draw=ImageDraw.Draw(canvas)
    font=ImageFont.load_default(size=16)
    for i,(label,view,source) in enumerate(zip(labels,views,sources)):
        left=pad+(width+pad)*i
        draw.text((left,12),f"{label}   {source['source'][:10]}",font=font,fill="white")
        canvas.paste(view,(left+(width-view.width)//2,top))
    args.output.parent.mkdir(exist_ok=True,parents=True)
    canvas.save(args.output)

if __name__=="__main__":
    main()
