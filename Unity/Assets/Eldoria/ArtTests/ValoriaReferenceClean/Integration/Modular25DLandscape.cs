using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eldoria.Experimentos.ValoriaModular25D
{
    /// <summary>
    /// Ground language shared by all buildings: organic textured road ribbons,
    /// painted road edges and continuous district terrain. This authoring system
    /// creates independent geometry and textures, NOT one composited city image.
    /// The fixed seed/locations permit exact reproductions in later bastion tiers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Modular25DLandscape : MonoBehaviour
    {
        readonly Dictionary<string,GameObject> approaches=new Dictionary<string,GameObject>();
        readonly List<GameObject> boroughStreets=new List<GameObject>();
        const int Across = 9;
        MeshRenderer gateApproach;
        MeshFilter millApproach;
        Material gateEarth,gatePaving;
        public void SetDistricts(bool military,bool market,bool quarry,int level)
        {
            // The ribbon over the terrain must age with the ground below it.
            // Retain the same walk and width as freight starts using the gate.
            if(gateApproach) gateApproach.sharedMaterial=military||market?gatePaving:gateEarth;
            approaches["barracks"].SetActive(military);
            approaches["granary"].SetActive(market);
            approaches["stoneworks"].SetActive(quarry);
            approaches["freight"].SetActive(market || quarry);
            for(int i=0;i<boroughStreets.Count;i++) boroughStreets[i].SetActive(level>=5 && (i==0 || i==4 || i==5 || (i==3 ? military : market)));
        }
        readonly List<Mesh> meshes=new List<Mesh>();
        bool built;
        public int RoadCount { get; private set; }

        Func<Vector2,Vector3> project;
        public void Build(ValoriaUrbanPlan plan, Func<Vector2,Vector3> projectToCity)
        {
            if(built)return;
            built=true;
            project=projectToCity;
            var earthMat=Resources.Load<Material>("ValoriaCityDistricts/EarthRoad");
            var imperialMat=Resources.Load<Material>("ValoriaCityDistricts/StoneRoad");
            if (!earthMat || !imperialMat) throw new InvalidOperationException("Missing painted city street materials");
            foreach (var plot in new[]{plan.Keep,plan.Mill,plan.Barracks,plan.Granary,plan.Quarry})
            {
                bool paved = plot == plan.Keep || plot == plan.Barracks;
                var road=AddRoad(plot.Id+" | acceso",plan.Approach(plot),paved?1.32f:.92f,
                    paved?imperialMat:earthMat,paved);
                if(plot==plan.Mill) millApproach=road.GetComponent<MeshFilter>();
                if(plot==plan.Keep)
                {
                    gateApproach=road.GetComponent<MeshRenderer>();
                    gateEarth=earthMat;
                    gatePaving=imperialMat;
                    gateApproach.sharedMaterial=gateEarth;
                }
                if (plot==plan.Barracks || plot==plan.Granary || plot==plan.Quarry)
                {
                    approaches.Add(plot.Id,road);
                    road.SetActive(false);
                }
            }
            var freight=AddRoad("Camino de abastos",plan.FreightRoad,1.15f,imperialMat,true);
            approaches.Add("freight",freight);
            freight.SetActive(false);

            var streetNames=new[]{"Calle del Postigo","Portales de oficios","Casas del Peso","Ronda del cuartel","Cuesta del adarve","Paso bajo el postigo"};
            var streets=plan.BoroughStreets;
            for(int i=0;i<streets.Length;i++)
            {
                var lane=AddRoad(streetNames[i],streets[i],i==5?.66f:i==2?1.18f:1.04f,imperialMat,true);
                lane.SetActive(false);
                boroughStreets.Add(lane);
            }
        }

        // Main's axial flags lead north from the bridge. End them inside
        // the permanent sawmill street, at the actual crossing of its painted
        // centreline; lower parcel unlocks must never sever the town entrance.
        public void JoinBridgeApproach(MeshRenderer axial)
        {
            var surface = millApproach.sharedMesh.vertices;
            var bounds = axial.bounds;
            var previous = millApproach.transform.TransformPoint(surface[Across/2]);
            for (int i = Across + Across/2; i < surface.Length; i += Across)
            {
                var next = millApproach.transform.TransformPoint(surface[i]);
                float x = bounds.center.x;
                if (Mathf.Min(previous.x,next.x) <= x && x <= Mathf.Max(previous.x,next.x)
                    && Mathf.Abs(next.x-previous.x) > .0001f)
                {
                    float z = Mathf.Lerp(previous.z,next.z,(x-previous.x)/(next.x-previous.x));
                    if (z >= bounds.min.z && z <= bounds.max.z)
                    {
                        var block = new MaterialPropertyBlock();
                        axial.GetPropertyBlock(block);
                        block.SetFloat("_DistrictEdgeZ",z);
                        axial.SetPropertyBlock(block);
                        return;
                    }
                }
                previous=next;
            }
            // Keep the entire physical approach visible if an author moves the
            // bridge. Retain the diagnostic so the next capture catches it.
            Debug.LogError("No crossing between Main's bridge and the painted sawmill street");
        }

        static float Sm(float a,float b,float x)
        {
            x=Mathf.Clamp01((x-a)/(b-a));
            return x*x*(3f-2f*x);
        }
        static float Hash(int x,int y,int seed)
        {
            unchecked{
                uint n=(uint)(x*374761393+y*668265263+seed*2147483647);
                n=(n^(n>>13))*1274126177u;
                return (n^(n>>16))/4294967295f;
            }
        }
        static float N(float x,float y,int seed)
        {
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float tx=x-ix,ty=y-iy;
            tx=tx*tx*(3f-2f*tx);ty=ty*ty*(3f-2f*ty);
            return Mathf.Lerp(
              Mathf.Lerp(Hash(ix,iy,seed),Hash(ix+1,iy,seed),tx),
              Mathf.Lerp(Hash(ix,iy+1,seed),Hash(ix+1,iy+1,seed),tx),ty);
        }

        public GameObject AddRoad(string name,Vector2[] control,float width,Material material,bool cobbled)
        {
            const int Steps=8;
            int samples=(control.Length-1)*Steps+1;
            var spine=new Vector2[samples];
            for(int i=0;i<samples;i++)
            {
                float t=i/(float)Steps;
                int k=Mathf.Min(control.Length-2,Mathf.FloorToInt(t));
                float f=t-k;
                Vector2 a=control[Mathf.Max(0,k-1)],b=control[k],
                    c=control[k+1],d=control[Mathf.Min(control.Length-1,k+2)];
                // Centripetal-style clamped Hermite: prevents sharp joins
                // and retains the original walkable waypoints.
                spine[i]=.5f*((2f*b)+(-a+c)*f+
                    (2f*a-5f*b+4f*c-d)*f*f+(-a+3f*b-3f*c+d)*f*f*f);
            }
            var vtx=new Vector3[samples*Across];
            var uv=new Vector2[vtx.Length];
            var sourceGround=new Vector2[vtx.Length];
            var edgeColor=new Color32[vtx.Length];
            var tris=new int[(samples-1)*(Across-1)*6];
            float totalLength=0;
            for(int i=1;i<spine.Length;i++)totalLength+=Vector2.Distance(spine[i],spine[i-1]);
            float along=0;
            for(int i=0;i<samples;i++)
            {
                Vector2 tangent=(spine[Mathf.Min(samples-1,i+1)]-
                    spine[Mathf.Max(0,i-1)]).normalized;
                if(tangent.sqrMagnitude<.01f)tangent=Vector2.right;
                Vector2 normal=new Vector2(-tangent.y,tangent.x);
                if(i>0)along+=Vector2.Distance(spine[i],spine[i-1]);
                float wav=1f+.07f*Mathf.Sin(i*.73f)+.035f*Mathf.Sin(i*1.61f);
                for(int j=0;j<Across;j++)
                {
                    float u=j/(float)(Across-1);
                    // Keep a stable physical width at the open-meadow end.
                    // Narrowing the spline itself to a point produced the
                    // conspicuous triangular tongue below the barracks even
                    // after its redundant access branch was removed. Fade the
                    // paint longitudinally instead; route points stay exact.
                    float offset=(u-.5f)*width*wav;
                    int index=i*Across+j;
                    Vector2 p=spine[i]+normal*offset;
                    sourceGround[index]=p;
                    vtx[index]=transform.InverseTransformPoint(project(p));
                    uv[index]=new Vector2(u,along/(cobbled ? 5.5f : width*2f));
                    // An original painted tile alone produced a continuous
                    // light-grey strip, almost like a river in 390x844. Blend
                    // actual path stones with neighbouring olive grass at
                    // the banks, without altering the artist's PNG or the
                    // spline geometry. Vertex alpha is read by Sprites/Default.
                    float bank=Mathf.Abs(u-.5f)*2f;
                    float feather=1f-Sm(.37f,.98f,bank);
                    float erosion=N(p.x*1.7f+u*4.3f,p.y*1.5f+u*6.1f,721);
                    float patches=N(p.x*4.1f,p.y*3.2f+u*5.1f,203);
                    float ink=(cobbled ? .71f : .57f)+.19f*erosion+.09f*patches;
                    float alpha=Mathf.Clamp01(feather*ink);
                    // The ground at the crossing carries the wear between branches.
                    // Feather the open cut across the first half metre of each ribbon.
                    alpha*=Mathf.Lerp(.04f,1f,Sm(0,.63f,along));
                    alpha*=Mathf.Lerp(.16f,1f,Sm(0,.23f,totalLength-along));
                    edgeColor[index]=(Color32)new Color(1f,1f,1f,alpha);
                }
            }
            int idx=0;
            for(int i=0;i<samples-1;i++)
            for(int j=0;j<Across-1;j++)
            {
                int a=i*Across+j,b=a+Across;
                tris[idx++]=a;tris[idx++]=b;tris[idx++]=a+1;
                tris[idx++]=a+1;tris[idx++]=b;tris[idx++]=b+1;
            }
            var mesh=new Mesh{name=name,vertices=vtx,uv=uv,uv2=sourceGround,colors32=edgeColor,triangles=tris};
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var obj=new GameObject(name);
            obj.transform.SetParent(transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.sortingOrder=-4100;
            RoadCount++;
            return obj;
        }

        void OnDestroy()
        {
            foreach(var mesh in meshes)if(mesh!=null)Destroy(mesh);
        }
    }
}

