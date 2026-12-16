using System;
using System.Collections.Generic;
using Eldoria.ReferenceClean;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eldoria.World4XCanon
{
    // Only the height, land cover and crossing coordinates come from the physical map.
    // These meshes and illustrated textures are display-only and have no colliders.
    public sealed class RegionOneOriginalLandscape : MonoBehaviour
    {
        [Serializable] sealed class Crossing {public float x,z,width,length;}
        [Serializable] sealed class Region {public Crossing[] bridges;}
        const string Art="World4X/Illustrated/";
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        Vector3 home;
        Transform surface;
        RegionOneModularArt kit;
        ValoriaIntegratedWorld host;
        RegionOneLookDevelopment look;
        readonly List<(Transform target,Renderer art,string id)> campaign=new List<(Transform,Renderer,string)>();
        float Ground(float x,float z)=>RegionOneBlenderLandscape.GeographicHeight(x,z);
        static Texture2D Texture(string name)=>RegionOnePaintLibrary.Load<Texture2D>(Art+name);
        public static System.Collections.IEnumerator Install(Transform parent,ValoriaIntegratedWorld host,RegionOneModularArt kit)
        {
            var service=parent.gameObject.AddComponent<RegionOneOriginalLandscape>();
            service.home=host.WorldHome;service.kit=kit;service.host=host;
            service.surface=new GameObject("Illustrated Region 1").transform;
            service.surface.SetParent(parent,false);service.surface.position=service.home;
            var build=service.Build();
            while(build.MoveNext())yield return null;
            foreach(string id in new[]{"corrupt-scout","engendro-valoria"}){
                var target=host.FindTarget(id);
                if(!target)continue;
                var visual=kit.Place(target.transform,id=="corrupt-scout"?"Camp":"Spawn",id=="corrupt-scout"?15:13,target.transform.position);
                service.campaign.Add((target.transform,visual,id));
            }
        }
        System.Collections.IEnumerator Build()
        {
            var ground=new Material(Shader.Find("Eldoria/Region1/Illustrated ground"));
            owned.Add(ground);
            ground.SetTexture("_NearFeatures",Texture("NearFeatures"));
            ground.SetTexture("_FaultPigment",Texture("FaultPigment"));
            // The same georeferenced light field supplies both sides of the
            // chart boundary and all trees, with no new terrain sampler.
            var lightField=Texture("RegionLight");
            if(!lightField)throw new InvalidOperationException("Missing Region 1 baked lighting");
            var gate=host.FindTarget("valoria-map-city");
            if(gate){
                var origin=gate.transform.position-home;
                ground.SetVector("_CityGate",new Vector4(origin.x,origin.z,0f,1f));
            }
            ground.SetTexture("_Region",lightField);
            ground.SetTexture("_Weights",Texture("SurfaceWeights"));
            foreach(string k in new[]{"Grass","Earth","Slate","Water"})ground.SetTexture("_"+k,Texture(k));
            // One material on the actual canonical relief. The city paint
            // replaces the old full-map pigment; nothing is placed over it.
            var cityMeadow=RegionOnePaintLibrary.Load<Texture2D>("ValoriaModular25D/BastionMeadow");
            var cityEarth=RegionOnePaintLibrary.Load<Texture2D>("ValoriaModular25D/HaulersEarth");
            var cityCobble=RegionOnePaintLibrary.Load<Texture2D>("ValoriaModular25D/OrganicCobbleRoad");
            if(!cityMeadow || !cityEarth || !cityCobble)
                throw new InvalidOperationException("REGION1_MODULAR_ART_MISSING: approved Bastion I meadow and both road textures are required");
            foreach(var texture in new[]{cityMeadow,cityEarth,cityCobble}){
                texture.wrapMode=TextureWrapMode.Repeat;
                texture.filterMode=FilterMode.Trilinear;
            }
            ground.SetTexture("_CityMeadow",cityMeadow);
            ground.SetTexture("_CityEarth",cityEarth);
            ground.SetTexture("_CityCobble",cityCobble);
            ground.SetFloat("_CityFinish",1f);
            Debug.Log("REGION1_MODULAR_GROUND_REPLACED same_city_meadow=1 same_city_earth=1 same_city_cobble=1");
            var hinterland = new Material(ground);
            hinterland.SetFloat("_BeyondMap", 1f);
            owned.Add(hinterland);
            look=transform.GetComponentInChildren<RegionOneLookDevelopment>(true);
            if(!look)throw new InvalidOperationException("Region 1 look development must exist before illustrated relief");
            look.RegisterPeripheralMaterial(ground);
            look.RegisterPeripheralMaterial(hinterland);
            var slice=new RegionOneFrameSlice(14);
            const int columns=228,rows=450,tile=24;
            for(int z=0;z<rows;z+=tile)for(int x=0;x<columns;x+=tile){
                int width=Mathf.Min(tile,columns-x),depth=Mathf.Min(tile,rows-z);
                var v=new Vector3[(width+1)*(depth+1)];var uv=new Vector2[v.Length];
                var tris=new int[width*depth*6];int t=0;
                for(int j=0;j<=depth;j++)for(int i=0;i<=width;i++){
                    int index=j*(width+1)+i;
                    var coord=new Vector2((x+i)/(float)columns,(z+j)/(float)rows);
                    float px=(coord.x-.5f)*1820,pz=(coord.y-.5f)*3600;
                    uv[index]=coord;v[index]=new Vector3(px,Ground(px,pz),pz);
                    if(i==width||j==depth)continue;
                    tris[t++]=index;tris[t++]=index+width+1;tris[t++]=index+1;
                    tris[t++]=index+1;tris[t++]=index+width+1;tris[t++]=index+width+2;
                }
                // Share the slope across neighbouring faces, including tile borders.
                // Only the normal changes. Route, terrain and water queries keep their source.
                var normals=new Vector3[v.Length];
                float dx=1820f/columns, dz=3600f/rows;
                for(int j=0;j<=depth;j++)for(int i=0;i<=width;i++){
                    int n=j*(width+1)+i;
                    Vector3 point=v[n];
                    float west=i>0?v[n-1].y:Ground(Mathf.Max(-910f,point.x-dx),point.z);
                    float east=i<width?v[n+1].y:Ground(Mathf.Min(910f,point.x+dx),point.z);
                    float south=j>0?v[n-width-1].y:Ground(point.x,Mathf.Max(-1800f,point.z-dz));
                    float north=j<depth?v[n+width+1].y:Ground(point.x,Mathf.Min(1800f,point.z+dz));
                    normals[n]=new Vector3((west-east)/(2*dx),1f,(south-north)/(2*dz)).normalized;
                }
                var mesh=new Mesh{name="Painted regional relief",vertices=v,uv=uv,normals=normals,triangles=tris};
                mesh.RecalculateBounds();Draw(mesh,ground);
                if(ValoriaIntegratedWorld.P0LazyWorldProbe&&slice.ShouldYield()){yield return null;slice.Resume();}
            }
            Draw(BuildHinterland(), hinterland);
            DrawSummits(lightField);
            var planting=Plant(ground,hinterland);
            while(planting.MoveNext())yield return null;
            var layout=JsonUtility.FromJson<Region>(Resources.Load<TextAsset>("World4X/Blender/production-region").text);
            foreach(var b in layout.bridges)
            {
                // The short entrance painted for the old fixed capital is purely scenic.
                // Keep both regional crossings and the complete underlying navigation map.
                if(Mathf.Abs(b.x-3.3f)<.1f && Mathf.Abs(b.z+18.5f)<.1f)continue;
                Decal("Bridge",b.x,b.z,b.width*1.35f,b.length,0,.7f);
            }
        }
        // A single, open-centred strip continues the surveyed relief. The inner
        // samples coincide with the outermost tile vertices on all four sides.
        Mesh BuildHinterland()
        {
            float[] distances = { 0, 8, 24, 48, 80, 120, 166, 220, 290, 360, 435, 540, 660, 800, 1200, 1850, 2900, 4500, 6800 };
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Bank(Vector2 start, Vector2 end, int steps)
            {
                int first = vertices.Count;
                foreach (float distance in distances)
                {
                    for (int j = 0; j <= steps; j++)
                    {
                        Vector2 shore = Vector2.Lerp(start, end, j / (float)steps);
                        float x = shore.x * (1 + distance / 910f);
                        float z = shore.y * (1 + distance / 1800f);
                        // Follow the surveyed landform across its seam. Reflected samples are
                        // used only for the unplayable foothills. Skew increases inland, which
                        // carries the actual valley out of frame without repeating the map.
                        float height=HinterlandHeight(x,z);
                        vertices.Add(new Vector3(x, height, z));
                        uv.Add(new Vector2(x / 1820 + .5f, z / 3600 + .5f));
                    }
                }
                int stride = steps + 1;
                for (int k = 1; k < distances.Length; k++)
                for (int j = 0; j < steps; j++)
                {
                    int n = first + k * stride + j;
                    triangles.Add(n); triangles.Add(n - stride); triangles.Add(n + 1);
                    triangles.Add(n + 1); triangles.Add(n - stride); triangles.Add(n - stride + 1);
                }
            }
            Bank(new Vector2(-910,-1800),new Vector2(910,-1800),228);
            Bank(new Vector2(910,-1800),new Vector2(910,1800),450);
            Bank(new Vector2(910,1800),new Vector2(-910,1800),228);
            Bank(new Vector2(-910,1800),new Vector2(-910,-1800),450);
            var mesh = new Mesh { name = "Uncharted regional foothills" };
            mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
        static Vector2 BoundarySample(float x,float z,float distance)
        {
            float bend=Mathf.SmoothStep(0,1,Mathf.Clamp01(distance/360f));
            float sx=Mathf.PingPong(x+910f,1820f)-910f;
            float sz=Mathf.PingPong(z+1800f,3600f)-1800f;
            return new Vector2(Mathf.Clamp(sx+85f*bend*Mathf.Sin(z*.0027f+x*.0012f),-910,910),
                Mathf.Clamp(sz+115f*bend*Mathf.Cos(x*.0031f+z*.0014f),-1800,1800));
        }
        float HinterlandHeight(float x,float z)
        {
            float distance=Mathf.Max(0,Mathf.Max(Mathf.Abs(x)-910,Mathf.Abs(z)-1800));
            var source=BoundarySample(x,z,distance);
            float drainage=1-Mathf.SmoothStep(0,1,RegionOneBlenderLandscape.Water(source.x,source.y));
            float basin=Mathf.PerlinNoise(x*.0014f+32,z*.0018f+19);
            float fold=1-Mathf.Abs(2*Mathf.PerlinNoise(x*.0024f+z*.0007f,z*.0031f+46)-1);
            float hills=(4+basin*basin*85+fold*fold*49)*drainage;
            return Mathf.Lerp(Ground(source.x,source.y),hills,Mathf.SmoothStep(0,1,Mathf.Clamp01(distance/720f))*.78f);
        }
        // Eight surveyed high points (Gaussian radius 20 m) with more
        // than half a footprint of clearance from roads and water. One
        // mesh, one material. No new actor, target, collider or LOD group.
        void DrawSummits(Texture2D lightField)
        {
            var atlas=Texture("Peaks");
            if(!atlas)return;
            var v=new List<Vector3>(32);var uv=new List<Vector2>(32);
            var offsets=new List<Vector2>(32);var tri=new List<int>(48);
            void Peak(float x,float z,int tile,float width)
            {
                var point=new Vector3(x,Ground(x,z)+.18f,z);
                int first=v.Count;
                for(int i=0;i<4;i++)
                {
                    float u=(i==1||i==2)?1:0, h=i>=2?1:0;
                    v.Add(point);
                    uv.Add(new Vector2((tile%2+u)*.5f,(1-tile/2+h)*.5f));
                    offsets.Add(new Vector2((u-.5f)*width,(h-.23f)*width*.84f));
                }
                tri.Add(first);tri.Add(first+1);tri.Add(first+2);
                tri.Add(first);tri.Add(first+2);tri.Add(first+3);
            }
            Peak(334,-1488,1,86);Peak(-482,-1120,0,73);
            Peak(-622,-896,3,68);Peak(-586,-588,2,74);
            Peak(-734,524,1,83);Peak(-502,536,2,90);
            Peak(510,1240,3,70);Peak(-454,1348,0,92);
            var mesh=new Mesh{name="Region 1 high ridges"};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetUVs(1,offsets);mesh.SetTriangles(tri,0);
            var bounds=mesh.bounds;bounds.Expand(180f);mesh.bounds=bounds;
            var mat=new Material(Shader.Find("Eldoria/World4X/LocalCanopy")){mainTexture=atlas};
            mat.SetFloat("_SoftEdges",1f);
            mat.SetTexture("_SlopeLight",lightField);
            mat.SetFloat("_Biome",4f);
            owned.Add(mat);look.RegisterPeripheralMaterial(mat);Draw(mesh,mat);
        }

        // Spatial batches keep woodland and rocks visible in the same geography at every scale.
        System.Collections.IEnumerator Plant(Material groundMaterial, Material borderMaterial)
        {
            var slice=new RegionOneFrameSlice(10);
            var rng=new System.Random(27132);
            var mats=new Dictionary<string,Material>();
            var plantedPivots=new Dictionary<string,float>();
            // Quality review of ACTUAL PNGs found pine_0/1 to be low-poly
            // green clay silhouettes, unlike the illustrated Bastion I canopy.
            // Replace those images entirely with painterly Fir/Grove sprites,
            // retaining the city-approved ancient trees and the canonical
            // forest positions. One mesh/material per family, no additive art.
            string[] names={"CityOak","CityGrove","PaintedFir","PaintedForestGrove","Crag","Ridge"};
            foreach(string k in names){
                string source=k=="CityOak"?"ValoriaModular25D/RecoveredProps/ArbolAntiguo"
                    :k=="CityGrove"?"ValoriaModular25D/RecoveredProps/ArboledaAntigua"
                    :k=="PaintedFir"?Art+"Fir"
                    :k=="PaintedForestGrove"?Art+"Grove"
                    :Art+k;
                var sourceArt=RegionOnePaintLibrary.Load<Texture2D>(source);
                if(!sourceArt)throw new InvalidOperationException("REGION1_MODULAR_FOREST_MISSING "+source);
                var material=new Material(Shader.Find("Eldoria/World4X/LocalCanopy")){
                    mainTexture=sourceArt,name="Region 1 modular | "+k};
                material.SetFloat("_SoftEdges",1f);
                // The foot remains at the certified forest coordinate while
                // the illustrated crown renders in front of adjacent relief.
                material.SetFloat("_CameraFacingDepth",9f);
                material.SetTexture("_SlopeLight",groundMaterial.GetTexture("_Region"));
                material.SetFloat("_Biome",k=="Crag" || k=="Ridge" ? 3f :
                    k=="PaintedFir" || k=="PaintedForestGrove" ? 2f : 1f);
                mats.Add(k,material);owned.Add(material);look.RegisterPeripheralMaterial(material);
                var approved=RegionOnePaintLibrary.Load<Sprite>(source);
                plantedPivots[k]=approved?RegionOneModularArt.WorldPivot(source,approved).y:.035f;
            }
            var groves=new Dictionary<Vector2Int,List<Vector3>>();
            var positions=Resources.Load<TextAsset>(Art+"ForestPositions");
            using(var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(positions.bytes))){
                int count=reader.ReadInt32();
                for(int i=0;i<count;i++){
                    var tree=new Vector3(reader.ReadSingle(),0,reader.ReadSingle());
                    tree.y=Mathf.Clamp(reader.ReadSingle()*4.6f,4f,11.5f);
                    // Preserve recognisable groves and open the approach to water and roads.
                    // Disrupt repeated planting rows inside each existing forest stand.
                    float gap = Mathf.PerlinNoise(tree.x*.041f+11,tree.z*.032f+5);
                    float drift = Mathf.PerlinNoise(tree.z*.026f+17,tree.x*.037f+3);
                    tree.x=Mathf.Clamp(tree.x+(gap-.5f)*9,-909.9f,909.9f);
                    tree.z=Mathf.Clamp(tree.z+(drift-.5f)*8,-1799.9f,1799.9f);
                    float stand=Mathf.PerlinNoise(tree.x*.016f+7,tree.z*.016f+41);
                    float fringe=Mathf.PerlinNoise(tree.x*.051f+21,tree.z*.046f+9);
                    if(stand+.42f*(fringe-.5f)<.40f || RegionOneBlenderLandscape.Shore(tree.x,tree.z)<4f ||
                       RegionOneBlenderLandscape.Road(tree.x,tree.z)>.15f) continue;
                    var cell=new Vector2Int(Mathf.FloorToInt((tree.x+910f)/182f),Mathf.FloorToInt((tree.z+1800f)/180f));
                    if(!groves.TryGetValue(cell,out var clump)){clump=new List<Vector3>();groves.Add(cell,clump);}
                    clump.Add(tree);
                }
            }
            PlantBanksAndWoodland(groves);
            const int coverWidth=512,coverHeight=1024;
            var canopyCover=new byte[coverWidth*coverHeight];
            for(int bz=-2160;bz<2160;bz+=180)for(int bx=-1274;bx<1274;bx+=182){
                var batches=new Dictionary<string,List<Vector3>>();
                foreach(var k in names)batches[k]=new List<Vector3>();
                var cityTrees=new Dictionary<Vector3,float>();
                var tileId=new Vector2Int((bx+910)/182,(bz+1800)/180);
                bool exterior=bx < -910 || bx >=910 || bz < -1800 || bz>=1800;
                groves.TryGetValue(tileId,out var clump);
                if(exterior){
                    clump=new List<Vector3>();
                    var local=new System.Random(unchecked(257*bx+971*bz));
                    for(int n=0;n<100;n++){
                        float px=bx+182f*(float)local.NextDouble(),pz=bz+180f*(float)local.NextDouble();
                        float distance=Mathf.Max(Mathf.Abs(px)-910,Mathf.Abs(pz)-1800);
                        var sample=BoundarySample(px,pz,distance);
                        float stand=Mathf.PerlinNoise(px*.014f+7,pz*.013f+41);
                        if(stand<.50f+Mathf.InverseLerp(180,360,distance)*.14f ||
                            RegionOneBlenderLandscape.Shore(sample.x,sample.y)<6f ||
                            RegionOneBlenderLandscape.Water(sample.x,sample.y)>.12f)continue;
                        clump.Add(new Vector3(px,5f+6f*(float)local.NextDouble(),pz));
                    }
                }
                if(clump!=null)foreach(var tree in clump){
                    float px=tree.x,pz=tree.z;
                    var foot=new Vector3(px,(exterior?HinterlandHeight(px,pz):Ground(px,pz))+.12f,pz);
                    int pick=Mathf.Abs(Mathf.RoundToInt(px*3.1f+pz*7.7f))%13;
                    float stand=Mathf.PerlinNoise(px*.009f+8,pz*.009f+3);
                    float valley=exterior?0:Mathf.InverseLerp(15f,4f,RegionOneBlenderLandscape.Shore(px,pz));
                    float ridge=Mathf.InverseLerp(18f,70f,foot.y);
                    stand=Mathf.Clamp01(stand+.22f*ridge-.24f*valley);
                    string family=stand>.55f ? (pick<9?"PaintedFir":"PaintedForestGrove") :
                        (pick<8?"CityOak":pick<12?"CityGrove":"PaintedForestGrove");
                    batches[family].Add(foot);
                    float core=Mathf.InverseLerp(.36f,.69f,Mathf.PerlinNoise(px*.016f+7,pz*.016f+41));
                    // Grove art depicts several crowns; sizing it like a single fir
                    // compressed groups into rows of identical miniature silhouettes.
                    float breadth=family=="CityGrove" || family=="PaintedForestGrove" ? 1.75f : 1.14f;
                    float crown=tree.y*breadth*Mathf.Lerp(.62f,1.41f,core)*Mathf.Lerp(.9f,1.1f,stand);
                    // Blend the retained AF/AG grove scale into the adjacent continental
                    // painting without changing planted feet, families or stand density.
                    // Limit the treatment to this sector and a short transition strip.
                    float seamX=Mathf.Max(0f,Mathf.Abs(px)-96f);
                    float seamZ=Mathf.Max(0f,Mathf.Max(-78f-pz,pz-270f));
                    float seamDistance=Mathf.Sqrt(seamX*seamX+seamZ*seamZ);
                    crown*=Mathf.Lerp(1.20f,1f,Mathf.SmoothStep(0f,1f,Mathf.Clamp01(seamDistance/24f)));
                    cityTrees[foot]=crown;
                    if(!exterior)
                        AccumulateCover(canopyCover,coverWidth,coverHeight,px,pz,crown);
                }
                // Rock outcrops punctuate clearings. All trees come from the authored stands.
                for(int n=0;!exterior && n<40;n++){
                    float x=bx+(float)rng.NextDouble()*182,z=bz+(float)rng.NextDouble()*180;
                    if(RegionOneBlenderLandscape.Shore(x,z)<4f || RegionOneBlenderLandscape.Water(x,z)>.05f ||
                       RegionOneBlenderLandscape.Road(x,z)>.15f || x*x+z*z<500f) continue;
                    if(Mathf.PerlinNoise(x*.036f+31,z*.036f+90)<.67f)continue;
                    batches[rng.Next(6)==0?"Ridge":"Crag"].Add(new Vector3(x,Ground(x,z)+.16f,z));
                }
                foreach(var pair in batches){
                    if(pair.Value.Count==0)continue;
                    var v=new List<Vector3>();var uv=new List<Vector2>();var offsets=new List<Vector2>();var triangles=new List<int>();
                    var tex=mats[pair.Key].mainTexture;
                    foreach(var foot in pair.Value){
                        float width=(pair.Key=="Ridge"?20f:pair.Key=="Crag"?7f:
                            pair.Key=="CityGrove"?20.5f:15.3f)*(.72f+(float)rng.NextDouble()*.62f);
                        if(cityTrees.TryGetValue(foot,out float crownWidth))width=crownWidth;
                        float h=width*tex.height/tex.width;int start=v.Count;
                        bool mirror=cityTrees.ContainsKey(foot) && Mathf.Sin(foot.x*.91f+foot.z*.43f)>0;
                        foreach(var corner in new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up}){
                            v.Add(foot);uv.Add(new Vector2(mirror?1f-corner.x:corner.x,corner.y));
                            offsets.Add(new Vector2((corner.x-.5f)*width,
                                (corner.y-plantedPivots[pair.Key])*h));
                        }
                        triangles.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
                    }
                    var mesh=new Mesh{name="Illustrated "+pair.Key};
                    mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetUVs(1,offsets);mesh.SetTriangles(triangles,0);
                    var bounds=mesh.bounds;bounds.Expand(60);mesh.bounds=bounds;
                    Draw(mesh,mats[pair.Key]);
                }
                if(ValoriaIntegratedWorld.P0LazyWorldProbe&&slice.ShouldYield()){yield return null;slice.Resume();}
            }
            var cover=new Texture2D(coverWidth,coverHeight,TextureFormat.R8,true,true){
                name="Forest floor from planted crowns",wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Trilinear};
            cover.SetPixelData(canopyCover,0);
            cover.Apply(true,true);
            owned.Add(cover);
            groundMaterial.SetTexture("_CrownCover",cover);
            borderMaterial.SetTexture("_CrownCover",cover);
        }

        static void AccumulateCover(byte[] coverage,int width,int height,float x,float z,float crown)
        {
            float u=(x/1820f+.5f)*width-.5f,v=(z/3600f+.5f)*height-.5f;
            // A single linear R8 field captures contact and the soft cast
            // shadow from each real crown. Coordinates here are in texels.
            // Low mips resolve nearby shadows, high mips merge distant stands.
            float size=Mathf.Max(1f,crown*width/1820f);
            float radius=size*1.12f+1.3f;
            int minX=Mathf.Max(0,Mathf.FloorToInt(u-radius)),maxX=Mathf.Min(width-1,Mathf.CeilToInt(u+radius));
            int minY=Mathf.Max(0,Mathf.FloorToInt(v-radius)),maxY=Mathf.Min(height-1,Mathf.CeilToInt(v+radius));
            float inv=1f/(size*.48f+.90f);
            float castInv=1f/(size*.66f+.85f);
            float sideInv=1f/(size*.38f+.85f);
            for(int iy=minY;iy<=maxY;iy++)for(int ix=minX;ix<=maxX;ix++)
            {
                float dx=ix-u,dy=iy-v;
                float contact=Mathf.Max(0f,1f-(dx*dx+dy*dy)*inv*inv);
                float forward=(.819f*dx-.574f*dy-size*.42f)*castInv;
                float side=(.574f*dx+.819f*dy)*sideInv;
                float cast=Mathf.Max(0f,1f-forward*forward-side*side);
                int offset=iy*width+ix;
                int shadow=Mathf.RoundToInt(255f*Mathf.Max(contact*contact,cast*cast*.82f));
                coverage[offset]=(byte)Mathf.Min(255,coverage[offset]+shadow);
            }
        }
        // A single batched foreground material shares the painted light across
        // reeds, slate and fallen wood. Its geometry never enters spatial queries.
        void PlantBanksAndWoodland(Dictionary<Vector2Int,List<Vector3>> groves)
        {
            var v=new List<Vector3>(); var uv=new List<Vector2>();
            var offsets=new List<Vector2>(); var triangles=new List<int>();
            void Place(float x,float z,int tile,float width)
            {
                int first=v.Count;
                var foot=new Vector3(x,Ground(x,z)+.12f,z);
                for(int i=0;i<4;i++)
                {
                    float u=(i==1||i==2)?1:0, h=i>=2?1:0;
                    v.Add(foot); uv.Add(new Vector2((tile+u)*.25f,h));
                    offsets.Add(new Vector2((u-.5f)*width,(h-.035f)*width));
                }
                triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
                triangles.Add(first);triangles.Add(first+2);triangles.Add(first+3);
            }
            var sites=Resources.Load<TextAsset>(Art+"BankPositions");
            using(var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(sites.bytes)))
            {
                int count=reader.ReadInt32();
                for(int n=0;n<count;n++)
                    Place(reader.ReadSingle(),reader.ReadSingle(),reader.ReadByte(),reader.ReadSingle());
            }
            var rng=new System.Random(4427);
            foreach(var group in groves.Values)foreach(var tree in group)
            {
                if(tree.x < -200 || tree.x > 216 || tree.z < -148 || tree.z > 364 || rng.Next(4)!=0)continue;
                float x=tree.x+(float)rng.NextDouble()*4f-2f,z=tree.z-2.6f;
                if(x*x+z*z<15f*15f || RegionOneBlenderLandscape.Water(x,z)>.01f ||
                   RegionOneBlenderLandscape.Road(x,z)>.12f)continue;
                Place(x,z,2,Mathf.Clamp(tree.y*.72f,2.4f,5.8f));
            }
            // Fill the clear stretches with irregular short reed beds and
            // weathered river rock on the existing bank, never on a crossing.
            // Reuse the same atlas and combined mesh at no extra draw call.
            for(int index=0;index<340;index++)
            {
                float x=(float)rng.NextDouble()*190f-95f;
                float z=(float)rng.NextDouble()*172f-86f;
                float shore=RegionOneBlenderLandscape.Shore(x,z);
                if(shore<1.6f || shore>6.8f || RegionOneBlenderLandscape.Road(x,z)>.09f ||
                   x*x+z*z<144f || Mathf.PerlinNoise(.078f*x+8f,.07f*z+5f)<.41f)continue;
                int tile=rng.Next(4)==0?1:0;
                float breadth=(tile==1?3.8f:1.75f)*(.75f+(float)rng.NextDouble()*.73f);
                Place(x,z,tile,breadth);
            }
            var mesh=new Mesh{name="Painted riverbanks and woodland margins"};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetUVs(1,offsets);mesh.SetTriangles(triangles,0);
            var bounds=mesh.bounds;bounds.Expand(16f);mesh.bounds=bounds;
            var material=new Material(Shader.Find("Eldoria/World4X/LocalCanopy")){mainTexture=Texture("MarginAtlas")};
            material.SetFloat("_SoftEdges",1f);
            owned.Add(material);look.RegisterPeripheralMaterial(material);Draw(mesh,material);
        }
        MeshRenderer Draw(Mesh mesh,Material mat)
        {
            var go=new GameObject(mesh.name);go.layer=29;go.transform.SetParent(surface,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;owned.Add(mesh);
            return renderer;
        }
        readonly Dictionary<string,Material> decals=new Dictionary<string,Material>();
        Material DecalMaterial(string name)
        {
            if(!decals.TryGetValue(name,out var mat)){
                mat=new Material(Shader.Find("Eldoria/World4X/LocalCanopy"));mat.mainTexture=Texture(name);
                mat.SetFloat("_SoftEdges",1f);
                if(name=="Fault")mat.SetFloat("_FaultLight",1f);
                owned.Add(mat);look.RegisterPeripheralMaterial(mat);decals.Add(name,mat);
            }
            return mat;
        }
        MeshRenderer Decal(string name,float x,float z,float width,float depth,float angle,float lift)
        {
            var mat=DecalMaterial(name);
            const int n=12;
            var v=new Vector3[(n+1)*(n+1)];var uv=new Vector2[v.Length];var tri=new int[n*n*6];int t=0;
            var rotate=Quaternion.Euler(0,-angle,0);
            for(int j=0;j<=n;j++)for(int i=0;i<=n;i++){
                int k=j*(n+1)+i;uv[k]=new Vector2(i/(float)n,j/(float)n);
                var offset=rotate*new Vector3((uv[k].x-.5f)*width,0,(uv[k].y-.5f)*depth);
                float px=x+offset.x,pz=z+offset.z;
                v[k]=new Vector3(px,Ground(px,pz)+lift,pz);
                if(i==n||j==n)continue;
                tri[t++]=k;tri[t++]=k+n+1;tri[t++]=k+1;
                tri[t++]=k+1;tri[t++]=k+n+1;tri[t++]=k+n+2;
            }
            var mesh=new Mesh{name="Painted "+name,vertices=v,uv=uv,triangles=tri};mesh.RecalculateBounds();return Draw(mesh,mat);
        }
        static readonly string[] ChapterIds={"hunt-wolf","hunt-boar","meat-valoria","ash-stalker-valoria","fissure-valoria"};
        readonly HashSet<string> illustratedChapter=new HashSet<string>();
        void BindChapter()
        {
            foreach(var id in ChapterIds){
                if(illustratedChapter.Contains(id))continue;
                var target=host.FindTarget(id);
                if(!target)continue;
                foreach(var donor in target.GetComponentsInChildren<Renderer>(true))donor.forceRenderingOff=true;
                if(id=="fissure-valoria"){
                    var local=target.transform.position-home;
                    var open=Decal("Fault",local.x,local.z,18,8,19,.32f);
                    var sealedScar=Decal("SealedFault",local.x,local.z,16,8,19,.32f);
                    campaign.Add((target.transform,open,id));
                    campaign.Add((target.transform,sealedScar,"closing-scar"));
                }else{
                    float width=id=="hunt-wolf"?6.5f:id=="hunt-boar"?7.5f:9f;
                    var art=kit.Place(surface,RegionOneModularArt.Illustration(id),width,target.transform.position);
                    campaign.Add((target.transform,art,id));
                }
                illustratedChapter.Add(id);
            }
        }
        Eldoria.Domain.PlayerState snapshot;
        float nextRead;
        void LateUpdate()
        {
            if(!host||!host.Ready||!host.InWorld||campaign.Count==0)return;
            if(snapshot==null||Time.unscaledTime>=nextRead){snapshot=host.City.Gateway.Snapshot();nextRead=Time.unscaledTime+.25f;if(snapshot.BastionLevel>=3&&illustratedChapter.Count<ChapterIds.Length)BindChapter();}
            var state=snapshot;
            bool visible=!RegionOneResourcePlacement.IsPanoramic(host.WorldCamera.orthographicSize,host.WorldNavigation.globalZoom);
            foreach(var entry in campaign){
                var pos=entry.target.position;
                pos.y=home.y+Ground(pos.x-home.x,pos.z-home.z)+.3f;
                if(entry.id!="fissure-valoria" && entry.id!="closing-scar")
                    entry.art.transform.position=pos;
                bool available=entry.target.gameObject.activeInHierarchy;
                if(entry.id=="corrupt-scout")available&=!state.ScoutDefeated;
                if(entry.id=="engendro-valoria")available&=!state.EngendroDefeated;
                if(entry.id=="fissure-valoria")available&=!state.ChapterThree.FissureClosed;
                if(entry.id=="closing-scar")available&=state.ChapterThree.FissureClosed;
                entry.art.enabled=visible&&available;
            }
        }
        void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
    }
}
