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
        // Use the same Unity bounds and scale operations as Main. The four
        // measuring models are shared across encounters, always inactive and
        // separate from the live target, which only contains the painting.
        readonly Dictionary<string,GameObject> measures=new Dictionary<string,GameObject>();
        Transform measureRoot;
        GameObject Measure(string kind,string lod,Transform anchor,string id)
        {
            if(!measureRoot){
                measureRoot=new GameObject("Inactive encounter measurements").transform;
                measureRoot.gameObject.SetActive(false);
                measureRoot.SetParent(host.WorldRoot.transform,true);
            }
            measureRoot.position=anchor.position;
            string key=kind+":"+lod;
            if(!measures.TryGetValue(key,out var model)){
                model=MakeModel(kind,lod,measureRoot,id);
                foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                    renderer.forceRenderingOff=true;
                measures.Add(key,model);
            }
            model.transform.localRotation=Quaternion.Euler(0,Heading(id),0);
            model.transform.localScale=Vector3.one*(kind=="boar"?7.5f:7.2f);
            model.transform.localPosition=Vector3.zero;
            return model;
        }
        static float Heading(string id)
        {
            float heading=0f;
            foreach(char c in id)heading=(heading*31+c)%360;
            return heading;
        }
        public static void Install(Transform parent,ValoriaIntegratedWorld host,RegionOneResourcePlacement placement)
        {
            var modular=parent.GetComponentInChildren<RegionOneModularArt>();
            var boarNear=Resources.Load<GameObject>("World4X/Creatures/RockBoarNear");
            var boarFar=Resources.Load<GameObject>("World4X/Creatures/RockBoarFar");
            var spawnNear=Resources.Load<GameObject>("World4X/Creatures/SpawnlingNear");
            var spawnFar=Resources.Load<GameObject>("World4X/Creatures/SpawnlingFar");
            if(!boarNear||!boarFar||!spawnNear||!spawnFar)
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
                        var measure=Measure(creature.CreatureKind,"near",go.transform,creature.TargetId);
                        entity.NearScale=RegionOneResourceModels.FitNearWidth(measure,width);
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
                    var anchor=entity.Hotspot.transform;
                    var kind=creature.CreatureKind;
                    SyncPick(entity,kind,zoom,near,
                        Measure(kind,"near",anchor,creature.TargetId),
                        Measure(kind,"far",anchor,creature.TargetId));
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
                SyncPick(entity,creature.CreatureKind,zoom,near,entity.Near,entity.Far);
                var alive=creature.Alive;
                entity.Hotspot.GetComponent<Collider>().enabled=alive&&!panorama;
                // Hide visual, impostor and shadows in panorama without removing state.
                SetVisible(entity.Near,alive&&!panorama&&near);
                SetVisible(entity.Far,alive&&!panorama&&!near);
            }
        }
        void SyncPick(Encounter entity,string kind,float zoom,bool near,GameObject close,GameObject far)
        {
            float presence=Mathf.Lerp(2f,3.4f,Mathf.InverseLerp(36f,280f,zoom));
            // Portrait's regional camera frames the same world with a larger
            // orthographic size. Preserve a target's share of viewport height
            // beyond the landscape reference, independently of device pixels.
            if(!near)presence*=Mathf.Max(1f,zoom/280f);
            float baseScale=kind=="boar"?7.5f:7.2f;
            float closePresence=Mathf.Lerp(entity.NearScale/baseScale,presence,
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(64f,110f,zoom)));
            FitModel(close,kind,closePresence,entity.Hotspot.transform);
            FitModel(far,kind,presence,entity.Hotspot.transform);
            var shown=near?close:far;
            var visibleBounds=shown.GetComponentsInChildren<Renderer>(true);
            if(visibleBounds.Length>0)
            {
                var bounds=visibleBounds[0].bounds;
                foreach(var renderer in visibleBounds)bounds.Encapsulate(renderer.bounds);
                var pick=(BoxCollider)entity.Hotspot.GetComponent<Collider>();
                pick.center=bounds.center-entity.Hotspot.transform.position;
                pick.size=Vector3.Max(bounds.size,new Vector3(12,10,12));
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

