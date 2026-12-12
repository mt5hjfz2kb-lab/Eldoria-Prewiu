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

# Exact, fail-closed insertion into a disposable source copy. Both pinned Main
# and integration have the same focus dispatch; production source is restored.
FOCUS_PATH = "Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaIntegratedWorld.cs"
FOCUS_ANCHORS = [["observedFocusStage=FocusStage(id);StartCoroutine(FocusAfterLayout(id,version));","observedFocusStage=FocusStage(id);TraceCityFocus(\"enqueue\",id,version);StartCoroutine(FocusAfterLayout(id,version));"],["IEnumerator FocusAfterLayout(string id,int version){yield return null;if(version!=focusRequest||id!=Selected)yield break;Canvas.ForceUpdateCanvases();var target=FindTarget(id==\"march-main\"?\"barracks\":id);if(target)Focus(target.gameObject);}","IEnumerator FocusAfterLayout(string id,int version){yield return null;TraceCityFocus(\"resume\",id,version);if(version!=focusRequest||id!=Selected){TraceCityFocus(\"cancel\",id,version);yield break;}Canvas.ForceUpdateCanvases();var target=FindTarget(id==\"march-main\"?\"barracks\":id);if(target){TraceCityFocus(\"before-focus\",id,version);Focus(target.gameObject);TraceCityFocus(\"after-focus\",id,version);}else TraceCityFocus(\"missing-target\",id,version);}"],["public void Focus(GameObject target){","// Diagnostic-only: inserted by disposable city-contract launcher; never shipped.\n   int qaFocusEnqueuedVersion=-1,qaFocusCompletedVersion=-1;\n   void TraceCityFocus(string phase,string id,int version){\n    if(phase==\"enqueue\")qaFocusEnqueuedVersion=version;\n    if(phase==\"after-focus\")qaFocusCompletedVersion=version;\n    if(id!=\"bastion\"||!Ready||InWorld||city.Gateway.Snapshot().BastionLevel!=4)return;\n    var c=PlayerCamera;\n    if(!c||UnityEngine.Screen.width!=844||UnityEngine.Screen.height!=390)return;\n    Debug.Log(\"VALORIA_CITY_FOCUS_TRACE phase=\"+phase+\" frame=\"+Time.frameCount+\n      \" t=\"+Time.realtimeSinceStartup.ToString(\"F6\",System.Globalization.CultureInfo.InvariantCulture)+\n      \" version=\"+version+\" current=\"+focusRequest+\" selected=\"+Selected+\" stage=\"+observedFocusStage+\n      \" pose=\"+c.transform.position.ToString(\"F6\")+\" zoom=\"+c.orthographicSize.ToString(\"F6\",System.Globalization.CultureInfo.InvariantCulture));\n   }\n   public void Focus(GameObject target){"]]

def patch_focus_trace(original):
    nl = b"\r\n" if b"\r\n" in original else b"\n"
    changed = original
    for old, new in FOCUS_ANCHORS:
        changed = once(changed, old.encode().replace(b"\n",nl), new.encode().replace(b"\n",nl))
    return changed

def instrument(data,suite_config):
    if suite_config is not fixture:raise ValueError("Unexpected city suite")
    nl=b"\r\n" if b"\r\n" in data else b"\n"
    guard=advanced.read_text().split("        static System.Collections.IEnumerator AdvancedFrames()",1)[0].replace("var sequence = AdvancedFrames();","var sequence = CityContractFrames();")
    extra=(guard+(HERE/"CityFrames.cs.inc").read_text()).replace("\n",nl.decode()).encode()
    insert=b"        static void CaptureRealDestinations()"
    data=once(data,insert,extra+nl+insert)
    enter=b"EditorApplication.EnterPlaymode();"
    data=once(data,enter,b"OpenCityGameView();"+nl+b"            "+enter)
    marker=b"                    CaptureRealDestinations();"
    start=data.index(marker)
    end=data.index(b"EditorApplication.Exit(0);",start)+len(b"EditorApplication.Exit(0);")
    data=once(data,data[start:end],b"                    host.StartCoroutine(AdvancedGuard());")
    # Only the city-contract disposable copy uses actual Game-view dimensions.
    # The existing screenshot helper must not alter the natural camera or reflow
    # the HUD to a second artificial viewport. Keep its temporary same-size RT.
    capture=b"        static Screen Capture(BreachWatchHud ui,"
    start=data.index(capture)
    prefix,tail=data[:start],data[start:]
    tail=once(tail,b"camera.aspect=width/(float)height;",
        b'Need(UnityEngine.Screen.width==width && UnityEngine.Screen.height==height,"Capture requested a different live viewport");')
    tail=once(tail,b"ui.Reflow(width,height);",b"// Layout already follows the actual Game view.")
    tail=once(tail,b"camera.targetTexture=lastRt;camera.aspect=lastAspect;",b"camera.targetTexture=lastRt;")
    data=prefix+tail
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
        path=project/FOCUS_PATH
        original=path.read_bytes()
        changed=patch_focus_trace(original)
        hashes["focus-trace"]={"sourceSha256":native.sha256(original),"instrumentedSha256":native.sha256(changed)}
        path.write_bytes(changed)
        try:
            yield
        finally:
            if path.read_bytes()!=changed:
                raise RuntimeError("Unexpected concurrent source change during disposable focus trace")
            path.write_bytes(original)

def native_viewports(raw):
    rows = []
    for line in raw.decode("utf-8", errors="replace").splitlines():
        if not line.startswith("VALORIA_CITY_NATIVE_VIEW "):
            continue
        row = dict(token.split("=", 1) for token in line.split()[1:])
        if (any(row[key] != row["requested"] for key in ("selected", "screen", "display", "camera"))
                or int(row["stable"]) < 3 or int(row["attempts"]) < int(row["stable"])):
            raise ValueError("City display and production camera disagree: " + line)
        rows.append(row)
    if [row["requested"] for row in rows] != list(sizes) * 3:
        raise ValueError("Missing or repeated native city backbuffer measurements")
    return rows

def entry_proofs(raw):
    # The second pair of returns is the Bastion II fixture. Require the
    # actual down/up selection receipt immediately after each of those returns.
    entry=b"VALORIA_CITY_ENTRY_OK viewport="
    touch=b"VALORIA_BARRACKS_DIRECT_TOUCH_OK viewport="
    events=[]
    for line in raw.splitlines():
        for prefix in (entry,touch):
            if line.startswith(prefix):
                events.append((prefix,line[len(prefix):].split(b" ",1)[0].decode("ascii")))
    expected=[(entry,size) for size in sizes]
    for size in sizes:
        expected.extend([(entry,size),(touch,size)])
    if events!=expected:
        raise ValueError("Incomplete or reordered city return and direct touch evidence: "+str(events))
    return [size for kind,size in events if kind==entry]

def transition_trace(raw):
    """Require the real selected rotation and every closure/reload to be observed."""
    import math
    entries={}
    for line in raw.decode("utf-8",errors="replace").splitlines():
        if not line.startswith("VALORIA_CITY_TRANSITION "):continue
        row=dict(x.split("=",1) for x in line.split()[1:])
        if set(row)!={"phase","width","level","frame","selected","version","enqueued","completed","x","y","z","zoom","aspect","screenWidth","screenHeight"}:
            raise ValueError("Malformed city transition")
        for field in ("width","level","frame","version","enqueued","completed","screenWidth","screenHeight"):row[field]=int(row[field])
        for field in ("x","y","z","zoom","aspect"):
            row[field]=float(row[field])
            if not math.isfinite(row[field]):raise ValueError("Nonfinite camera transition")
        key=(row["width"],row["level"],row["phase"])
        if key in entries:raise ValueError("Duplicate city transition "+str(key))
        entries[key]=row
    phases=("before-close","closed-before-reload","after-reload","reload-settled")
    rotation=("before-resize","resize-observed","rotation-settled")
    expected={(w,0,p) for w in (390,844) for p in rotation}
    expected|={(w,l,p) for w in (390,844) for l in range(1,6) for p in phases}
    if set(entries)!=expected:raise ValueError("Missing or unexpected city transitions "+str(set(entries)^expected))
    order=[]
    for w in (390,844):
        for p in rotation:order.append(entries[(w,0,p)])
        if w==844 and any(entries[(w,0,p)]["selected"]!="stoneworks" for p in rotation):
            raise ValueError("Selected Bastion V stoneworks rotation not exercised")
        for l in range(1,6):
            for p in phases:
                row=entries[(w,l,p)];order.append(row)
                if p!="before-close" and row["selected"]!="":raise ValueError("Old selection leaked into progression fixture")
    if any(a["frame"]>b["frame"] for a,b in zip(order,order[1:])):
        raise ValueError("City transitions out of order")
    for row in order:
        height={390:844,844:390}[row["width"]]
        if row["phase"]!="before-resize" and (row["screenWidth"],row["screenHeight"])!=(row["width"],height):
            raise ValueError("Synthetic/mismatched Game-view dimensions in city transition")
        if row["width"]==844 and row["phase"]=="before-resize" and (row["screenWidth"],row["screenHeight"])!=(390,844):
            raise ValueError("Landscape rotation did not begin at actual portrait size")
        if row["phase"] in ("rotation-settled","closed-before-reload","reload-settled"):
            if row["version"]==row["enqueued"] and row["completed"]!=row["version"]:
                raise ValueError("Pending focus in settled transition")
    return order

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
        required=tuple(map(int,expected[entry["state"]][2].split("x")))
        if (entry["width"],entry["height"])!=required or (frame["width"],frame["height"])!=required or (frame["editorWidth"],frame["editorHeight"])!=required:
            raise ValueError("City frame does not use the contracted live viewport: "+entry["state"])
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
    log=folder.parent/"city-contract.log"
    raw=log.read_bytes()
    trace=[line for line in raw.decode("utf-8",errors="replace").splitlines()
           if line.startswith(("VALORIA_CITY_FOCUS_TRACE phase=","VALORIA_CITY_FIXTURE_TRACE phase="))]
    fixture_phases={line.split("phase=",1)[1].split()[0] for line in trace if line.startswith("VALORIA_CITY_FIXTURE_TRACE")}
    if not {"before-select","selected","frame-1","frame-2","after-original-capture","end"}<=fixture_phases:
        raise ValueError("Missing passive Bastion IV trace phases")
    result["focusTrace"]={"logSha256":native.sha256(raw),"lines":len(trace),"fixturePhases":sorted(fixture_phases)}
    result["nativeViewports"]=native_viewports(raw)
    result["transitionTrace"]=transition_trace(raw)
    result["cityEntryViewports"]=entry_proofs(raw)
    result["directBarracksViewports"]=list(sizes)
    result["measurementInputs"]={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in (HERE/"run.py",HERE/"CityFrames.cs.inc",HERE/"CityPortraitEvidence.cs",advanced)}
    return result
native.stage=staged
native.patched=instrument
native.validate=validate
if __name__=="__main__":sys.exit(native.main())
