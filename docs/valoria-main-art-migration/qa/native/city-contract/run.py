"""Install editor-only observers into an isolated checkout and use the production fixture's PNG writer."""
import contextlib
import hashlib
import importlib.util
import json
from pathlib import Path
import shutil
import sys

HERE = Path(__file__).resolve().parent
def module(name,path):
    spec=importlib.util.spec_from_file_location(name,path)
    result=importlib.util.module_from_spec(spec);spec.loader.exec_module(result)
    return result

native=module("city_base_native",HERE.parent/"run.py")
advanced=HERE.parent/"advanced"/"AdvancedFrames.cs.inc"
suite="city-contract"
sizes=("390x844","844x390")
buildings=("overview","bastion","sawmill","barracks","granary","stoneworks")
expected={f"real-unity-contract-{level}-{id_}-{size}":(level,id_,size)
          for level in range(1,6) for id_ in buildings for size in sizes}
fixture=dict(native.SUITES["destinations"], expected=sorted(expected))
native.SUITES={suite:fixture}
native.CITY_STATES={suite:{k:v[0] for k,v in expected.items()}}

def once(data,old,new):
    if data.count(old)!=1:raise ValueError("Source fixture differs: "+repr(old[:90]))
    return data.replace(old,new)

def instrument(data,suite_config):
    if suite_config is not fixture:raise ValueError("Unexpected city suite")
    nl=b"\r\n" if b"\r\n" in data else b"\n"
    guard=advanced.read_text().split("        static System.Collections.IEnumerator AdvancedFrames()",1)[0].replace("var sequence = AdvancedFrames();","var sequence = CityContractFrames();")
    extra=(guard+(HERE/"CityFrames.cs.inc").read_text()).replace("\n",nl.decode()).encode()
    insert=b"        static void CaptureRealDestinations()"
    data=once(data,insert,extra+nl+insert)
    marker=b"                    CaptureRealDestinations();"
    start=data.index(marker)
    end=data.index(b"EditorApplication.Exit(0);",start)+len(b"EditorApplication.Exit(0);")
    data=once(data,data[start:end],b"                    host.StartCoroutine(AdvancedGuard());")
    writer=b"File.WriteAllBytes(full,texture.EncodeToPNG());"
    after=b"""
                global::Eldoria.MigrationQA.ValoriaMigrationCapture.Record(full,camera,width,height);
                var evidence=Path.Combine(Environment.GetEnvironmentVariable("VALORIA_MIGRATION_OUTPUT"),"city-contract");
                var sample=Path.GetFileNameWithoutExtension(full);
                global::EldoriaCityBaselineSnapshot.Capture(evidence,sample);
                global::CityPortraitEvidence.CaptureFrame(host,evidence,sample);
"""
    return once(data,writer,writer+after.replace(b"\n",nl))

stage=native.stage
@contextlib.contextmanager
def staged(project,probe,hashes):
    with stage(project,probe,hashes):
        target=project/"Assets/Editor/ValoriaMigrationCaptureQA/CityPortraitEvidence.cs"
        if target.exists():raise ValueError("Observer already present")
        shutil.copyfile(HERE/target.name,target)
        yield

validate_frames=native.validate
def validate(folder,name,sha,version):
    result=validate_frames(folder,name,sha,version)
    if result["missingExpected"] or {r["state"] for r in result["samples"]}!=set(expected):
        raise ValueError("Incomplete, duplicated or unexpected city matrix")
    for entry in result["samples"]:
        path=folder/(entry["state"]+".picks.json")
        hits=json.loads(path.read_text(encoding="utf-8-sig"))
        names=[r["source"] for r in hits["rays"]]
        grids={f"grid-{x}-{y}" for y in range(17) for x in range(13)}
        if not grids<=set(names) or len(names)!=len(set(names)):raise ValueError("Incomplete selection aperture")
        frame=json.loads((folder/(entry["state"]+".sample.json")).read_text(encoding="utf-8-sig"))
        if (hits["sourceCommit"],hits["frame"],hits["width"],hits["height"],hits["camera"])!=(sha,frame["frame"],frame["width"],frame["height"],frame["camera"]):raise ValueError("Pick sample camera or frame differs")
        entry["pickSha256"]=native.sha256(path.read_bytes())
    result["portraits"]={}
    for f in sorted((folder/"portraits").glob("*.json")):
        r=json.loads(f.read_text(encoding="utf-8-sig"))
        state=r["sample"];kind=r["kind"];key=state+"/"+kind
        if state not in expected or kind not in ("vigilia","royal") or r["sha"]!=sha or key in result["portraits"]:
            raise ValueError("Unexpected portrait metadata "+f.name)
        frame=json.loads((folder/(state+".sample.json")).read_text(encoding="utf-8-sig"))
        focus=json.loads((folder/(state+".city-focus.json")).read_text(encoding="utf-8-sig"))
        if (r["frame"],r["scene"],r["bastion"],r["selection"])!=(frame["frame"],frame["scene"],expected[state][0],focus["selected"] or ""):raise ValueError("Unmatched screenshot, focus and portrait "+key)
        record={"json":f.name,"sha256":native.sha256(f.read_bytes())}
        if r["visible"]:
            filename=r["framePng"]
            if not filename or Path(filename).name!=filename:raise ValueError("Unexpected portrait filename")
            raw=(f.parent/filename).read_bytes()
            if native.png_size(raw)!=(r["width"],r["height"]):raise ValueError("Portrait size mismatch")
            record.update(png=filename,pngSha256=native.sha256(raw))
        result["portraits"][key]=record
    if len(result["portraits"])!=2*len(expected):raise ValueError("Both portrait presenter observations required for every frame")
    if not any("pngSha256" in row for row in result["portraits"].values()):raise ValueError("No real visible portrait captured")
    result["measurementInputs"]={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in (HERE/"run.py",HERE/"CityFrames.cs.inc",HERE/"CityPortraitEvidence.cs",advanced)}
    return result
native.stage=staged
native.patched=instrument
native.validate=validate
if __name__=="__main__":sys.exit(native.main())
