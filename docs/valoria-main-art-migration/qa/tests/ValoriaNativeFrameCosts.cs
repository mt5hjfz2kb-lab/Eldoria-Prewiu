#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Eldoria.BreachWatch;
using Eldoria.Infrastructure;
using Eldoria.ReferenceClean;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Eldoria.MigrationQA
{
    // Editor-only measurement in the already isolated regression checkout.
    [InitializeOnLoad]
    public static class ValoriaNativeFrameCosts
    {
        const string Scene = "Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Valoria_City_World_UI.unity";
        const string Key = "ValoriaMigration.NativeFrameCosts.";
        static string Output => Environment.GetEnvironmentVariable("VALORIA_QA_NATIVE_METRICS");
        static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
        static ValoriaIntegratedWorld host;
        static BreachWatchHud hud;
        static bool started;

        [Serializable] sealed class Frame
        {
            public int unityFrame, targetRenders;
            public double loopIntervalMs, cpuFrameMs = -1, gpuFrameMs = -1, targetCameraGpuMs = -1;
            public long drawCalls, setPass, batches, triangles;
        }
        [Serializable] sealed class Memory
        {
            public long allocated, reserved, managed, graphicsDriver;
        }
        [Serializable] sealed class Sample
        {
            public int cpuCount, ramMB, videoRamMB;
            public string cpu, source, unity, scene, state, device, api, driver, graphicsPipeline;
            public string environment = "Windows Editor Play Mode, canonical production HUD, disposable test clock";
            public int width, height, editorWidth, editorHeight, qualityLevel, vSync, targetFPS;
            public bool frameTimingsEnabled, explicitCameraRender;
            public double enterPlayToReadyMs, navigationToCameraReadyMs;
            public Memory before, after;
            public List<Frame> frames = new List<Frame>(48);
        }

        static ValoriaNativeFrameCosts() { EditorApplication.update += Tick; }
        public static void Run()
        {
            if (string.IsNullOrEmpty(Output) || Directory.Exists(Output)
                || Environment.GetEnvironmentVariable("ELDORIA_NEW_UI_ONLY") != "1"
                || Environment.GetEnvironmentVariable("VALORIA_GAMEPLAY_PROBE") != "1")
                throw new InvalidOperationException("Use a new external output and the disposable production HUD fixture.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            SessionState.SetString(Key + "start", Stopwatch.GetTimestamp().ToString());
            SessionState.SetBool(Key + "active", true);
            EditorApplication.EnterPlaymode();
        }
        static double Elapsed => Now - long.Parse(SessionState.GetString(Key + "start","0")) * 1000.0 / Stopwatch.Frequency;
        static void Stop(Exception error)
        {
            SessionState.EraseBool(Key + "active");
            if (error != null) UnityEngine.Debug.LogException(error);
            else if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VALORIA_QA_PRIVATE_RDC")))
                File.WriteAllText(Path.Combine(Output,"observer-completed.txt"),Environment.GetEnvironmentVariable("GITHUB_SHA"));
            EditorApplication.Exit(error == null ? 0 : 1);
        }
        static void Tick()
        {
            if (!SessionState.GetBool(Key + "active",false)) return;
            try
            {
                if (Elapsed > 600000) throw new TimeoutException("Native frame observation timed out");
                if (!EditorApplication.isPlaying || started) return;
                host = UnityEngine.Object.FindFirstObjectByType<ValoriaIntegratedWorld>();
                if (!host || !host.Ready || !host.City || !host.City.Ready) return;
                started = true;
                host.StartCoroutine(Guard(Observe(Elapsed)));
            }
            catch (Exception e) { Stop(e); }
        }
        // Drive nested iterators synchronously so an exception cannot leave the batch editor hanging.
        static IEnumerator Guard(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            try
            {
                while (stack.Count > 0)
                {
                    object next = null;
                    Exception failure=null;
                    try
                    {
                        var it = stack.Peek();
                        if (!it.MoveNext()) { stack.Pop(); (it as IDisposable)?.Dispose(); continue; }
                        next = it.Current;
                    }
                    catch (Exception e) { failure=e; }
                    if (failure!=null) { Stop(failure); yield break; }
                    if (next is IEnumerator child) stack.Push(child);
                    else yield return next;
                }
                Stop(null);
            }
            finally { while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose(); }
        }
        static IEnumerator Observe(double startupMs)
        {
            var snapshot = host.City.Gateway.Snapshot();
            if (!host.City.Probe || !(host.City.Clock is ValoriaReferenceCleanGameplay.TestClock))
                throw new InvalidOperationException("Disposable save and test clock required");
            snapshot.PlayerName = "Valoria QA";
            snapshot.SawmillLevel = 1;
            foreach (var id in new[]{"start","world","mark"}) if (!snapshot.ChapterProgress.SeenNarrative.Contains(id)) snapshot.ChapterProgress.SeenNarrative.Add(id);
            new FileStateStore(host.City.SaveFile).Save(snapshot);
            host.City.ReloadForProbe();
            hud = BreachWatchHud.Install(host);
            if (!hud || !hud.IndependentCanvas || !hud.ProductionPresentation || !hud.LegacyPresentationHidden)
                throw new InvalidOperationException("Canonical production HUD missing");
            bool gpuCapture = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VALORIA_QA_PRIVATE_RDC"));
            for (int cycle=0; cycle<(gpuCapture?1:3); cycle++)
            {
                foreach (bool world in new[]{false,true})
                {
                    double start = Now;
                    bool changed = world != host.InWorld;
                    if (changed) host.TrySetWorld(world);
                    while (world != host.InWorld || !host.PlayerCamera || !host.PlayerCamera.isActiveAndEnabled) yield return null;
                    double navigationMs = changed ? Now-start : -1;
                    for (int i=0; host.Hud.NarrativeOpen && i<40; i++) { host.Hud.Modal.Extra.onClick.Invoke(); yield return null; }
                    if (host.Hud.NarrativeOpen) throw new InvalidOperationException("Narrative obstructs scene profile");
                    hud.SelectBuilding("");
                    yield return Measure((world ? "world" : "city")+"-"+cycle, startupMs,navigationMs);
                }
            }
        }
        static Memory CurrentMemory() => new Memory {
            allocated=Profiler.GetTotalAllocatedMemoryLong(), reserved=Profiler.GetTotalReservedMemoryLong(),
            managed=GC.GetTotalMemory(false), graphicsDriver=Profiler.GetAllocatedMemoryForGraphicsDriver()
        };
        static long Last(ProfilerRecorder counter) => counter.Valid && counter.Count>0 ? counter.LastValue : -1;
        static IEnumerator Measure(string label, double bootMs, double navigationMs)
        {
            const int w=390,h=844;
            var camera=host.PlayerCamera;
            var previous=camera.targetTexture;
            var aspect=camera.aspect;
            var mask=camera.cullingMask;
            var priorCanvasCamera=hud.NativeCanvas.worldCamera;
            var target=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
            var report=new Sample {source=Environment.GetEnvironmentVariable("GITHUB_SHA"),unity=UnityEngine.Application.unityVersion,
                scene=host.gameObject.scene.path,state=label,width=w,height=h,editorWidth=Screen.width,editorHeight=Screen.height,
                device=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString(),driver=SystemInfo.graphicsDeviceVersion,
                graphicsPipeline=GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.name : "builtin",
                cpu=SystemInfo.processorType,cpuCount=SystemInfo.processorCount,ramMB=SystemInfo.systemMemorySize,videoRamMB=SystemInfo.graphicsMemorySize,
                qualityLevel=QualitySettings.GetQualityLevel(),vSync=QualitySettings.vSyncCount,targetFPS=UnityEngine.Application.targetFrameRate,
                enterPlayToReadyMs=bootMs,navigationToCameraReadyMs=navigationMs,
                frameTimingsEnabled=FrameTimingManager.IsFeatureEnabled()};
            int renders=0;
            var sampler=CustomSampler.Create("Valoria QA camera "+label,true);
            var gpu=sampler.GetRecorder();
            bool gpuEnabled=gpu!=null && gpu.isValid;
            if(gpuEnabled) gpu.enabled=true;
            void Begin(ScriptableRenderContext _,Camera c) { if (c==camera && c.targetTexture==target) sampler.Begin(); }
            void Count(ScriptableRenderContext _,Camera c) { if (c==camera && c.targetTexture==target) {sampler.End(); renders++;} }
            RenderPipelineManager.beginCameraRendering+=Begin;
            RenderPipelineManager.endCameraRendering+=Count;
            try
            {
                camera.targetTexture=target;camera.aspect=(float)w/h;camera.cullingMask|=1<<5;
                hud.NativeCanvas.worldCamera=camera;hud.Reflow(w,h);hud.RenderNow();Canvas.ForceUpdateCanvases();
#if UNITY_EDITOR_WIN
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VALORIA_QA_PRIVATE_RDC")))
                {
                    target.name = "PR201 GPU " + label;
                    for (int i=0; i<12; i++) yield return null;
                    ValoriaGpuCapture.Record(label, camera, target, Output);
                    yield break;
                }
#endif
                using (var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1))
                using (var passes=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count",1))
                using (var batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count",1))
                using (var tris=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1))
                {
                    var timing=new FrameTiming[1];
                    for (int i=0;i<12;i++) yield return null;
                    report.explicitCameraRender=renders==0;
                    // Headless batch may not render the active camera automatically. The fallback uses
                    // the same direct camera and target draw as Main's native screenshot fixture.
                    for (int i=0;i<12;i++) { if (report.explicitCameraRender) camera.Render(); yield return null; }
                    report.before=CurrentMemory();
                    ulong lastTiming=0;
                    double last=Now;
                    for (int i=0;i<48;i++)
                    {
                        int before=renders;
                        if (report.explicitCameraRender) camera.Render();
                        if (report.frameTimingsEnabled) FrameTimingManager.CaptureFrameTimings();
                        yield return null;
                        double now=Now;
                        var frame=new Frame {unityFrame=Time.frameCount,targetRenders=renders-before,
                            loopIntervalMs=now-last,drawCalls=Last(draws),setPass=Last(passes),batches=Last(batches),triangles=Last(tris)};
                        last=now;
                        if (gpuEnabled && gpu.gpuSampleBlockCount>0 && gpu.gpuElapsedNanoseconds>0)
                            frame.targetCameraGpuMs=gpu.gpuElapsedNanoseconds/1000000.0;
                        if (report.frameTimingsEnabled && FrameTimingManager.GetLatestTimings(1,timing)>0 && timing[0].frameStartTimestamp>lastTiming)
                        {
                            lastTiming=timing[0].frameStartTimestamp;
                            if (timing[0].cpuFrameTime>0) frame.cpuFrameMs=timing[0].cpuFrameTime;
                            if (timing[0].gpuFrameTime>0) frame.gpuFrameMs=timing[0].gpuFrameTime;
                        }
                        report.frames.Add(frame);
                    }
                    report.after=CurrentMemory();
                }
                File.WriteAllText(Path.Combine(Output,label+".json"),JsonUtility.ToJson(report,true));
                if (!report.frames.Any(f=>f.targetRenders>0) || !report.frames.Any(f=>f.drawCalls>0))
                    throw new InvalidOperationException("No measured camera renders/draw calls at "+label);
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering-=Begin;
                RenderPipelineManager.endCameraRendering-=Count;
                if(gpuEnabled) gpu.enabled=false;
                hud.NativeCanvas.worldCamera=priorCanvasCamera;camera.targetTexture=previous;camera.aspect=aspect;camera.cullingMask=mask;
                target.Release();UnityEngine.Object.Destroy(target);
            }
        }
    }
}
#endif
