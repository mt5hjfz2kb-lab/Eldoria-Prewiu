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
        public bool presenterPresent,imagePresent,visible,targetActive,raycastTarget,orthographic;
        public Rect uv,rect;
        public Vector3[] corners;
        public Matrix4x4 view,projection;
    }

    static readonly Dictionary<int,Row> observed=new Dictionary<int,Row>();
    static readonly HashSet<string> seen=new HashSet<string>();
    static string folder,sample;

    static CityPortraitEvidence(){
        if(Environment.GetEnvironmentVariable("VALORIA_MIGRATION_SUITE")!="city-contract")return;
        RenderPipelineManager.beginCameraRendering+=CameraOpened;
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

    public static void CaptureFrame(ValoriaIntegratedWorld host,string directory,string state) {
        if(!Application.isPlaying || !host || !host.Ready || host.City.Gateway==null)
            throw new InvalidOperationException("City portrait capture requires a live Main host");
        sample=state;folder=Path.Combine(directory,"portraits");Directory.CreateDirectory(folder);
        void Observe<T>(string kind) where T: Component {
            var live=UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Where(component=>component.gameObject.scene==host.gameObject.scene).ToArray();
            if(live.Length>1)throw new InvalidOperationException("Duplicate portrait presenter: "+kind);
            Record(host,live.FirstOrDefault(),kind,host.Selected??"");
        }
        WritePicks(host,directory,state);
        Observe<BreachWatchBuildingPortrait>("vigilia");
        Observe<RoyalGoldV3BuildingPreview>("royal");
    }

    [Serializable] sealed class Hit {
        public string source,id;
        public Vector2 pixel;
        public Vector3 origin,direction;
        public bool inside;
    }
    [Serializable] sealed class PickFrame {
        public string sourceCommit,sample,scene,camera;
        public int width,height,frame;
        public List<Hit> rays=new List<Hit>();
    }
    static void WritePicks(ValoriaIntegratedWorld host,string directory,string state) {
        var camera=host.PlayerCamera;
        if(!camera || !camera.targetTexture)throw new InvalidOperationException("No live city render target");
        var data=new PickFrame { sourceCommit=Environment.GetEnvironmentVariable("ELDORIA_QA_SOURCE_SHA"),
            sample=state,scene=host.gameObject.scene.path,camera=camera.name,frame=Time.frameCount,
            width=camera.targetTexture.width,height=camera.targetTexture.height };
        void At(string source,Vector2 pixel,bool front) {
            var ray=camera.ScreenPointToRay(pixel);
            bool inside=front && camera.pixelRect.Contains(pixel);
            var picked=inside?host.Pick(pixel):null;
            data.rays.Add(new Hit{source=source,pixel=pixel,origin=ray.origin,direction=ray.direction,
                inside=inside,id=picked?picked.Id:""});
        }
        for(int y=0;y<17;y++)for(int x=0;x<13;x++)
            At("grid-"+x+"-"+y,new Vector2((x+.5f)*data.width/13,(y+.5f)*data.height/17),true);
        foreach(var id in new[]{"bastion","sawmill","barracks","granary","stoneworks"}) {
            var spot=host.FindTarget(id);
            if(!spot)continue;
            var point=camera.WorldToScreenPoint(spot.transform.position);
            At(id+"-pivot",point,point.z>=camera.nearClipPlane);
            var cols=spot.GetComponents<Collider>();
            for(int n=0;n<cols.Length;n++){
                if(!cols[n].enabled || !cols[n].gameObject.activeInHierarchy)continue;
                var bounds=cols[n].bounds;
                var screen=camera.WorldToScreenPoint(bounds.center);
                At(id+"-collider-"+n+"-center",screen,screen.z>=camera.nearClipPlane);
                for(int k=0;k<8;k++){
                    var p=camera.WorldToScreenPoint(bounds.center+Vector3.Scale(bounds.extents,
                        new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));
                    At(id+"-collider-"+n+"-"+k,p,p.z>=camera.nearClipPlane);
                }
            }
        }
        var path=Path.Combine(directory,state+".picks.json");
        using(var stream=new FileStream(path,FileMode.CreateNew))
        using(var writer=new StreamWriter(stream))writer.Write(JsonUtility.ToJson(data,true));
    }

    static bool Visible(RawImage image) {
        if(!image || !image.isActiveAndEnabled || !image.texture ||
            image.GetComponentsInParent<Canvas>().Any(canvas=>!canvas.enabled))return false;
        foreach(var group in image.GetComponentsInParent<CanvasGroup>()){
            if(group.alpha<=0f)return false;
            if(group.ignoreParentGroups)break;
        }
        return true;
    }

    static void Record(ValoriaIntegratedWorld host,Component presenter,string kind,string selection) {
        var image=Field<RawImage>(presenter,"image");
        var tex=image?image.texture as RenderTexture:null;
        bool visible=Visible(image) && tex;
        var state=host.City.Gateway.Snapshot(); var key=Field<string>(presenter,"lastKey")??"";
        string id=string.Join("-",sample,kind,selection,key,state.BastionLevel,state.SawmillLevel,state.BarracksLevel,state.ChapterThree.GranaryLevel,state.ChapterThree.StoneworksLevel,visible);
        if(seen.Contains(id))throw new InvalidOperationException("Duplicate portrait observation "+id);
        var row=new Row();
        if(visible) {
            if(!observed.TryGetValue(tex.GetInstanceID(),out var camera))throw new InvalidOperationException("Visible portrait with no observed real camera "+id);
            row.view=camera.view;row.projection=camera.projection;row.mask=camera.mask;row.orthographic=camera.orthographic;
            row.width=camera.width;row.height=camera.height;
        }
        string name=sample+"-"+kind;
        row.sha=Environment.GetEnvironmentVariable("ELDORIA_QA_SOURCE_SHA");
        row.kind=kind;row.selection=selection;row.key=key;row.sample=sample;row.scene=host.gameObject.scene.path;
        row.frame=Time.frameCount;row.bastion=state.BastionLevel;row.sawmill=state.SawmillLevel;row.barracks=state.BarracksLevel;
        row.granary=state.ChapterThree.GranaryLevel;row.stoneworks=state.ChapterThree.StoneworksLevel;
        row.presenterPresent=presenter;row.imagePresent=image;row.visible=visible;row.targetActive=image && image.gameObject.activeInHierarchy;row.raycastTarget=image && image.raycastTarget;
        row.corners=Array.Empty<Vector3>();
        if(image){row.rect=image.rectTransform.rect;row.corners=new Vector3[4];image.rectTransform.GetWorldCorners(row.corners);row.uv=image.uvRect;}
        var model=Field<GameObject>(presenter,"lastModel");row.model=model?model.name:"";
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
