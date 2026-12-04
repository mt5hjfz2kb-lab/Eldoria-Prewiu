"""Import only the verified, already authored PR198 candidate art into its OWN draft.

No paid calls, new generation, network in this script, Unity or production publication.
The immutable source ZIP is verified before any write. Repeat verification is read-only.
"""
import argparse, hashlib, json, re, zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
SCOPE=ROOT/"Unity/Assets/Eldoria/LegacyProgression"
TARGET=SCOPE/"Resources/LegacyProgressionArt"
MANIFEST=SCOPE/"ArtCandidateManifest.json"
ARTIFACT=15281359314
RUN=46192529307
DIGEST="005001d1b638ee11018e0d03b947d1f8ee515dfb53eb1e8d4608504acaec02e1"
NAMES=("action_arcane.png army.png ashes.png ash-memorial.png bastion.png banner.png chronicle.png explorers.png fissure-memorial.png founder.png fountain.png fissure.png frontier.png gem.png guard.png hall.jpg hunt.png hunters.png hunting-monument.png icon_city.png icon_scroll.png icon_task.png identity_crest.png kingdom.png nav_medallion.png objective_rune.png panel_obsidian.png power.png prestige.png profile.png relic.jpg scout.png seal.png title.png trophy.png unknown.png vigilants.png world_rune.png").split()
def need(ok,message):
    if not ok:raise ValueError(message)
def sha(data):return hashlib.sha256(data).hexdigest()
def guid(rel):return sha(("eldoria-pr198-verified-art:"+rel).encode())[:32]
def meta(rel,kind):
    start="fileFormatVersion: 2\nguid: "+guid(rel)+"\n"
    if kind=="folder":return start+"folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n"
    if kind=="json":return start+"TextScriptImporter:\n  externalObjects: {}\n"
    return start+"""TextureImporter:
  serializedVersion: 12
  externalObjects: {}
  mipmaps:
    enableMipMap: 0
  sRGBTexture: 1
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  maxTextureSize: 1024
  alphaIsTransparency: 1
  alphaSource: 1
  textureType: 8
  spriteMode: 1
  spritePixelsToUnits: 100
  spriteAlignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
"""
def rel(p):return p.relative_to(SCOPE).as_posix()
def write_meta(p,kind):Path(str(p)+".meta").write_text(meta(rel(p),kind),encoding="utf-8")
def read_archive(archive):
    need(archive.stat().st_size<70*1024*1024 and sha(archive.read_bytes())==DIGEST,"Wrong immutable artifact")
    with zipfile.ZipFile(archive) as z:
        proof=json.loads(z.read("summary.json"))
        need(proof["flows"]==18 and len(proof["focus_checks"])==18 and proof["native"] is False and proof["production"] is False,"Wrong QA source")
        found={n.removeprefix("focus/assets/") for n in z.namelist() if n.startswith("focus/assets/")}
        need(found==set(NAMES),"Art inventory changed")
        data={}
        for n in NAMES:
            i=z.getinfo("focus/assets/"+n)
            need(i.file_size<1024*1024 and not i.is_dir(),"Invalid image size")
            b=z.read(i)
            need(b.startswith(b"\x89PNG\r\n\x1a\n") if n.endswith(".png") else b.startswith(b"\xff\xd8\xff"),"Invalid image signature")
            data[n]=b
        return data
def verify():
    doc=json.loads(MANIFEST.read_text())
    need(doc["archive_sha256"]==DIGEST and doc["source_artifact"]==ARTIFACT and doc["native_approved"] is False,"Manifest identity")
    need(set(doc["files"])==set(NAMES),"Missing/extra manifest assets")
    need({p.name for p in TARGET.iterdir() if p.is_file()}==set(NAMES+[n+".meta" for n in NAMES]),"Unexpected art files")
    for n in NAMES:
        p=TARGET/n; b=p.read_bytes()
        need(doc["files"][n]=={"sha256":sha(b),"bytes":len(b),"guid":guid(rel(p))},"Asset hash mismatch "+n)
        need(Path(str(p)+".meta").read_text()==meta(rel(p),"sprite"),"Import metadata mismatch "+n)
    for p,k in [(TARGET.parent,"folder"),(TARGET,"folder"),(MANIFEST,"json")]:
        need(Path(str(p)+".meta").read_text()==meta(rel(p),k),"Metadata mismatch "+str(p))
    print("PR198_ART_SOURCE_PASS",len(NAMES),"exact authored files; no native approval")
def import_art(archive):
    data=read_archive(archive)
    if TARGET.exists() or MANIFEST.exists():
        verify()
        for n,b in data.items():need((TARGET/n).read_bytes()==b,"Existing candidate differs from source")
        return
    need(not TARGET.parent.exists() and not Path(str(TARGET.parent)+".meta").exists(),"Refuse to overwrite other Resources")
    TARGET.mkdir(parents=True)
    write_meta(TARGET.parent,"folder");write_meta(TARGET,"folder")
    files={}
    for n,b in data.items():
        p=TARGET/n;p.write_bytes(b);write_meta(p,"sprite")
        files[n]={"sha256":sha(b),"bytes":len(b),"guid":guid(rel(p))}
    doc={"source_run":RUN,"source_artifact":ARTIFACT,"archive_sha256":DIGEST,"native_approved":False,"art_approved":False,"source_note":"Exact selected hosted prototype artwork; existing generated and reused source lineage in studio run. Do not promote before native A/B and rights checks.","files":files}
    MANIFEST.write_text(json.dumps(doc,indent=2,sort_keys=True)+"\n");write_meta(MANIFEST,"json")
    verify()
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("--archive",type=Path);p.add_argument("--verify",action="store_true");a=p.parse_args()
    need(bool(a.archive)!=a.verify,"Choose one operation")
    verify() if a.verify else import_art(a.archive)
