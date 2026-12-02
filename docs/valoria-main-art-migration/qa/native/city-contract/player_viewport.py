"""Real standalone Windows viewport probe; diagnostic build only, never distributed.
Port the identical disposable city fixture and observers to a real rendered player.
No synthetic target, no manual HUD reflow, no change to the production source tree.
"""
import argparse
import base64
import contextlib
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

import run as city

HERE = Path(__file__).resolve().parent
MODE = "Unity Windows standalone; actual framebuffer; disposable fixture save"
SCENE = "Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Valoria_City_World_UI.unity"

def once(data, old, new):
    if data.count(old) != 1:
        raise ValueError("Unexpected observer anchor: "+repr(old[:100]))
    return data.replace(old, new)

def load(path):
    return path.read_text(encoding="utf-8-sig")

def digest(data):
    return hashlib.sha256(data).hexdigest()

def generated_sources(probe):
    baseline=load(HERE.parent/"EldoriaCityBaselineSnapshot.cs")
    for old,new in [
        ("#if UNITY_EDITOR\n",""),("\n#endif",""),("using UnityEditor;\n",""),
        ('meshGuid = shared ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(shared)) : "";',
         'meshGuid = ""; // AssetDatabase is not available in a standalone player.'),
        ('meshGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(physical.sharedMesh));',
         'meshGuid = "";')
    ]:
        baseline=once(baseline,old,new)

    inventory=load(probe)
    for old,new in [
        ("using UnityEditor;\n",""),("using UnityEditor.SceneManagement;\n",""),
        ("public int resourceBindingVersion = 1;","public int resourceBindingVersion = 1;\n            public bool assetDatabaseAvailable = false;"),
        ("AssetDatabase.GetAssetPath(value)",'""'),("AssetDatabase.GetAssetPath(obj)",'""'),
        ("scene.IsValid() && scene.isLoaded && !EditorUtility.IsPersistent(c)\n                && !EditorSceneManager.IsPreviewScene(scene)",
         "scene.IsValid() && scene.isLoaded"),
        ("""                        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh.sharedMesh, out string guid, out long localId))
                        {
                            row.meshGuid = guid;
                            row.meshLocalId = localId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        }
""",""),
        ("if (!EditorApplication.isPlaying)", "if (!UnityEngine.Application.isPlaying)")
    ]:
        inventory=once(inventory,old,new)
    start=inventory.index('        [MenuItem("Tools/Eldoria QA/Capture live inventory", true)]')
    end=inventory.index("        public static void Capture(string path",start)
    inventory=inventory[:start]+inventory[end:]

    portrait=load(HERE/"CityPortraitEvidence.cs")
    for old,new in [
        ("using UnityEditor;\n",""),("[InitializeOnLoad]\n",""),
        ("static CityPortraitEvidence(){",
         "[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]\n    static void Initialize(){"),
        ('if(!camera || !camera.targetTexture)throw new InvalidOperationException("No live city render target");',
         'if(!camera || camera.targetTexture)throw new InvalidOperationException("Expected actual player framebuffer");'),
        ("width=camera.targetTexture.width,height=camera.targetTexture.height",
         "width=Screen.width,height=Screen.height"),
        ('At(id+"-collider-"+n+"-"+k,p,p.z>=camera.nearClipPlane);',
         '''At(id+"-collider-"+n+"-"+k,p,p.z>=camera.nearClipPlane);
                    // Preserve exact corner rays and additionally test genuinely interior
                    // points. No numerical tolerance or old ray is removed.
                    var inner=camera.WorldToScreenPoint(bounds.center+Vector3.Scale(bounds.extents*.5f,
                        new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));
                    At(id+"-collider-"+n+"-inside-"+k,inner,inner.z>=camera.nearClipPlane);''')
    ]:
        portrait=once(portrait,old,new)

    frames=load(HERE/"CityFrames.cs.inc")
    frames=once(frames,"                            var poseBefore=camera.transform.position;",
        """                            yield return new WaitForEndOfFrame();
                            Need(UnityEngine.Screen.width==size.x && UnityEngine.Screen.height==size.y &&
                                (host.Selected??"")==expected && host.PlayerCamera==camera && !camera.targetTexture,
                                "Rendered player changed before end-of-frame capture");
                            var poseBefore=camera.transform.position;""")
    runtime=once(RUNTIME,"// INSERT CITY FRAMES",frames)
    for name,value in [("baseline",baseline),("inventory",inventory),("portrait",portrait),("runtime",runtime)]:
        if re.search(r"\b(?:UnityEditor|EditorApplication|EditorUtility|EditorSceneManager|AssetDatabase)\s*\.",value):
            raise ValueError("Editor-only call remains in "+name)
    return {
        "EldoriaCityBaselineSnapshot.cs":baseline,
        "ValoriaLiveInventory.cs":inventory,
        "CityPortraitEvidence.cs":portrait,
        "StandaloneCityProbe.cs":runtime,
        "Editor/StandaloneCityBuild.cs":BUILDER
    }

RUNTIME=r'''
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Eldoria.Application;
using Eldoria.Domain;
using Eldoria.ReferenceClean;
using Eldoria.BreachWatch;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Eldoria.MigrationQA {
    public sealed class StandaloneCityProbe:MonoBehaviour {
        static ValoriaIntegratedWorld host;
        static string output;
        static void Need(bool condition,string message) {
            if(!condition)throw new InvalidOperationException(message);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() {
            if(UnityEngine.Application.isEditor)return;
            output=Environment.GetEnvironmentVariable("VALORIA_MIGRATION_OUTPUT");
            if(Environment.GetEnvironmentVariable("VALORIA_GAMEPLAY_PROBE")!="1" ||
               Environment.GetEnvironmentVariable("ELDORIA_NEW_UI_ONLY")!="1" ||
               Environment.GetEnvironmentVariable("VALORIA_MIGRATION_SUITE")!="city-contract" ||
               string.IsNullOrEmpty(output)) {
                Debug.LogError("Refuse standalone diagnostic without isolated fixture environment");
                UnityEngine.Application.Quit(1);return;
            }
            new GameObject("Private standalone viewport observation").AddComponent<StandaloneCityProbe>();
        }
        void Start(){StartCoroutine(Guard());}
        IEnumerator Guard(){
            var sequence=Run();
            while(true){
                object current=null;bool more=false;Exception failure=null;
                try { more=sequence.MoveNext();if(more)current=sequence.Current; }
                catch(Exception error){failure=error;}
                if(failure!=null){
                    Debug.LogException(failure);
                    File.WriteAllText(Path.Combine(output,"player-error.txt"),failure.ToString());
                    UnityEngine.Application.Quit(1);yield break;
                }
                if(!more)break;
                yield return current;
            }
            Debug.Log("VALORIA_STANDALONE_CITY_MATRIX_COMPLETE");
            UnityEngine.Application.Quit(0);
        }
        IEnumerator Run(){
            Need(!UnityEngine.Application.isBatchMode,"Real player must render, not run in batch mode");
            Need(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null,"No rendered device");
            var deadline=Time.realtimeSinceStartup+300f;
            while(Time.realtimeSinceStartup<deadline){
                host=Object.FindFirstObjectByType<ValoriaIntegratedWorld>();
                if(host&&host.Ready&&host.City&&host.Hud)break;
                yield return null;
            }
            Need(host&&host.Ready&&host.City&&host.City.Probe&&host.Hud&&host.City.Clock is ValoriaReferenceCleanGameplay.TestClock,
                "Disposable production host and fixture clock unavailable");
            // Canonical first-entry flow from ValoriaIntegrationBuild; do not write name directly.
            var coordinator=host.Hud.GetComponent<Eldoria.PlayerClarity.RoyalPlayerEntryCoordinator>();
            Need(coordinator,"Missing real first-entry coordinator");
            coordinator.Refresh();
            var before=host.City.Gateway.Snapshot();
            if(string.IsNullOrWhiteSpace(before.PlayerName)){
                var prompt=host.Hud.GetComponentInChildren<Eldoria.PlayerClarity.RoyalPlayerNamePrompt>(true);
                Need(prompt&&prompt.IsOpen,"Missing real nickname prompt");
                var input=prompt.GetComponentInChildren<InputField>(true);
                Need(input,"Missing real nickname input");
                input.text="Prueba Valoria";prompt.Confirm();coordinator.Refresh();
                var after=host.City.Gateway.Snapshot();
                Need(after.PlayerName=="Prueba Valoria"&&!coordinator.IsBlockingNarrative &&
                     after.PlayerId==before.PlayerId&&JsonUtility.ToJson(after.Resources)==JsonUtility.ToJson(before.Resources),
                     "Canonical nickname failed or modified resources");
            }
            yield return new WaitForSecondsRealtime(1f);
            for(int pages=0;host.Hud.NarrativeOpen;pages++){
                Need(pages<30,"Cannot finish canonical introduction");
                host.Hud.Modal.Extra.onClick.Invoke();yield return null;
            }
            var frames=CityContractFrames();
            while(frames.MoveNext())yield return frames.Current;
        }
        [Serializable] sealed class Sample {
            public string suite="city-contract",sourceCommit,state,screenshot,screenshotSha256,inventory,
                unity,scene,camera,cameraTarget="",graphicsDevice,
                mode="Unity Windows standalone; actual framebuffer; disposable fixture save";
            public int width,height,editorWidth,editorHeight,frame;
        }
        static void Capture(BreachWatchHud ui,string fixture,string name,int width,int height,Func<bool> verify){
            var cam=host.PlayerCamera;
            Need(cam&&!cam.targetTexture&&verify()&&!CityModalVisible()&&host.City.Probe&&ui.ProductionPresentation&&ui.IndependentCanvas&&ui.LegacyPresentationHidden,
                "Capture requires the actual rendered canonical player");
            string folder=Path.GetDirectoryName(fixture);
            string state="real-unity-"+name+"-"+width+"x"+height;
            int frame=Time.frameCount;
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            Need(image&&image.width==width&&image.height==height,"Framebuffer dimensions differ from actual viewport");
            byte[] png;
            try{png=image.EncodeToPNG();}finally{Object.Destroy(image);}
            var row=new Sample{sourceCommit=Environment.GetEnvironmentVariable("ELDORIA_QA_SOURCE_SHA"),state=state,
                screenshot=state+".png",inventory=state+".inventory.json",width=width,height=height,
                editorWidth=Screen.width,editorHeight=Screen.height,frame=frame,unity=UnityEngine.Application.unityVersion,
                scene=host.gameObject.scene.path,camera=cam.name,graphicsDevice=SystemInfo.graphicsDeviceType.ToString()};
            using(var hash=SHA256.Create())row.screenshotSha256=BitConverter.ToString(hash.ComputeHash(png)).Replace("-","").ToLowerInvariant();
            string filename=Path.Combine(folder,row.screenshot);
            Need(!File.Exists(filename),"Duplicate actual framebuffer");
            File.WriteAllBytes(filename,png);
            ValoriaLiveInventory.Capture(Path.Combine(folder,row.inventory),row.sourceCommit,state);
            global::EldoriaCityBaselineSnapshot.Capture(folder,state);
            global::CityPortraitEvidence.CaptureFrame(host,folder,state);
            Need(Time.frameCount==frame&&!cam.targetTexture&&!CityModalVisible()&&verify(),"Observed frame diverged from unobstructed framebuffer");
            using(var stream=new FileStream(Path.Combine(folder,state+".sample.json"),FileMode.CreateNew))
            using(var writer=new StreamWriter(stream))writer.Write(JsonUtility.ToJson(row,true));
        }
        // INSERT CITY FRAMES
    }
}
'''

BUILDER=r'''
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Eldoria.ReferenceClean;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Eldoria.MigrationQA.Editor {
    public static class StandaloneCityBuild {
        const string Scene="Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Valoria_City_World_UI.unity";
        public static void Build(){
            int exit=1;
            var libraries=new Dictionary<string,byte[]>();
            try{
                string output=Environment.GetEnvironmentVariable("VALORIA_QA_PLAYER_EXE");
                if(string.IsNullOrEmpty(output)||File.Exists(output))throw new Exception("Fresh private player path required");
                if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64))
                    throw new Exception("Windows64 player module missing");
                EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
                var host=Object.FindFirstObjectByType<ValoriaIntegratedWorld>();
                var render=Object.FindFirstObjectByType<ValoriaReferenceCleanRenderSettings>();
                if(!host||!host.HudPrefab||!host.WorldRoot||!host.WorldCamera||!render||!render.scenePipeline)
                    throw new Exception("Canonical integrated scene bindings/pipeline missing");
                GraphicsSettings.defaultRenderPipeline=render.scenePipeline;
                QualitySettings.renderPipeline=render.scenePipeline;
                // Exact exclusion of unused external libraries from the canonical Windows builder.
                var dependencies=new HashSet<string>(AssetDatabase.GetDependencies(Scene,true));
                foreach(var path in AssetDatabase.FindAssets("t:ValoriaExternalAssetLibrary").Select(AssetDatabase.GUIDToAssetPath)){
                    if(dependencies.Contains(path))throw new Exception("Canonical scene depends on legacy library: "+path);
                    libraries[path]=File.ReadAllBytes(path);
                    var asset=AssetDatabase.LoadMainAssetAtPath(path);var serialized=new SerializedObject(asset);var it=serialized.GetIterator();
                    while(it.Next(true))if(it.propertyType==SerializedPropertyType.ObjectReference&&it.name!="m_Script")it.objectReferenceValue=null;
                    serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(asset);
                }
                AssetDatabase.SaveAssets();
                // Isolate player preferences from every production application.
                PlayerSettings.companyName="EldoriaPrivateQA";
                PlayerSettings.productName="ValoriaStandaloneViewportQA";
                PlayerSettings.runInBackground=true;
                PlayerSettings.resizableWindow=true;
                PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth=390;PlayerSettings.defaultScreenHeight=844;
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName=output,
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.StrictMode|BuildOptions.Development});
                if(report.summary.result!=BuildResult.Succeeded||report.summary.totalErrors!=0||!File.Exists(output))
                    throw new Exception("Private standalone diagnostic build failed: "+report.summary.result);
                Debug.Log("VALORIA_STANDALONE_DIAGNOSTIC_COMPILED");exit=0;
            }catch(Exception e){Debug.LogException(e);}
            finally{foreach(var pair in libraries)File.WriteAllBytes(pair.Key,pair.Value);}
            EditorApplication.Exit(exit);
        }
    }
}
'''

@contextlib.contextmanager
def stage(project,probe,manifest):
    folder=project/"Assets/ValoriaStandaloneViewportQA"
    focus=project/city.FOCUS_PATH
    if folder.exists() or folder.with_suffix(".meta").exists():
        raise ValueError("Unexpected existing runtime diagnostic directory")
    original=focus.read_bytes()
    changed=city.patch_focus_trace(original)
    files=generated_sources(probe)
    settings={path:path.read_bytes() for path in (project/"ProjectSettings").glob("*.asset")}
    manifest["fixtures"]={"focus-trace":{"sourceSha256":digest(original),"instrumentedSha256":digest(changed)},
        "playerSources":{name:digest(content.encode()) for name,content in files.items()}}
    folder.mkdir()
    try:
        for name,content in files.items():
            dest=folder/name
            dest.parent.mkdir(parents=True,exist_ok=True)
            dest.write_text(content,encoding="utf-8")
        focus.write_bytes(changed)
        yield
    finally:
        if focus.read_bytes()!=changed:
            raise RuntimeError("Unexpected change to disposable focus instrument")
        focus.write_bytes(original)
        shutil.rmtree(folder)
        folder.with_suffix(".meta").unlink(missing_ok=True)
        for path,raw in settings.items():
            path.write_bytes(raw)

def narrative_quiet_trace(raw, samples):
    """Require one observed unobstructed state per frame and per level reload.
    Action counts are observed, not a gameplay contract (typewriter timing).
    The completed story-key sets can be compared on the matched player pair.
    """
    expected = {(width, level, state) for width in (390, 844)
                for level in range(1, 6)
                for state in ("reload", "overview", "bastion", "sawmill", "barracks", "granary", "stoneworks")}
    quiet, actions = {}, {}
    last_frame = -1
    for line in raw.splitlines():
        if not line.startswith(("VALORIA_CITY_QUIET ", "VALORIA_CITY_NARRATIVE_ACTION ")):
            continue
        tag, *parts = line.split()
        row = dict(part.split("=", 1) for part in parts)
        fields = {"width", "level", "state", "frame"}
        extra = ({"selected", "actions", "quietFrames", "seen"} if tag.endswith("_QUIET")
                 else {"action", "speaker64"})
        if len(parts) != len(row) or set(row) != fields | extra:
            raise ValueError("Malformed narrative observation")
        key = (int(row["width"]), int(row["level"]), row["state"])
        frame = int(row["frame"])
        if key not in expected or key in quiet or frame < last_frame:
            raise ValueError("Unexpected, duplicate or out-of-order narrative state")
        last_frame = frame
        previous = actions.setdefault(key, [])
        if tag.endswith("_ACTION"):
            if int(row["action"]) != len(previous) + 1 or len(previous) >= 40:
                raise ValueError("Missing or repeated canonical narrative action")
            previous.append({"frame": frame, "speaker": base64.b64decode(row["speaker64"], validate=True).decode("utf-8")})
            continue
        seen = row["seen"].split(",") if row["seen"] else []
        if not seen or len(seen) != len(set(seen)) or int(row["quietFrames"]) < 3 or int(row["actions"]) != len(previous):
            raise ValueError("Incomplete unobstructed narrative observation")
        width, level, state = key
        if state == "reload":
            if row["selected"]:
                raise ValueError("Narrative reload retained a selection")
        else:
            height = 844 if width == 390 else 390
            sample = samples["real-unity-contract-"+str(level)+"-"+state+"-"+str(width)+"x"+str(height)]
            if sample["frame"] < frame or (sample["selected"] or "") != row["selected"]:
                raise ValueError("Narrative observation and captured frame differ")
        quiet[key] = {"frame": frame, "selected": row["selected"], "seen": seen,
                      "quietFrames": int(row["quietFrames"]), "actions": previous}
    if set(quiet) != expected:
        raise ValueError("Missing unobstructed city states: "+str(sorted(expected-set(quiet))))
    return {"/".join(map(str, key)): value for key, value in quiet.items()}


def self_test():
    from tempfile import TemporaryDirectory
    probe=HERE.parent/"ValoriaLiveInventory.cs"
    files=generated_sources(probe)
    assert len(files)==5
    assert "WaitForEndOfFrame()" in files["StandaloneCityProbe.cs"]
    assert files["StandaloneCityProbe.cs"].count("void Capture(")==1
    assert "ScreenCapture.CaptureScreenshotAsTexture()" in files["StandaloneCityProbe.cs"]
    assert "ui.Reflow(" not in files["StandaloneCityProbe.cs"]
    assert "camera.aspect=" not in files["StandaloneCityProbe.cs"]
    assert '+"-inside-"+k' in files["CityPortraitEvidence.cs"]
    assert "camera.targetTexture.width" not in files["CityPortraitEvidence.cs"]
    assert "BeforeSceneLoad" in files["CityPortraitEvidence.cs"]
    assert "assetDatabaseAvailable = false" in files["ValoriaLiveInventory.cs"]
    try:once("twice twice","twice","other")
    except ValueError:pass
    else:raise AssertionError("Ambiguous source anchor accepted")
    with TemporaryDirectory() as tmp:
        broken=Path(tmp)/"broken.cs"
        broken.write_text(load(probe).replace("using UnityEditor;","// missing expected anchor"),encoding="utf-8")
        try:generated_sources(broken)
        except ValueError:pass
        else:raise AssertionError("Unexpected inventory source accepted")
    print("Standalone observer transformation and negative anchors: PASS (not Unity compilation)")

def main():
    if sys.argv[1:]==["--self-test"]:
        self_test();return 0
    p=argparse.ArgumentParser(description=__doc__)
    for key in ("checkout","unity","output","probe","blender"):
        p.add_argument("--"+key,required=True,type=Path)
    a=p.parse_args()
    root,unity,out,probe,blender=(getattr(a,k).resolve() for k in ("checkout","unity","output","probe","blender"))
    if out==root or root in out.parents or not unity.is_file() or not probe.is_file():
        p.error("Expected exact disposable checkout and external new output")
    native=city.native
    source=native.git(root,"rev-parse","HEAD")
    if not re.fullmatch(r"[a-f0-9]{40}",source) or native.git(root,"status","--porcelain","--untracked-files=no"):
        p.error("Expected clean pinned checkout")
    if native.git(root,"ls-files","--others","--","Unity/Assets","Unity/Packages","Unity/ProjectSettings"):
        p.error("Unexpected untracked source inputs")
    project=root/"Unity"
    version=next(x.split(": ",1)[1] for x in (project/"ProjectSettings/ProjectVersion.txt").read_text().splitlines() if x.startswith("m_EditorVersion: "))
    out.mkdir(parents=True,exist_ok=False)
    exe=out.parent/"private-player"/"ValoriaViewportQA.exe"
    private_temp=out.parent/"standalone-temp"
    private_temp.mkdir(exist_ok=False)
    env=dict(os.environ,VALORIA_GAMEPLAY_PROBE="1",ELDORIA_NEW_UI_ONLY="1",ELDORIA_QA_SOURCE_SHA=source,
        ISSUE186_VIGILIA_SOURCE=source,GITHUB_SHA=source,VALORIA_MIGRATION_OUTPUT=str(out),
        VALORIA_MIGRATION_SUITE="city-contract",VALORIA_QA_PLAYER_EXE=str(exe),
        EARLY_RETENTION_EVIDENCE=str(out/"retention-fixture"),TMP=str(private_temp),TEMP=str(private_temp))
    manifest={"sourceCommit":source,"projectVersion":version,"mode":MODE,
        "driverSha256":digest(RUNTIME.encode()),"cityProbeSha256":digest((HERE.parent/"EldoriaCityBaselineSnapshot.cs").read_bytes()),
        "probeSha256":digest(probe.read_bytes()),"launcherSha256":digest(Path(__file__).read_bytes()),"runs":{},"status":"INCOMPLETE"}
    try:
        manifest["generatedChapterThree"]=native.prepare_chapter_three(root,project,unity,blender,out)
        with stage(project,probe,manifest):
            subprocess.run([str(unity),"-batchmode","-force-d3d11","-buildTarget","Win64","-projectPath",str(project),
                "-executeMethod","Eldoria.MigrationQA.Editor.StandaloneCityBuild.Build","-logFile",str(out/"player-build.log")],
                cwd=root,env=env,check=True,timeout=7200)
        if not exe.is_file() or "VALORIA_STANDALONE_DIAGNOSTIC_COMPILED" not in load(out/"player-build.log"):
            raise ValueError("Unverified diagnostic player build")
        # No batchmode flag on the actual player. Windows may reject the requested
        # physical viewport; the unchanged strict fixture fails rather than substituting an RT.
        manifest["playerExeSha256"]=digest(exe.read_bytes())
        log=out/"city-contract.log"
        result=subprocess.run([str(exe),"-screen-fullscreen","0","-screen-width","390","-screen-height","844",
            "-force-d3d11","-logFile",str(log)],env=env,cwd=exe.parent,timeout=3600)
        manifest["runs"]["city-contract"]={"exit":result.returncode,"method":"WindowsStandaloneActualFramebuffer"}
        run=manifest["runs"]["city-contract"]
        if result.returncode or "VALORIA_STANDALONE_CITY_MATRIX_COMPLETE" not in load(log):
            raise ValueError("Actual standalone city matrix incomplete; inspect real player log")
        run.update(city.validate(out/"city-contract","city-contract",source,version))
        folder=out/"city-contract"
        focus_samples={row["state"]:json.loads(load(folder/(row["state"]+".city-focus.json")))
                       for row in run["samples"]}
        run["narrativeQuietTrace"]=narrative_quiet_trace(load(log),focus_samples)
        run["measurementInputs"]["standaloneLauncher"]=manifest["launcherSha256"]
        for row in run["samples"]:
            state=row["state"]
            sample=json.loads(load(out/"city-contract"/(state+".sample.json")))
            if sample["mode"]!=MODE or sample["cameraTarget"]!="":
                raise ValueError("Synthetic or foreign player frame "+state)
            inventory=json.loads(load(out/"city-contract"/(state+".inventory.json")))
            if (inventory["width"],inventory["height"])!=(row["width"],row["height"]) or inventory["assetDatabaseAvailable"] is not False:
                raise ValueError("Wrong actual player inventory provenance "+state)
        manifest["status"]="CAPTURED"
    except Exception as error:
        manifest["error"]=str(error)
        raise
    finally:
        (out/"manifest.json").write_text(json.dumps(manifest,indent=2)+"\n",encoding="utf-8")
    return 0

if __name__=="__main__":
    sys.exit(main())
