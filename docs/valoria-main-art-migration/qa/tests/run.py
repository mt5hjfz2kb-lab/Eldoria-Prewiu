"""Run pinned, unchanged Main Unity tests and certify each discovered case and campaign checkpoint."""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET

HERE=Path(__file__).resolve().parent
BASE="d74f1a29d5472e9037d8534142768d4c13667ddd"
NAME_FIXTURE="Unity/Assets/Eldoria/PlayerClarity/Tests/RoyalPlayerNamePromptTests.cs"
NAME_METHOD="DeferredPromptBuildsOnceOnFirstOpenAndReleasesBackdropWhenClosed"
NAME_CASE="Eldoria.PlayerClarity.Tests.RoyalPlayerNamePromptTests."+NAME_METHOD
NAME_ORIGINAL="68ab211ceaf8f8d2c8f5d703168cef9e6a05c989"
NAME_REVIEWED="8bce3369706967ed7bb7169dfd2d8b91c088cadd"
SCENE="Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Valoria_City_World_UI.unity"
CAMERA="docs/evidence/world4x-canon-20261022/authoring/matched-canon-camera-controls.json"
SAVES={"v2":"5f536bdf734d4ee4f72993229fce5332eb2b0885","v3":"dc314fc65a58d1e8da6ab5aa2c53943266ea93fd"}
CHECKPOINTS=["Royal I-II chapter complete and reload","canonical save byte hashes preserved",
 "continuous journey preserves original I-II lineage","continuous IV real contextual council button",
 "continuous V quarry real construction","continuous V actual two-hero mixed-tier preparation",
 "continuous V preparation saved from genuine controls","continuous native I-V authored objectives complete",
 "continuous I-V final saved state exact","six actual hero screens preserve gameplay save and return navigation"]
CHECKPOINTS+=["continuous I-"+str(level)+" native progression and reopened save" for level in (3,4,5)]


def read(p): return json.loads(p.read_text(encoding="utf-8-sig"))
def write(p,obj): p.write_text(json.dumps(obj,ensure_ascii=False,indent=2),encoding="utf-8")
def digest(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def need(ok,reason):
    if not ok: raise ValueError(reason)
def git(root,*args): return subprocess.check_output(["git","-C",root,*args],text=True).strip()
def text_blob(root,path):
    if not (root/path).is_file():
        return None
    committed = git(root, "rev-parse", "HEAD:"+path)
    original = subprocess.check_output(["git", "-C", root, "cat-file", "blob", committed])
    working = (root/path).read_bytes()
    need(working == original or (b"\0" not in original and
         working.replace(b"\r\n", b"\n") == original.replace(b"\r\n", b"\n")),
         "Working fixture differs from the pinned checkout: "+path)
    return committed


def blob(root,path,expected):
    need(text_blob(root,path)==expected,"Unpinned or missing fixture: "+path)


def parse_nunit(path,contract,mode):
    xml=ET.parse(path).getroot()
    need(xml.tag=="test-run","Missing NUnit test-run")
    wanted={f["fixture"]+"."+method:n for f in contract.values() if f["mode"]==mode and "fixture" in f
            for method,n in f["casesByMethod"].items()}
    cases=[];observed=Counter();ids=set()
    for node in xml.findall(".//test-case"):
        full=node.attrib["fullname"]
        need(full not in ids,"Duplicate NUnit test case "+full)
        ids.add(full)
        method=node.get("classname","")+"."+node.get("methodname","")
        if method not in wanted:
            method=full.split("(",1)[0]
        observed[method]+=1
        cases.append({"id":full,"method":method,"result":node.get("result"),"label":node.get("label"),
                      "reason":node.findtext("failure/message") or node.findtext("reason/message"),
                      "seconds":node.get("duration")})
    need(cases and int(xml.attrib["total"])==len(cases),"Empty or incomplete NUnit XML.")
    missing={m:n-observed[m] for m,n in wanted.items() if observed[m]<n}
    failed=[c["id"] for c in cases if c["result"]!="Passed"]
    passed=xml.get("result")=="Passed" and not missing and not failed and int(xml.get("passed","-1"))==len(cases)
    return {"passed":passed,"xmlSha256":digest(path),"missing":missing,"notPassed":failed,"cases":cases}


def forest_seam_receipts(xml):
    # The unmodified Main cases compare the two crown populations at the AF/AG
    # boundary. Require the same measured ratio on the active illustrated quads.
    prefix="Eldoria.Tests."
    methods=("RegionOneCanonIntegratedAcceptanceTests.OneGeographyAndNoInventedGameplayHotspots",
             "RegionOneCanonIntegratedAcceptanceTests.PanoramaHidesOldSquareWithoutRemovingWorldGameObjects",
             "RoyalGoldV3IntegratedAcceptanceTests.ReducedWorldForestPreservesExistingHudAndNoninteractiveDecorations")
    cases={c.get("fullname"):c for c in ET.parse(xml).iter("test-case")}
    rows={}
    for method in methods:
        case=cases.get(prefix+method)
        need(case is not None and case.get("result")=="Passed","Missing successful illustrated forest case: "+method)
        match=re.search(r"ILLUSTRATED_FOREST_SEAM retained=(\d+) surrounding=(\d+) widthRatio=([0-9.,]+) heightRatio=([0-9.,]+)",
                        case.findtext("output",""))
        need(match is not None,"Missing active painted crown measurement: "+method)
        retained,surrounding=map(int,match.group(1,2))
        width,height=(float(v.replace(",",".")) for v in match.group(3,4))
        need(min(retained,surrounding)>10 and .65<=width<=1.45 and .65<=height<=1.45,
             "Painted crowns differ across the original forest boundary: "+method)
        rows[method]=dict(retained=retained,surrounding=surrounding,widthRatio=width,heightRatio=height)
    return rows


def journey_receipt(folder,sha):
    receipt=folder/"integration-result.json"
    r=read(receipt)
    need(r.get("source")==sha and r.get("status")=="INTEGRATION_PASS_ART_REVIEW_REQUIRED" and r.get("scene")==SCENE
         and not r.get("error"),"Journey source, scene or completion differs.")
    missing=sorted(set(CHECKPOINTS)-set(r.get("checks",[])))
    need(not missing,"Missing journey milestones: "+str(missing))
    manifest=folder/"integration-input-manifest.txt"
    signature=(folder/"integration-input-signature.txt").read_text(encoding="utf-8-sig").strip().replace("-","").lower()
    need(signature==hashlib.sha256(manifest.read_text(encoding="utf-8-sig").encode()).hexdigest(),
         "Integrated input signature does not authenticate the manifest.")
    return {"passed":True,"receiptSha256":digest(receipt),"inputSignature":signature,"milestones":CHECKPOINTS,
            "totalFixtureChecks":len(r["checks"])}


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for f in ("checkout","output","unity"): p.add_argument("--"+f,required=True,type=Path)
    p.add_argument("--source",required=True)
    p.add_argument("--blender",type=Path)
    p.add_argument("--journey-from-webgl",type=Path)
    p.add_argument("--gpu-only",action="store_true",help="Focused GPU diagnostic, not full regression certification.")
    a=p.parse_args();root=a.checkout.resolve();out=a.output.resolve();proj=root/"Unity"
    need(out!=root and root not in out.parents and re.fullmatch(r"[0-9a-f]{40}",a.source),"Use a new external output and full SHA.")
    out.mkdir(parents=True,exist_ok=False)
    contract=read(HERE/"contract.json")
    report={"status":"INCOMPLETE","source":a.source,"contractSource":BASE,"contractSha256":digest(HERE/"contract.json"),"runs":{}}
    def record(name,action):
        try: report["runs"][name]=action()
        except Exception as error: report["runs"][name]={"passed":False,"error":str(error)}
        write(out/"manifest.json",report)
    env=dict(os.environ,GITHUB_SHA=a.source,VALORIA_GAMEPLAY_PROBE="1",VALORIA_CONTENT_PROBE="1")
    # Royal integration regressions instantiate their original Editor presentation.
    # The separate Vigilia inventory tests independently require the production presentation.
    env.pop("ELDORIA_NEW_UI_ONLY",None)
    def unity(label,opts,extras=None,renderdoc_home=None,capture_prefix=None):
        args=[a.unity.resolve(),"-batchmode","-force-d3d11","-projectPath",proj,*opts,
              "-logFile",out/(label+".log")]
        if renderdoc_home is not None:
            from prepare_renderdoc import launch_args
            args=launch_args(renderdoc_home,args,root,capture_prefix)
        return subprocess.run(args,cwd=root,env=dict(env,**(extras or {}))).returncode
    def test(mode):
        selected={k:v for k,v in contract.items() if v["mode"]==mode}
        different={}
        council_case=None
        additional_cases={}
        reviewed_forest=set()
        expected_cases=dict(contract)
        for path,f in selected.items():
            current=text_blob(root,path)
            if current==f["blob"]:
                continue
            if f.get("councilFixtureBlob") and current==f["councilFixtureBlob"]:
                from council_check import CASE
                council_case=CASE
                continue
            if path==NAME_FIXTURE and f["blob"]==NAME_ORIGINAL and current==NAME_REVIEWED:
                # The only change to this exact historical fixture is one additional case.
                expected_cases[path]=dict(f,casesByMethod={**f["casesByMethod"],NAME_METHOD:1})
                additional_cases[NAME_CASE]=current
                continue
            if (f["blob"]=="278ea80472e0addd40fd13bfe635c86acaa56d51" and
                    path=="Unity/Assets/Eldoria/Tests/PlayMode/RegionOneCanonIntegratedAcceptanceTests.cs" and
                    # Reviewed successor keeps the same combined forest thresholds
                    # and adds wood/stone renderer checks at 109.99 -> 110 -> 109.99.
                    current=="a68543875ab220205b5cabaafb9603c79ed32dc1"):
                reviewed_forest.add("region")
                continue
            if (f.get("councilFixtureBlob")=="4f0ce2e7dd993a77662855f1904fd8ae2cf684ad" and
                    current=="e4ff871d7fcbe228066b02993dfbc539a033ac27"):
                # The same Council interactions must run in a separate process.
                reviewed_forest.add("hud")
                from council_check import CASE
                council_case=CASE
                continue
            different[path]={"base":f["blob"],"checkout":current}
        assemblies=[v["assembly"] for v in selected.values() if "assembly" in v]
        xml=out/(mode+".xml")
        # Keep EditMode and PlayMode independent. Missing camera inputs can still
        # produce real NUnit results for the remaining PlayMode cases.
        extras={"ELDORIA_REGION1_CAPTURE_OUT":str(out/"region"),"ALDRIC_CITY_SCREENSHOT_DIR":str(out/"aldric"),"VALORIA_CONTENT_PROBE":"0"}
        if mode=="PlayMode":
            extras["VALORIA_QA_REGION_PARITY"]=str(out/"geography")
        # The additional Council test needs the live Vigilia canvas. Keep every
        # original test in its original Royal environment, then run that single
        # test separately. These are Unity Test Framework's exact name filters.
        filters=["-testFilter","!"+council_case] if council_case else []
        exitcode=unity(mode,["-runTests","-testPlatform",mode,"-assemblyNames",";".join(assemblies),*filters,"-testResults",xml],extras)
        receipt=parse_nunit(xml,expected_cases,mode)
        if additional_cases:
            receipt["reviewedAdditionalCases"]=additional_cases
        # Preserve the authenticated NUnit cases even when an independent
        # visual gate fails. A failed gate must stay failed; it must not
        # erase the other test results or suppress the separate Council run.
        independent_errors={}
        if reviewed_forest:
            try:
                need(reviewed_forest=={"region","hud"},"The reviewed regional and HUD evidence must be verified together")
                receipt["illustratedForest"]=forest_seam_receipts(xml)
            except Exception as error:
                independent_errors["illustratedForest"]=str(error)
        if council_case:
            try:
                from council_check import ASSEMBLY, verify_result
                need(not any(c["id"]==council_case for c in receipt["cases"]),"Council included in legacy test group")
                active_xml=out/"PlayMode-council.xml"
                active_status=unity("PlayMode-council",["-runTests","-testPlatform",mode,"-assemblyNames",ASSEMBLY,
                                   "-testFilter",council_case,"-testResults",active_xml],{"ELDORIA_NEW_UI_ONLY":"1"})
                need(active_status==0,"Vigilia council process failed")
                receipt["activeCanvasCouncil"]=verify_result(active_xml)
            except Exception as error:
                independent_errors["activeCanvasCouncil"]=str(error)
        if independent_errors:
            receipt["independentGateErrors"]=independent_errors
            receipt["passed"]=False
        receipt["exit"]=exitcode
        receipt["testSourceChangesRequiringReview"]=different
        receipt["passed"] &= exitcode==0 and not different
        return receipt
    def bake():
        recipe=root/"tools/bastion-iii/author-frontier.py"
        need(a.blender and a.blender.is_file() and recipe.is_file(),"Need the pinned Blender recipe and executable for generated Bastion III assets.")
        with (out/"author.log").open("w",encoding="utf-8") as io:
            subprocess.run([a.blender.resolve(),"--background","--python-exit-code","1","--python",recipe],
                           cwd=root,env=env,stdout=io,stderr=subprocess.STDOUT,check=True)
        need(unity("bake",["-executeMethod","Eldoria.ReferenceClean.Editor.BastionIIIArtBake.Build"])==0,"Canonical Bastion III authoring failed.")
        folder=proj/Path(SCENE).parent/"Resources/BastionIII"
        paths=[folder/"PrivateFissure.glb"]+[folder/"Granary"/(item+".prefab") for item in ("Granary","StoneWorkshop","StockCrate","StockSack","StockBarrel")]
        return {"passed":True,"generated":{f.name:digest(f) for f in paths}}
    def historic():
        for version,sha in SAVES.items():
            path=f"docs/evidence/valoria-layered-construction-20261016/playable-entry-{version}/complete-playerstate-before-reset.json"
            blob(root,path,sha)
        stage=proj/"Assets/Editor/ValoriaMigrationHistoricalQA"
        need(not stage.exists() and not stage.with_suffix(".meta").exists(),"Observer path is occupied.")
        stage.mkdir(parents=True);folder=out/"historical"
        try:
            observer=HERE/"HistoricalSaveRoundtrip.cs";shutil.copy2(observer,stage/observer.name)
            need(unity("historical",["-executeMethod","HistoricalSaveRoundtrip.Run"],{"VALORIA_QA_HISTORICAL":str(folder)})==0,"Historical save fixture failed.")
            return {"passed":True,"observerSha256":digest(observer),"states":{v:digest(folder/v/"reopened.json") for v in SAVES}}
        finally:
            shutil.rmtree(stage);stage.with_suffix(".meta").unlink(missing_ok=True)
    def native_frame_costs(gpu_capture=False):
        stage=proj/"Assets/Editor/ValoriaNativeFrameCostQA"
        need(not stage.exists() and not stage.with_suffix(".meta").exists(),"Occupied native metrics staging root")
        stage.mkdir(parents=True)
        folder=out/("gpu-render" if gpu_capture else "native-frame-costs")
        observer=HERE/"ValoriaNativeFrameCosts.cs"
        try:
            shutil.copy2(observer,stage/observer.name)
            companion=HERE/"ValoriaGpuCapture.cs"
            shutil.copy2(companion,stage/companion.name)
            flags=["-executeMethod","Eldoria.MigrationQA.ValoriaNativeFrameCosts.Run"]
            settings={"VALORIA_QA_NATIVE_METRICS":str(folder),"ELDORIA_NEW_UI_ONLY":"1","VALORIA_QA_PRIVATE_RDC":""}
            if gpu_capture:
                # Keep captures containing graphics resources private, outside GitHub artifacts.
                location=Path(os.environ["LOCALAPPDATA"])/"Eldoria/PrivateQA/PR201"/a.source/"GPU"/(
                    os.environ["GITHUB_RUN_ID"]+"-"+os.environ["GITHUB_RUN_ATTEMPT"])
                location.mkdir(parents=True,exist_ok=False)
                settings["VALORIA_QA_PRIVATE_RDC"]=str(location)
                # The previous exact run showed -load-renderdoc could not locate an installation.
                # Use the official, privately extracted tool to launch this isolated editor.
                from prepare_renderdoc import prepare
                renderdoc_home=prepare(location/"toolset")
                need(unity(folder.name,flags,settings,renderdoc_home,location/"launch")==0,
                     "RenderDoc could not launch/wait for the native capture")
                # The launcher reports its own result, not Unity's. Require the observer's marker.
                need((folder/"observer-completed.txt").is_file() and
                     (folder/"observer-completed.txt").read_text(encoding="utf-8-sig").strip()==a.source,
                     "Unity GPU observer did not complete normally")
            else:
                need(unity(folder.name,flags,settings)==0,"Native capture failed: "+folder.name)
            if gpu_capture:
                from replay_gpu import prepare_private_replay, replay_one
                replay_executable=prepare_private_replay(renderdoc_home,location,folder)
                receipts={}
                for state in ("city-0","world-0"):
                    info=read(folder/(state+".json"))
                    need(info["source"]==a.source and info["state"]==state and info["width"]==390 and info["height"]==844
                         and info["scene"]==SCENE and info["api"]=="Direct3D11","GPU capture identity mismatch")
                    images=[folder/(state+"-"+suffix+".png") for suffix in ("production","urp-overdraw")]
                    need(all(p.is_file() and p.stat().st_size>100 for p in images),"Missing camera/debug GPU readback")
                    hashes=[digest(p) for p in images]
                    raw=location/(state+".rdc")
                    if info["captureStatus"]=="PRIVATE_D3D11_CAPTURE":
                        need(raw.is_file() and digest(raw)==info["captureSha256"],"Private graphics capture changed")
                    replay=folder/(state+".pixel-history.json")
                    replay_error=None
                    if info["captureStatus"]=="PRIVATE_D3D11_CAPTURE":
                        try:
                            replay_one(replay_executable,HERE/"gpu_pixel_history.py",folder/(state+".json"),raw,replay)
                        except (subprocess.TimeoutExpired,subprocess.CalledProcessError) as error:
                            # Preserve evidence and attempt the second frame independently.
                            replay_error=str(error)
                    replayed=False
                    if replay_error is None and replay.is_file() and not Path(str(replay)+".failed").exists():
                        observation=read(replay)
                        replayed=(observation.get("status")=="SAMPLED_PIXEL_HISTORY" and
                                  observation.get("source")==a.source and observation.get("state")==state and
                                  observation.get("captureSha256")==info.get("captureSha256") and
                                  any(any(p.get("history") for p in t.get("pixels",[]))
                                      for t in observation.get("targets",[])))
                    receipts[state]={"status":info["captureStatus"],"images":hashes,"distinct":hashes[0]!=hashes[1],
                                     "rasterHistory":digest(replay) if replayed else None,
                                     "replayError":replay_error}
                return {"passed":all(r["rasterHistory"] for r in receipts.values()),"observations":receipts,
                        "coverage":"Nine pixels per matched color attachment. Match source, state and device before comparison."}

            states={f"{view}-{cycle}" for cycle in range(3) for view in ("city","world")}
            need({p.stem for p in folder.glob("*.json")}==states,"Missing matched native frame costs")
            hashes={}
            for state in sorted(states):
                path=folder/(state+".json")
                observation=read(path)
                need(observation["source"]==a.source and observation["state"]==state and len(observation["frames"])==48
                     and observation["scene"]==SCENE and all(frame["targetRenders"]==1 and frame["drawCalls"]>0
                     for frame in observation["frames"]),"Unmeasurable or mismatched native frames at "+state)
                hashes[state]=digest(path)
            return {"passed":True,"observerSha256":digest(observer),"states":hashes}
        finally:
            shutil.rmtree(stage);stage.with_suffix(".meta").unlink(missing_ok=True)

    def journey():
        if a.journey_from_webgl:
            folder=a.journey_from_webgl.resolve();info=read(folder/"manifest.json")
            need(info["source"]==a.source and info["status"]=="PRIVATE_PACKAGE_VERIFIED" and info["target"]=="WebGL","WebGL receipt is not for this source.")
            result=journey_receipt(folder,a.source);result["privateBuildManifestSha256"]=digest(folder/"manifest.json")
            return result
        folder=root/"docs/evidence/valoria-reference-clean"
        folder.mkdir(parents=True,exist_ok=True)
        paths=[folder/n for n in ("integration-result.json","integration-input-manifest.txt","integration-input-signature.txt")]
        originals={x:x.read_bytes() for x in paths if x.is_file()}
        try:
            for x in originals: x.unlink()
            code=unity("journey",["-executeMethod","Eldoria.ReferenceClean.Editor.ValoriaIntegrationBuild.ValidateCurrent"])
            for x in paths:
                if x.exists(): shutil.copyfile(x,out/x.name)
            need(code==0,"Main's original integrated I–V fixture failed.")
            return journey_receipt(out,a.source)
        finally:
            for x in paths:
                if x in originals:x.write_bytes(originals[x])
                else:x.unlink(missing_ok=True)
    try:
        need(a.unity.is_file() and git(root,"rev-parse","HEAD")==a.source,"Unity executable or source mismatch.")
        need(not git(root,"status","--porcelain","--untracked-files=no") and
             not git(root,"ls-files","--others","--","Unity/Assets","Unity/Packages","Unity/ProjectSettings"),"Use a pristine disposable checkout.")
        need("m_EditorVersion: 6000.3.23f1" in (proj/"ProjectSettings/ProjectVersion.txt").read_text(),"Unexpected project version.")
        if a.gpu_only:
            record("BastionIII-inputs",bake)
            if report["runs"]["BastionIII-inputs"]["passed"]:
                record("gpu-render",lambda:native_frame_costs(gpu_capture=True))
            if set(report["runs"])=={"BastionIII-inputs","gpu-render"} and all(x["passed"] for x in report["runs"].values()):
                report["status"]="GPU_DIAGNOSTIC_VERIFIED"
        else:
            record("EditMode",lambda:test("EditMode"))
            record("camera-input",lambda:(blob(root,CAMERA,"688183e3bf761191e25646ad8d5f14b2f397f010") or {"passed":True}))
            record("BastionIII-inputs",bake)
            observer=HERE/"RegionParityObservation.cs"
            staged=proj/"Assets/Eldoria/Tests/PlayMode"/observer.name
            need(not staged.exists() and not staged.with_suffix(".cs.meta").exists(),"Geography observer path occupied.")
            try:
                shutil.copy2(observer,staged)
                record("PlayMode",lambda:test("PlayMode"))
                def geography():
                    files={name:out/"geography"/name for name in ("grid.bin","routes.bin")}
                    need(all(p.is_file() and p.stat().st_size>0 for p in files.values()),"Missing runtime geography output.")
                    case="Eldoria.Tests.RegionParityObservation.RecordRuntimeGeography"
                    need(any(c["id"]==case and c["result"]=="Passed" for c in report["runs"]["PlayMode"]["cases"]),
                         "Missing geography observer NUnit success.")
                    return {"passed":True,"observerSha256":digest(observer),"files":{k:digest(p) for k,p in files.items()}}
                record("geography",geography)
            finally:
                staged.unlink(missing_ok=True)
                staged.with_suffix(".cs.meta").unlink(missing_ok=True)
            record("native-frame-costs",native_frame_costs)
            record("gpu-render",lambda:native_frame_costs(gpu_capture=True))
            record("historical",historic)
            record("journey",journey)
            if all(r["passed"] for r in report["runs"].values()):report["status"]="VERIFIED"
    except Exception as error:report["error"]=str(error)
    finally:write(out/"manifest.json",report)
    return 0 if report["status"]==("GPU_DIAGNOSTIC_VERIFIED" if a.gpu_only else "VERIFIED") else 1

if __name__=="__main__":sys.exit(main())
