// Editor-only observer copied to an isolated QA checkout for both compared revisions.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Eldoria.BreachWatch;
using Eldoria.ReferenceClean;
using Eldoria.UI.RoyalGold.V2;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

[InitializeOnLoad]
public static class CityPortraitEvidence {
    [Serializable] class Row {
        public string sha,kind,selection,key,model,sample,framePng,scene;
        public int frame,bastion,width,height,mask,sawmill,barracks,granary,stoneworks;
        public bool visible,targetActive,raycastTarget,orthographic;
        public Rect uv,rect;
        public Vector3[] corners;
        public Matrix4x4 view,projection;
    }

    static readonly Dictionary<int,Row> observed=new Dictionary<int,Row>();
    static readonly HashSet<string> seen=new HashSet<string>();
    static readonly string folder=Environment.GetEnvironmentVariable("VALORIA_PORTRAIT_EVIDENCE");
    static double next;
    static CityPortraitEvidence(){
        if(string.IsNullOrEmpty(folder))return;
        Directory.CreateDirectory(folder);
        RenderPipelineManager.beginCameraRendering+=CameraOpened;
        EditorApplication.update+=Sample;
    }

    static void CameraOpened(ScriptableRenderContext ctx,Camera c) {
        if(!Application.isPlaying||!c.targetTexture||
           (c.name!="Vigilia / independent portrait camera"&&c.name!="One-shot building camera"))return;
        observed[c.targetTexture.GetInstanceID()]=new Row{
            view=c.worldToCameraMatrix,projection=c.projectionMatrix,mask=c.cullingMask,orthographic=c.orthographic,
            width=c.targetTexture.width,height=c.targetTexture.height
        };
    }

    static T Field<T>(Component x,string name) where T:class {
        if(!x)return null;
        var member=x.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
        return member==null?null:member.GetValue(x) as T;
    }

    static void Sample() {
        if(!Application.isPlaying||EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+.1;
        var host=UnityEngine.Object.FindFirstObjectByType<ValoriaIntegratedWorld>();
        if(!host || !host.Ready || !host.City || host.City.Gateway==null)return;
        foreach(var p in UnityEngine.Object.FindObjectsByType<BreachWatchBuildingPortrait>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            Record(host,p,"vigilia",Field<string>(p.GetComponent<BreachWatchHud>(),"selected"));
        foreach(var p in UnityEngine.Object.FindObjectsByType<RoyalGoldV3BuildingPreview>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            Record(host,p,"royal",Field<string>(p,"lastKey"));
    }

    static void Record(ValoriaIntegratedWorld host,Component presenter,string kind,string selection) {
        if(string.IsNullOrEmpty(selection))return;
        var image=Field<RawImage>(presenter,"image");
        if(!image)return;
        var tex=image.texture as RenderTexture;
        bool visible=image.isActiveAndEnabled && tex;
        var state=host.City.Gateway.Snapshot(); var key=Field<string>(presenter,"lastKey")??"";
        string sample=Environment.GetEnvironmentVariable("VALORIA_PORTRAIT_SAMPLE")??"play";
        string id=string.Join("-",sample,kind,selection,key,state.BastionLevel,state.SawmillLevel,state.BarracksLevel,state.ChapterThree.GranaryLevel,state.ChapterThree.StoneworksLevel,visible);
        if(seen.Contains(id))return;
        var row=new Row();
        if(visible) {
            if(!observed.TryGetValue(tex.GetInstanceID(),out var camera))return;
            row.view=camera.view;row.projection=camera.projection;row.mask=camera.mask;row.orthographic=camera.orthographic;
            row.width=camera.width;row.height=camera.height;
        }
        string name=string.Concat(id.Select(c=>char.IsLetterOrDigit(c)||c=='-'?c:'_'));
        row.sha=Environment.GetEnvironmentVariable("VALORIA_PORTRAIT_SHA");
        row.kind=kind;row.selection=selection;row.key=key;row.sample=sample;row.scene=host.gameObject.scene.path;
        row.frame=Time.frameCount;row.bastion=state.BastionLevel;row.sawmill=state.SawmillLevel;row.barracks=state.BarracksLevel;
        row.granary=state.ChapterThree.GranaryLevel;row.stoneworks=state.ChapterThree.StoneworksLevel;
        row.visible=visible;row.targetActive=image.gameObject.activeInHierarchy;row.raycastTarget=image.raycastTarget;
        row.rect=image.rectTransform.rect;row.corners=new Vector3[4];image.rectTransform.GetWorldCorners(row.corners);
        row.uv=image.uvRect;var model=Field<GameObject>(presenter,"lastModel");row.model=model?model.name:"";
        if(visible) {
            var old=RenderTexture.active;var tex2=new Texture2D(tex.width,tex.height,TextureFormat.RGBA32,false);
            try {
                RenderTexture.active=tex;tex2.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);tex2.Apply();
                row.framePng=name+".png";
                File.WriteAllBytes(Path.Combine(folder,row.framePng),tex2.EncodeToPNG());
            }finally{RenderTexture.active=old;UnityEngine.Object.Destroy(tex2);}
        }
        File.WriteAllText(Path.Combine(folder,name+".json"),JsonUtility.ToJson(row,true));
        seen.Add(id);
    }
}
