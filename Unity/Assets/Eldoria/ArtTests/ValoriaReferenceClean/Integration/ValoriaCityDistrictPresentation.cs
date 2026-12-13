using System;
using Eldoria.Domain;
using Eldoria.Experimentos.ValoriaModular25D;
using UnityEngine;

namespace Eldoria.ReferenceClean
{
    // One decorative layer on the real city. Building state, taps, camera and save
    // ownership stay on the original five parcels.
    internal sealed class ValoriaCityDistrictPresentation : MonoBehaviour
    {
        ValoriaUrbanPlan plan = ValoriaUrbanPlan.City;
        readonly Vector3[] destination = new Vector3[5];
        ValoriaUrbanPlan.Parcel[] plots;
        ValoriaUrbanPlan.Prop[] planProps;
        SpriteRenderer[] props;
        ValoriaCityWorkers workers;
        Modular25DLandscape roads;
        Camera cityCamera;
        Terrain terrain;
        float metres;
        ValoriaCityProjection projection;
        Material previousTerrain, districtMaterial;
        Quaternion facing;
        int previousTier, previousYards = -1;

        public void Initialize(ValoriaIntegratedWorld host)
        {
            cityCamera = host.City.PlayerCamera;
            terrain = host.City.Controls.GetComponentInChildren<Terrain>(true);
            if (!terrain) terrain = Terrain.activeTerrain;
            facing = cityCamera.transform.rotation;
            plots = new[] {plan.Keep,plan.Mill,plan.Barracks,plan.Granary,plan.Quarry};
            for (int i = 0; i < plots.Length; i++)
            {
                var target = host.FindTarget(plots[i].Id);
                if (target)
                {
                    var collider = target.GetComponent<BoxCollider>();
                    if (!collider) throw new InvalidOperationException("Missing parcel BoxCollider " + plots[i].Id);
                    var center = collider.transform.TransformPoint(collider.center);
                    // Inactive plots report empty Collider.bounds. Transform the
                    // serialized local box instead, including its world rotation.
                    var half = collider.size * .5f;
                    var frame = collider.transform;
                    float depth = Mathf.Abs(frame.TransformVector(Vector3.right * half.x).z)
                                + Mathf.Abs(frame.TransformVector(Vector3.up * half.y).z)
                                + Mathf.Abs(frame.TransformVector(Vector3.forward * half.z).z);
                    destination[i] = new Vector3(center.x, 0, center.z - depth);
                }
                else if (plots[i] == plan.Quarry)
                {
                    // Main instantiates the quarry hotspot when V opens.
                    destination[i] = BastionIVVWorldPresentation.StoneworksEntrance;
                }
                else throw new InvalidOperationException("Missing city parcel " + plots[i].Id);
            }
            metres = (destination[2].x - destination[1].x) / (plan.Barracks.Door.x - plan.Mill.Door.x);
            if (metres <= 0) throw new InvalidOperationException("City district orientation changed");
            var sourceDoors = Array.ConvertAll(plots, parcel => parcel.Door);
            var mainDoors = Array.ConvertAll(destination, p => new Vector2(p.x, p.z));
            projection = new ValoriaCityProjection(sourceDoors, mainDoors);
            // Main's granary and quarry occupy the opposite sides of the lower
            // town. Move their entrances in the plan itself so each yard, street
            // and pedestrian route follows its real lot without warping the meadow.
            plan = new ValoriaUrbanPlan(true,projection.Unmap(mainDoors[3]),projection.Unmap(mainDoors[4]));
            sourceDoors[3] = plan.Granary.Door;
            sourceDoors[4] = plan.Quarry.Door;
            for (int i = 0; i < plots.Length; i++)
                if (Vector2.Distance(projection.Map(sourceDoors[i]), mainDoors[i]) > .002f)
                    throw new InvalidOperationException("Painted street misses Main parcel " + plots[i].Id);
            InstallDistrictGround();
            planProps = plan.Environment;
            props = new SpriteRenderer[planProps.Length];
            roads = gameObject.AddComponent<Modular25DLandscape>();
            roads.Build(plan, Ground);
            var axial = GameObject.Find("Axial_Paving");
            if (axial && axial.TryGetComponent<MeshRenderer>(out var bridgeApproach))
                roads.JoinBridgeApproach(bridgeApproach);
            workers = gameObject.AddComponent<ValoriaCityWorkers>();
            workers.Initialize(plan, Ground, cityCamera, metres);
            Apply(host.City.Gateway.Snapshot());
        }

        Vector3 Ground(Vector2 point)
        {
            Vector2 mapped = projection.Map(point);
            return Surface(new Vector3(mapped.x, 0, mapped.y));
        }

        void InstallDistrictGround()
        {
            if (!terrain || terrain.drawInstanced) throw new InvalidOperationException("City paint requires Main's authored non-instanced terrain");
            previousTerrain=terrain.materialTemplate;
            districtMaterial=new Material(Resources.Load<Material>("ValoriaCityDistricts/DistrictSurface"));
            projection.BindInverse(districtMaterial, cityCamera.transform.right, cityCamera.transform.up);
            districtMaterial.SetVector("_Forecourt",new Vector4(plan.CourtCenter.x,plan.CourtCenter.y,
                plan.CourtRadii.x,plan.CourtRadii.y));
            districtMaterial.SetVector("_CivicAxis",new Vector4(plan.Keep.Door.x,plan.Keep.Door.y,plan.Junction.x,plan.Junction.y));
            districtMaterial.SetVector("_WorkLane",new Vector4(plan.Mill.Foot.x,plan.Mill.Foot.y,plan.Freight.x,plan.Freight.y));
            districtMaterial.SetTexture("_Slate",Resources.Load<Texture2D>("World4X/ValoriaRegionSlate"));
            districtMaterial.SetVector("_UpperBlock",new Vector4(plan.UpperRow.x,plan.UpperRow.y,plan.UpperCourt.x,plan.UpperCourt.y));
            districtMaterial.SetVector("_LowerBlock",new Vector4(plan.WorkshopRow.x,plan.WorkshopRow.y,plan.MarketRow.x,plan.MarketRow.y));
            var westDoors=plan.WestFront;
            var eastDoors=plan.EastFront;
            districtMaterial.SetVector("_WestSills",new Vector4(westDoors.x-.20f,westDoors.y-.24f,westDoors.x+1.06f,westDoors.y+.94f));
            districtMaterial.SetVector("_EastSills",new Vector4(eastDoors.x-1.10f,eastDoors.y+.65f,eastDoors.x+.17f,eastDoors.y-.30f));
            var east=plan.Growth[1];
            var west=plan.Growth[0];
            districtMaterial.SetVector("_Orchard",new Vector4(plan.OrchardBoundary.x,plan.OrchardBoundary.y,east.center.x,east.center.y));
            districtMaterial.SetVector("_QuarryMeadow",new Vector4(west.center.x,west.center.y,west.width*.62f,west.height*.66f));
            SetYard("_MilitaryYard",plan.Barracks,1.72f);
            SetYard("_MarketYard",plan.Granary,1.16f);
            SetYard("_StoneFace",plan.Quarry,1.35f);
            terrain.materialTemplate=districtMaterial;
            ExtendMeadow();
        }

        GameObject meadow;
        Mesh meadowMesh;

        // A wide landscape view can see beyond the sculpted edge during a
        // building focus. Continue only the painted grass outside the map.
        // No collider, Terrain instance or camera clamp is added.
        void ExtendMeadow()
        {
            var data=terrain.terrainData;
            var size=data.size;
            int samples=Mathf.Min(data.heightmapResolution-1,512);
            int count=4*samples;
            var vertices=new Vector3[count*2];
            var uv=new Vector2[vertices.Length];
            var triangles=new int[count*6];
            for(int i=0;i<count;i++)
            {
                float t=i%samples/(float)samples;
                int edge=i/samples;
                float u=edge==0?0:edge==1?t:edge==2?1:1-t;
                float v=edge==0?t:edge==1?1:edge==2?1-t:0;
                float y=data.GetInterpolatedHeight(u,v);
                for(int ring=0;ring<2;ring++)
                {
                    float x=u*size.x+(2*u-1)*ring*400f;
                    float z=v*size.z+(2*v-1)*ring*400f;
                    vertices[2*i+ring]=new Vector3(x,y,z);
                    uv[2*i+ring]=new Vector2(x/size.x,z/size.z);
                }
                int a=2*i,b=2*((i+1)%count),k=6*i;
                triangles[k]=a;triangles[k+1]=a+1;triangles[k+2]=b;
                triangles[k+3]=b;triangles[k+4]=a+1;triangles[k+5]=b+1;
            }
            meadowMesh=new Mesh{name="Valoria meadow perimeter",vertices=vertices,uv=uv,triangles=triangles};
            meadowMesh.RecalculateNormals();
            meadow=new GameObject("Valoria meadow perimeter",typeof(MeshFilter),typeof(MeshRenderer));
            meadow.layer=terrain.gameObject.layer;
            meadow.transform.SetParent(terrain.transform,false);
            meadow.GetComponent<MeshFilter>().sharedMesh=meadowMesh;
            var face=meadow.GetComponent<MeshRenderer>();
            face.sharedMaterial=districtMaterial;
            face.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void SetYard(string property, ValoriaUrbanPlan.Parcel parcel, float apron)
        {
            districtMaterial.SetVector(property,new Vector4(parcel.Foot.x,parcel.Foot.y-.35f,
                parcel.GroundSize.x*.63f,parcel.GroundSize.y*.5f+apron));
        }

        void LateUpdate()
        {
            if (!cityCamera || props == null || Quaternion.Angle(facing,cityCamera.transform.rotation)<.01f) return;
            facing=cityCamera.transform.rotation;
            foreach (var visual in props)
            {
                if (!visual) continue;
                visual.transform.rotation=facing;
                var shadow=visual.GetComponent<Modular25DArchitecturalShadow>();
                if (shadow && shadow.isActiveAndEnabled) shadow.RefreshProjection();
            }
        }

        void OnDestroy()
        {
            if (terrain && terrain.materialTemplate == districtMaterial) terrain.materialTemplate=previousTerrain;
            if(meadow)Destroy(meadow);
            if(meadowMesh)Destroy(meadowMesh);
            if (districtMaterial) Destroy(districtMaterial);
        }

        Vector3 Surface(Vector3 point)
        {
            point.y = terrain ? terrain.SampleHeight(point) + terrain.transform.position.y + .075f : .56f;
            return point;
        }

        public void Apply(PlayerState state)
        {
            if (!roads || state == null) return;
            int tier = Mathf.Clamp(state.BastionLevel, 1, 5);
            bool mill = ParcelBuildingStates.For(state, "sawmill") == ParcelBuildingState.BUILT;
            bool military = tier >= 2 && state.BarracksLevel > 0;
            bool market = tier >= 3 && (state.ChapterThree?.GranaryLevel ?? 0) > 0;
            bool quarry = tier >= 5 && (state.ChapterThree?.StoneworksLevel ?? 0) > 0;
            int yards = 1 | (mill ? 2 : 0) | (military ? 4 : 0) | (market ? 8 : 0) | (quarry ? 16 : 0);
            if (tier == previousTier && yards == previousYards) return;
            for (int i = 0; i < planProps.Length; i++)
            {
                var prop = planProps[i];
                bool visible = (yards & (1 << prop.District)) != 0 && tier >= prop.FirstLevel && tier <= prop.LastLevel;
                var visual = props[i];
                if (!visible)
                {
                    if (visual && visual.gameObject.activeSelf)
                    {
                        visual.gameObject.SetActive(false);
                        visual.sprite = null;
                    }
                    continue;
                }
                string path = SpritePath(prop.Asset, tier);
                if (!visual)
                {
                    var entity = new GameObject(prop.Asset);
                    entity.SetActive(false);
                    entity.transform.SetParent(transform, false);
                    entity.transform.position = Ground(prop.Foot);
                    entity.transform.rotation = cityCamera.transform.rotation;
                    entity.transform.localScale = Vector3.one * (metres * prop.Scale);
                    visual = entity.AddComponent<SpriteRenderer>();
                    visual.spriteSortPoint = SpriteSortPoint.Pivot;
                    props[i] = visual;
                }
                if (!visual.sprite || SpritePath(prop.Asset, previousTier) != path)
                {
                    visual.sprite = Resources.Load<Sprite>(path);
                    if (!visual.sprite) throw new InvalidOperationException("Missing painted city prop " + path);
                }
                if (!visual.gameObject.activeSelf)
                {
                    if (!visual.GetComponent<Modular25DArchitecturalShadow>())
                    {
                        Modular25DArchitecturalShadow.AttachToUnshadowedFrontage(visual);
                        var shadow = visual.GetComponent<Modular25DArchitecturalShadow>();
                        if (shadow) shadow.CityCamera = cityCamera;
                    }
                    visual.gameObject.SetActive(true);
                }
            }
            districtMaterial.SetVector("_Built",new Vector4(military?1:0,market?1:0,quarry?1:0,market&&tier>=4?1:0));
            districtMaterial.SetFloat("_Boroughs",tier>=5?1:0);
            districtMaterial.SetFloat("_Issue200QuarryIntegration",tier==5?1:0);
            workers.Apply(tier, yards);
            roads.SetDistricts(military, market, quarry, tier);
            previousTier = tier;
            previousYards = yards;
        }

        static string SpritePath(string asset, int tier)
        {
            if (asset == "ArbolAntiguo" || asset == "ArboledaAntigua") return "World4X/ValoriaRegion" + asset;
            if (tier == 5 && (asset == "AceraZapateros" || asset == "ArmeriaDelPatio" || asset == "CorteCaliza"))
                return "ValoriaCityDistricts/BastionV/" + asset;
            return "ValoriaCityDistricts/" + asset;
        }
    }
}
