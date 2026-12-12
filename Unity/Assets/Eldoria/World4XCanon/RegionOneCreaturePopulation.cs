using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.Application;
using Eldoria.Domain;
using Eldoria.ReferenceClean;
using UnityEngine;

namespace Eldoria.World4XCanon
{
    // Unity presentation only: original save, combat and timers stay in LocalGateway.
    [DefaultExecutionOrder(1500)]
    public sealed class RegionOneCreaturePopulation : MonoBehaviour
    {
        sealed class Encounter
        {
            public Eldoria.Presentation.WorldHotspot Hotspot;
            public GameObject Near, Far;
            public float NearScale;
            public MeshRenderer Painted;
            public Vector3 NearPickSize,FarPickSize;
            public float PaintScale=-1;
        }
        readonly Dictionary<string,Encounter> instances=new Dictionary<string,Encounter>();
        readonly Dictionary<string,GameObject> prefabs=new Dictionary<string,GameObject>();
        ValoriaIntegratedWorld host;
        ICommandGateway gateway;
        RegionOneResourcePlacement placement;
        float nextSnapshot;
        RegionOneModularArt modularArt;
        MaterialPropertyBlock paintProperties;
        // Input-only geometry from Main's four source GLBs. Far and near use their
        // imported mesh bounds. The near fit uses the convex hull of X/Z vertices,
        // which gives the same projected width as scanning every mesh vertex.
        static readonly Vector2[] BoarHull={
            new Vector2(-0.500419736f,0.001900490f), new Vector2(-0.499866039f,-0.001990034f), new Vector2(-0.497431785f,-0.015081445f),
            new Vector2(-0.494672239f,-0.019967379f), new Vector2(-0.331821710f,-0.141646132f), new Vector2(-0.327047944f,-0.144295961f),
            new Vector2(0.341576725f,-0.164553374f), new Vector2(0.464395076f,-0.080636248f), new Vector2(0.495601952f,-0.023753006f),
            new Vector2(0.497914910f,-0.017875252f), new Vector2(0.498491913f,-0.014248187f), new Vector2(0.499792159f,-0.004538095f),
            new Vector2(0.499739289f,0.008944602f), new Vector2(0.496429026f,0.021894732f), new Vector2(0.465716600f,0.078813009f),
            new Vector2(0.463963062f,0.081476338f), new Vector2(0.462218940f,0.082779802f), new Vector2(0.341991991f,0.164422840f),
            new Vector2(0.340847254f,0.164626583f), new Vector2(-0.324063331f,0.144821391f), new Vector2(-0.328421086f,0.144566551f),
            new Vector2(-0.333292663f,0.141125530f), new Vector2(-0.482696056f,0.029477460f), new Vector2(-0.495032430f,0.020251133f),
            new Vector2(-0.497857183f,0.013006765f),
        };
        static readonly Vector2[] SpawnHull={
            new Vector2(-0.484305441f,-0.115805425f), new Vector2(-0.483676046f,-0.123040907f), new Vector2(-0.475996703f,-0.129218861f),
            new Vector2(-0.000945585f,-0.317341715f), new Vector2(0.037288383f,-0.326455384f), new Vector2(0.373824090f,-0.378557652f),
            new Vector2(0.384669542f,-0.378969043f), new Vector2(0.423866659f,-0.371910125f), new Vector2(0.444412977f,-0.366858155f),
            new Vector2(0.451154888f,-0.359970123f), new Vector2(0.478613943f,-0.307024032f), new Vector2(0.482898474f,-0.288786322f),
            new Vector2(0.500754535f,-0.005630045f), new Vector2(0.485461980f,0.282783210f), new Vector2(0.484113425f,0.300987184f),
            new Vector2(0.481012732f,0.306790739f), new Vector2(0.453978658f,0.349589258f), new Vector2(0.445892751f,0.354987413f),
            new Vector2(0.377883941f,0.376783848f), new Vector2(0.374126583f,0.377674580f), new Vector2(0.036155723f,0.319498539f),
            new Vector2(-0.008893657f,0.308709562f), new Vector2(-0.483844846f,-0.103058994f),
        };
        static float Heading(string id)
        {
            float heading=0f;
            foreach(char c in id)heading=(heading*31+c)%360;
            return heading;
        }
        static Vector3 RotatedSize(Vector3 size,float cosine,float sine)
        {
            float c=Mathf.Abs(cosine),s=Mathf.Abs(sine);
            return new Vector3(c*size.x+s*size.z,size.y,s*size.x+c*size.z);
        }
        static void SetPickGeometry(Encounter entity,string kind,string id,float width)
        {
            bool boar=kind=="boar";
            float angle=Heading(id)*Mathf.Deg2Rad;
            float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
            float min=float.PositiveInfinity,max=float.NegativeInfinity;
            foreach(var p in boar?BoarHull:SpawnHull){
                // glTF's X axis is mirrored in Unity.
                float x=-c*p.x+s*p.y;
                min=Mathf.Min(x,min);max=Mathf.Max(x,max);
            }
            entity.NearScale=width/(max-min);
            entity.NearPickSize=RotatedSize(boar?new Vector3(1.000211895f,0.573465168f,0.329179958f):new Vector3(0.985059977f,0.784286946f,0.756643623f),c,s);
            entity.FarPickSize=RotatedSize(boar?new Vector3(1.001927674f,0.571737021f,0.321106344f):new Vector3(0.992355943f,0.779932797f,0.751768440f),c,s);
        }
        public static void Install(Transform parent,ValoriaIntegratedWorld host,RegionOneResourcePlacement placement)
        {
            var modular=parent.GetComponentInChildren<RegionOneModularArt>();
            // An illustrated encounter does not require two hidden Tripo
            // render LODs, two sets of mesh bounds, or their source prefabs.
            // Combat, respawn, target ID and collider remain authoritative.
            var boarNear=modular?null:Resources.Load<GameObject>("World4X/Creatures/RockBoarNear");
            var boarFar=modular?null:Resources.Load<GameObject>("World4X/Creatures/RockBoarFar");
            var spawnNear=modular?null:Resources.Load<GameObject>("World4X/Creatures/SpawnlingNear");
            var spawnFar=modular?null:Resources.Load<GameObject>("World4X/Creatures/SpawnlingFar");
            if(!modular&&(!boarNear||!boarFar||!spawnNear||!spawnFar))
            {
                Debug.LogWarning("REGION1_TRIPO_CREATURE_SOURCES_UNAVAILABLE: no fake encounters instantiated");
                return;
            }
            var service=parent.gameObject.AddComponent<RegionOneCreaturePopulation>();
            service.modularArt=modular;
            service.paintProperties=new MaterialPropertyBlock();
            service.host=host;
            service.placement=placement;
            service.prefabs["boar:near"]=boarNear;
            service.prefabs["boar:far"]=boarFar;
            service.prefabs["spawnling:near"]=spawnNear;
            service.prefabs["spawnling:far"]=spawnFar;
            if(host.City.Gateway is LocalGateway local&&local.Snapshot().WorldId=="world-local")
            {
                local.ConfigureLocalCreatureRespawn(placement,RenewablePopulationPolicy.Delay);
                local.EnsureLocalCreaturePopulation(18,18);
            }
            service.RefreshNow();
        }
        public void RefreshNow(){nextSnapshot=0;Synchronize();}
        void LateUpdate()
        {
            if(Time.unscaledTime<nextSnapshot)return;
            nextSnapshot=Time.unscaledTime+.25f;
            Synchronize();
        }
        void Synchronize()
        {
            if(!host||!host.Ready||host.City?.Gateway==null)return;
            if(!ReferenceEquals(gateway,host.City.Gateway))
            {
                gateway=host.City.Gateway;
                if(gateway is LocalGateway local&&local.Snapshot().WorldId=="world-local")
                {
                    // Reload replaces the gateway, including its runtime services.
                    // Reattach the same terrain authority before restoring population.
                    local.ConfigureLocalCreatureRespawn(placement,RenewablePopulationPolicy.Delay);
                    local.EnsureLocalCreaturePopulation(18,18);
                }
            }
            var state=gateway.Snapshot();
            float zoom=host.WorldCamera.orthographicSize;
            bool panorama=RegionOneResourcePlacement.IsPanoramic(zoom,host.WorldNavigation.globalZoom);
            bool near=zoom<110;
            foreach(var creature in state.WorldCreatureLocations)
            {
                if(creature.Generation<1)continue;
                if(!instances.TryGetValue(creature.TargetId,out var entity))
                {
                    var go=new GameObject("Region1 logical creature "+creature.TargetId);
                    go.transform.SetParent(host.WorldRoot.transform,true);
                    go.layer=8;
                    var hot=go.AddComponent<Eldoria.Presentation.WorldHotspot>();
                    hot.Id=creature.TargetId;
                    var collider=go.AddComponent<BoxCollider>();
                    collider.isTrigger=true;collider.center=new Vector3(0,5,0);
                    collider.size=new Vector3(12,10,12);
                    if(modularArt){
                        float width=RegionOneReferenceNodes.BastionOneVisualWidth*
                            (creature.CreatureKind=="boar"?.45f:.55f);
                        entity=new Encounter{Hotspot=hot,NearScale=1f};
                        entity.Painted=modularArt.Place(go.transform,
                            creature.CreatureKind=="boar"?"Boar":"Spawn",width,go.transform.position);
                        SetPickGeometry(entity,creature.CreatureKind,creature.TargetId,width);
                    }else{
                        var close=MakeModel(creature.CreatureKind,"near",go.transform,creature.TargetId);
                        var far=MakeModel(creature.CreatureKind,"far",go.transform,creature.TargetId);
                        float nearScale=RegionOneResourceModels.FitNearWidth(close,
                            RegionOneReferenceNodes.BastionOneVisualWidth*(creature.CreatureKind=="boar"?.45f:.55f));
                        entity=new Encounter{Hotspot=hot,Near=close,Far=far,NearScale=nearScale};
                    }
                    instances.Add(creature.TargetId,entity);
                }
                entity.Hotspot.transform.position=new Vector3(creature.X,creature.Y,creature.Z);
                if(modularArt){
                    // Sprite, underlying picking collider and world population
                    // are ONE canonical encounter; no old 3D actor is spawned.
                    float width=RegionOneReferenceNodes.BastionOneVisualWidth*
                        (creature.CreatureKind=="boar"?.45f:.55f);
                    float scale=near?1f:Mathf.Lerp(1f,1.95f,Mathf.InverseLerp(110f,280f,zoom))
                        *Mathf.Max(1f,zoom/280f)*Mathf.Lerp(1f,.70f,Mathf.InverseLerp(280f,860f,zoom));
                    scale*=Mathf.Lerp(1f,.65f,Mathf.InverseLerp(115f,760f,zoom));
                    bool visible=creature.Alive&&!panorama;
                    var position=entity.Hotspot.transform.position;
                    float ground=host.WorldHome.y+RegionOneBlenderLandscape.Height(
                        position.x-host.WorldHome.x,position.z-host.WorldHome.z);
                    var click=(BoxCollider)entity.Hotspot.GetComponent<Collider>();
                    click.enabled=visible;
                    float pickPresence=Mathf.Lerp(2f,3.4f,Mathf.InverseLerp(36f,280f,zoom));
                    float modelScale=(creature.CreatureKind=="boar"?7.5f:7.2f)*pickPresence;
                    Vector3 size=near
                        ? entity.NearPickSize*Mathf.Lerp(entity.NearScale,modelScale,
                            Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(64f,110f,zoom)))
                        : entity.FarPickSize*(modelScale*Mathf.Max(1f,zoom/280f));
                    click.center=Vector3.up*(ground-position.y+size.y*.5f);
                    click.size=Vector3.Max(size,new Vector3(12,10,12));
                    position.y=ground+.08f;
                    entity.Painted.transform.position=position;
                    entity.Painted.enabled=visible;
                    if(Mathf.Abs(scale-entity.PaintScale)>.0001f){
                        entity.PaintScale=scale;
                        paintProperties.SetFloat("_BillboardScale",scale);
                        entity.Painted.SetPropertyBlock(paintProperties);
                        entity.Painted.localBounds=new Bounds(
                            Vector3.up*width*scale*.5f,Vector3.one*width*scale*2f);
                    }
                    continue;
                }
                // Only the non-modular legacy baseline creates two 3D LODs.
                float presence=Mathf.Lerp(2f,3.4f,Mathf.InverseLerp(36f,280f,zoom));
                // Portrait's regional camera frames the same world with a larger
                // orthographic size. Preserve a target's share of viewport height
                // beyond the landscape reference, independently of device pixels.
                if(!near)presence*=Mathf.Max(1f,zoom/280f);
                float baseScale=creature.CreatureKind=="boar"?7.5f:7.2f;
                float closePresence=Mathf.Lerp(entity.NearScale/baseScale,presence,
                    Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(64f,110f,zoom)));
                FitModel(entity.Near,creature.CreatureKind,closePresence,entity.Hotspot.transform);
                FitModel(entity.Far,creature.CreatureKind,presence,entity.Hotspot.transform);
                var shown=near?entity.Near:entity.Far;
                var visibleBounds=shown.GetComponentsInChildren<Renderer>(true);
                if(visibleBounds.Length>0)
                {
                    var bounds=visibleBounds[0].bounds;
                    foreach(var renderer in visibleBounds)bounds.Encapsulate(renderer.bounds);
                    var pick=(BoxCollider)entity.Hotspot.GetComponent<Collider>();
                    pick.center=bounds.center-entity.Hotspot.transform.position;
                    pick.size=Vector3.Max(bounds.size,new Vector3(12,10,12));
                }
                var alive=creature.Alive;
                entity.Hotspot.GetComponent<Collider>().enabled=alive&&!panorama;
                // Hide visual, impostor and shadows in panorama without removing state.
                SetVisible(entity.Near,alive&&!panorama&&near);
                SetVisible(entity.Far,alive&&!panorama&&!near);
                if(entity.Painted){
                    var foot=entity.Hotspot.transform.position;
                    foot.y=host.WorldHome.y+RegionOneBlenderLandscape.Height(foot.x-host.WorldHome.x,foot.z-host.WorldHome.z)+.08f;
                    entity.Painted.transform.position=foot;
                    entity.Painted.enabled=alive&&!panorama;
                    float scale=(near?closePresence:presence)*baseScale/entity.NearScale;
                    scale*=Mathf.Lerp(1f,.71f,Mathf.InverseLerp(280f,860f,zoom));
                    if(Mathf.Abs(scale-entity.PaintScale)>.0001f){
                        entity.PaintScale=scale;
                        paintProperties.SetFloat("_BillboardScale",scale);
                        entity.Painted.SetPropertyBlock(paintProperties);
                        var bounds=entity.Painted.GetComponent<MeshFilter>().sharedMesh.bounds;
                        bounds.size*=scale;
                        entity.Painted.localBounds=bounds;
                    }
                }
            }
        }
        GameObject MakeModel(string kind,string lod,Transform parent,string id)
        {
            var go=Instantiate(prefabs[kind+":"+lod],parent);
            go.name="Original Tripo "+kind+" "+lod+" "+id;
            go.transform.localPosition=Vector3.zero;
            float heading=Heading(id);
            go.transform.localRotation=Quaternion.Euler(0,heading,0);
            go.transform.localScale=Vector3.one*(kind=="boar"?7.5f:7.2f);
            foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=29;
            // The strategic mesh uses the world's bounded ambient term, retaining
            // its original albedo. Imported PBR variants fell to black silhouettes
            // under the regional orthographic shadow cascade. Near PBR is intact.
            if(lod=="far"){
                var look=host.WorldRoot.GetComponentInChildren<RegionOneLookDevelopment>(true);
                if(look && !modularArt)look.ApplyMaterials(go);
            }
            var renderers=go.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length>0)
            {
                float bottom=renderers.Min(x=>x.bounds.min.y);
                go.transform.position+=Vector3.up*(parent.position.y-bottom);
            }
            go.SetActive(false);
            return go;
        }
        void FitModel(GameObject model,string kind,float presence,Transform anchor)
        {
            model.transform.localScale=Vector3.one*(kind=="boar"?7.5f:7.2f)*presence;
            var ground=anchor.position;
            ground.y=host.WorldHome.y+RegionOneBlenderLandscape.Height(
                ground.x-host.WorldHome.x,ground.z-host.WorldHome.z);
            model.transform.position=ground;
            var renderers=model.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length>0)
            {
                // Near and far Tripo meshes have different local origins. Align
                // their rendered ground footprints to the SAME saved hotspot,
                // rather than exchanging two shifted pivots as zoom crosses 110.
                var bounds=renderers[0].bounds;
                for(int i=1;i<renderers.Length;i++)bounds.Encapsulate(renderers[i].bounds);
                model.transform.position+=new Vector3(
                    ground.x-bounds.center.x,
                    ground.y-bounds.min.y,
                    ground.z-bounds.center.z);
            }
        }
        static void SetVisible(GameObject model,bool value)
        {
            if(model&&model.activeSelf!=value)model.SetActive(value);
        }
    }
}

