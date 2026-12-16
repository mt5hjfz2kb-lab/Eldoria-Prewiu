using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Eldoria.Application;
using Eldoria.Domain;
using Eldoria.LegacyProgression.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace Eldoria.LegacyProgression.Editor
{
    // Native fixture only, isolated from the actual game and online data.
    // Run with an exclusive Unity lease in an exact candidate checkout.
    public static class LegacyProfileNativeProof
    {
        sealed class FixtureGateway : ICommandGateway
        {
            public readonly PlayerState State=new PlayerState{PlayerId="qa-owner",WorldId="qa-world",PlayerName="PR198 QA",BastionLevel=5};
            public PlayerState Snapshot()=>State;
            public bool Advance()=>false;
            public CommandResult Execute(GameCommand command)=>throw new InvalidOperationException("Fixture is read-only");
        }
        [Serializable] sealed class Shot {public string viewport,view,file,sha256;}
        [Serializable] sealed class Report {public string sourceSha,unityVersion;public int firstHits;public bool fixtureOnly=true,production=false,artApproved=false;public Shot[] shots;}
        static void Need(bool ok,string m){if(!ok)throw new InvalidOperationException(m);}
        static string Hash(string path){using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static Button FindButton(GameObject root,string rowName,string label=null)
        {
            return root.GetComponentsInChildren<Button>(false).Single(b=>
                (rowName==null||b.name==rowName)&&(label==null||b.GetComponentsInChildren<Text>(false).Any(t=>t.text==label)));
        }
        static float ClickReal(Button b,Canvas canvas,Camera camera,EventSystem events,Report report)
        {
            Need(b&&b.isActiveAndEnabled&&b.interactable,"Missing actual button");
            Canvas.ForceUpdateCanvases();
            var scroll=b.GetComponentInParent<ScrollRect>();
            var r=(RectTransform)b.transform;
            if(scroll&&scroll.content&&scroll.viewport)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                Canvas.ForceUpdateCanvases();
                var local=scroll.content.InverseTransformPoint(r.TransformPoint(r.rect.center));
                float overflow=scroll.content.rect.height-scroll.viewport.rect.height;
                if(overflow>0)scroll.verticalNormalizedPosition=1-Mathf.Clamp01((scroll.content.rect.yMax-local.y-scroll.viewport.rect.height*.5f)/overflow);
                Canvas.ForceUpdateCanvases();
            }
            var pos=RectTransformUtility.WorldToScreenPoint(camera,r.TransformPoint(r.rect.center));
            var data=new PointerEventData(events){position=pos,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();canvas.GetComponent<GraphicRaycaster>().Raycast(data,hits);
            Need(hits.Count>0&&ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)==b.gameObject,"First UI hit is not "+b.name);
            float scrollBefore=scroll?scroll.verticalNormalizedPosition:1f;
            ExecuteEvents.Execute(b.gameObject,data,ExecuteEvents.pointerClickHandler);
            report.firstHits++;Canvas.ForceUpdateCanvases();
            return scrollBefore;
        }
        static RankingDetailSnapshot Fixture(RankingKind kind,int offset)
        {
            var rows=Enumerable.Range(1,8).Select(i=>new RankingRow(i,new VerifiedScore{PlayerId=i==8?"qa-owner":"qa-"+i,DisplayName="Valoria QA "+i,Score=9000-i*500})).ToArray();
            return new RankingDetailSnapshot(kind,RankingDetailStatus.Ready,"Periodo QA",rows,rows[7]);
        }
        static void Capture(Camera camera,RenderTexture rt,string dir,string viewport,string view,List<Shot> shots)
        {
            Canvas.ForceUpdateCanvases();camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try {
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
                var name=viewport+"-"+view+".png";var path=Path.Combine(dir,name);
                File.WriteAllBytes(path,image.EncodeToPNG());shots.Add(new Shot{viewport=viewport,view=view,file=name,sha256=Hash(path)});
            }finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        public static void Run()
        {
            Need(UnityEngine.Application.isBatchMode,"Run only in an isolated batch checkout");
            Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"GPU-backed evidence required");
            string outDir=Environment.GetEnvironmentVariable("PR198_NATIVE_OUT");
            string sha=Environment.GetEnvironmentVariable("PR198_SOURCE_SHA");
            Need(!string.IsNullOrWhiteSpace(outDir)&&sha!=null&&sha.Length==40,"Exact SHA and output required");
            Directory.CreateDirectory(outDir);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
            Font title=Resources.Load<Font>("VigiliaArt/Fonts/CormorantGaramond-SemiBold"),body=Resources.Load<Font>("VigiliaArt/Fonts/SourceSans3-Regular");
            Need(title&&body,"Production fonts missing");
            var report=new Report{sourceSha=sha,unityVersion=UnityEngine.Application.unityVersion};var shots=new List<Shot>();
            foreach(var dims in new[]{(390,844,"phone"),(320,720,"compact"),(844,390,"landscape"),(900,1600,"large-phone"),(1600,900,"desktop")})
            {
                int w=dims.Item1,h=dims.Item2;string label=dims.Item3;
                var cg=new GameObject("QA-only host",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));cg.layer=5;
                var can=cg.GetComponent<Canvas>();can.renderMode=RenderMode.WorldSpace;
                var rect=(RectTransform)cg.transform;rect.sizeDelta=new Vector2(w,h);rect.position=Vector3.zero;
                var camGo=new GameObject("QA-only camera",typeof(Camera));var camera=camGo.GetComponent<Camera>();camera.orthographic=true;camera.orthographicSize=h/2f;camera.aspect=w/(float)h;camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;can.worldCamera=camera;
                var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);rt.Create();camera.targetTexture=rt;
                var eventGo=new GameObject("QA-only events",typeof(EventSystem));var events=eventGo.GetComponent<EventSystem>();
                try {
                    var gateway=new FixtureGateway();var panel=LegacyProfileViewFactory.Create(rect,gateway,title,body);
                    panel.Open();Canvas.ForceUpdateCanvases();
                    var host=panel.gameObject;
                    // B5 contains all six real sections. Confirm each tab and artwork are live.
                    foreach(ProfileSection s in ProfilePresentation.Sections(LegacyPlayerAdapter.Project(gateway.State)))
                    {
                        ClickReal(FindButton(host,null,ProfilePresentation.Label(s)),can,camera,events,report);
                        Need(host.GetComponentsInChildren<Image>(false).Any(i=>i.sprite==LegacyProfileArt.Get(LegacyProfileArt.SectionIcon(s,null))),"Missing live section emblem");
                        Capture(camera,rt,outDir,label,s.ToString(),shots);
                    }
                    panel.Close();
                    Need(!panel.TryOpenRankings()&&!panel.IsOpen,"B5 must still respect the canonical chapter unlock");
                    gateway.State.ChapterThree.RankUnlocked=true;
                    Need(panel.TryOpenRankings()&&panel.IsOpen,"The ranking entry must land directly on the hub");
                    Need(host.GetComponentsInChildren<Button>(false).Count(b=>b.name.StartsWith("Entry ranking:"))==6,"Direct entry category count");
                    foreach(RankingKind kind in Enum.GetValues(typeof(RankingKind)))
                    {
                        var entry=FindButton(host,"Entry ranking:"+kind);
                        var hub=entry.GetComponentInParent<ScrollRect>();
                        Need(hub,"Rankings hub must scroll in the existing panel");
                        float before=ClickReal(entry,can,camera,events,report);
                        Need(host.GetComponentsInChildren<Text>(false).Any(t=>t.text=="Clasificación no disponible"),"Offline must be honest");
                        Need(!host.GetComponentsInChildren<LegacyProfileRow>(false).Any(r=>r.name.StartsWith("Entry place:")),"Offline contains fake rows");
                        Capture(camera,rt,outDir,label,kind+"-offline",shots);
                        panel.BindRankingPages(Fixture);
                        var podium=host.GetComponentsInChildren<RectTransform>(false).Single(r=>r.name=="Podium");
                        Need(podium.childCount==3,"Real podium grouping");
                        Need(host.GetComponentsInChildren<Text>(false).Any(t=>t.text=="Tu posición"),"Own position missing");
                        Need(host.GetComponentsInChildren<LegacyProfileRow>(false).Count(r=>r.name.StartsWith("Entry place:"))==8,"Fixture row count");
                        Capture(camera,rt,outDir,label,kind+"-fixture",shots);
                        ClickReal(FindButton(host,"Entry back-ranking"),can,camera,events,report);
                        Need(host.GetComponentsInChildren<Button>(false).Count(b=>b.name.StartsWith("Entry ranking:"))==6,"Hub return");
                        Need(Mathf.Abs(hub.verticalNormalizedPosition-before)<=.03f,"Back did not restore the hub scroll for "+kind);
                        panel.BindRankingPages(null);
                    }
                    panel.Close();gateway.State.BastionLevel=1;
                    Need(!panel.TryOpenRankings()&&!panel.IsOpen,"Legacy Bastion gate must also hold");
                    panel.Open();
                    Need(!host.GetComponentsInChildren<Button>(false).Any(b=>b.GetComponentsInChildren<Text>(false).Any(t=>t.text=="Clasificaciones")),"Locked B1 navigation");
                    panel.Close();
                }finally{
                    camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(cg);UnityEngine.Object.DestroyImmediate(eventGo);UnityEngine.Object.DestroyImmediate(camGo);
                }
            }
            report.shots=shots.ToArray();File.WriteAllText(Path.Combine(outDir,"native-fixture-report.json"),JsonUtility.ToJson(report,true));
            Debug.Log("PR198_NATIVE_FIXTURE_PASS shots="+shots.Count+" firstHits="+report.firstHits+"; isolated QA, not live backend or final HUD");
        }
    }
}
