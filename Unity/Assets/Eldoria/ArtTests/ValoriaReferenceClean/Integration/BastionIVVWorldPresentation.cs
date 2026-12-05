using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.Domain;
using Eldoria.Presentation;
using Eldoria.World4XCanon;
using UnityEngine;
namespace Eldoria.ReferenceClean {
 [DefaultExecutionOrder(1300)] public sealed class BastionIVVWorldPresentation:MonoBehaviour {
  ValoriaIntegratedWorld host;GameObject cityRoot,stoneSite,stoneBase,worldFive;
  Mesh worldPaintMesh;Material worldPaintMaterial;float worldPaintAspect;
  bool assetsLoaded;PlayerState cached;object cachedGateway;float nextStatePoll;Vector3 worldFiveScale,worldFiveFoot;
  readonly Dictionary<string,GameObject> models=new Dictionary<string,GameObject>();
  readonly List<(GameObject root,bool wasActive)> keepTorches=new List<(GameObject,bool)>(),quarryTrees=new List<(GameObject,bool)>();
  readonly List<(GameObject model,int level)> stoneStock=new List<(GameObject,int)>();
  public GameObject WorldModel=>worldFive;
  static readonly Vector3 StoneworksSitePosition=new Vector3(19,.56f,9);
  static readonly Vector3 StoneworksSiteSize=new Vector3(11,6,10);
  internal static Vector3 StoneworksEntrance=>StoneworksSitePosition-Vector3.forward*(StoneworksSiteSize.z*.5f);
  public void RotateCityForReview(float delta){foreach(var model in models.Values)if(model){var b=Bounds(model);model.transform.RotateAround(new Vector3(b.center.x,b.min.y,b.center.z),Vector3.up,delta);}}
  public GameObject ModelFor(string id)=>models.TryGetValue(id,out var model)?model:null;
  public void Initialize(ValoriaIntegratedWorld h){host=h;cityRoot=new GameObject("Bastion IV V architecture");cityRoot.transform.SetParent(transform,false);
   foreach(var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include,FindObjectsSortMode.None)){var p=light.transform.position;if(light.name=="Torch glow"&&p.z>27&&p.z<32&&Mathf.Abs(p.x)<4)keepTorches.Add((light.gameObject,light.gameObject.activeSelf));}
   Apply();
  }
  void LoadUnlockedAssets(){if(assetsLoaded)return;assetsLoaded=true;var h=host;
   Add("bastion","bastion-v",h.City.BastionTwo,28);
   Add("sawmill","aserradero-v",h.City.Parcels.LeftBuilt,12);
   Add("barracks","cuartel-v",h.City.Parcels.RightBuilt,13);
   models["granary"]=Load("granero-v",cityRoot.transform,new Vector3(-19,.56f,9),10.4f);
   stoneSite=new GameObject("Stoneworks site");stoneSite.transform.SetParent(cityRoot.transform,false);stoneSite.transform.position=StoneworksSitePosition;stoneSite.layer=8;
   foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){if(r.transform.IsChildOf(h.WorldRoot.transform)||r.transform.IsChildOf(cityRoot.transform))continue;string n=r.name.ToLowerInvariant();if(!n.Contains("tree")&&!n.Contains("pine")&&!n.Contains("conifer"))continue;var d=r.bounds.center-stoneSite.transform.position;d.y=0;if(d.sqrMagnitude<100&&!quarryTrees.Exists(x=>x.root==r.gameObject))quarryTrees.Add((r.gameObject,r.gameObject.activeSelf));}
   stoneSite.AddComponent<WorldHotspot>().Id="stoneworks";var box=stoneSite.AddComponent<BoxCollider>();box.size=StoneworksSiteSize;box.center=new Vector3(0,3,0);
   // Reuse an existing authored workshop for I-IV, never the complete tier-V silhouette early.
   stoneBase=Load("stoneworks-base",stoneSite.transform,Vector3.zero,8.5f);
   models["stoneworks"]=Load("cantera-v",stoneSite.transform,Vector3.zero,11);
   for(int level=1;level<=4;level++){
    var prop=Resources.Load<GameObject>("BastionIII/Granary/StockCrate");if(!prop)continue;
    var stock=Instantiate(prop,stoneSite.transform);stock.name="Stoneworks processing stock "+level;
    Normalize(stock,new Vector3(-3+(level-1)*1.9f,0,-4),1.4f);stoneStock.Add((stock,level));
   }
   if(h.WorldBastionTwo){var b=Bounds(h.WorldBastionTwo);var foot=new Vector3(b.center.x,h.WorldHome.y+RegionOneCanonicalLandscape.SampleHeight(b.center.x-h.WorldHome.x,b.center.z-h.WorldHome.z)+.12f,b.center.z);worldFive=Load("bastion-v",h.WorldBastionTwo.transform.parent,foot,Mathf.Max(b.size.x,b.size.z),true);if(worldFive){
    // Match the approved strategic entrance anchor used by the original city
    // representation. The individually aligned GLB entrance is centered on
    // its southern facade, behind the shallow paving apron.
    var wb=Bounds(worldFive);var entrance=Entrance(worldFive);
    var anchor=h.WorldHome+new Vector3(3.3f,0,-7.5f);worldFive.transform.position+=new Vector3(anchor.x-entrance.x,0,anchor.z-entrance.z);
    wb=Bounds(worldFive);float ground=h.WorldHome.y+RegionOneCanonicalLandscape.SampleHeight(wb.center.x-h.WorldHome.x,wb.center.z-h.WorldHome.z)+.12f;
    worldFive.transform.position+=Vector3.up*(ground-wb.min.y);worldFiveScale=worldFive.transform.localScale;wb=Bounds(worldFive);worldFiveFoot=Entrance(worldFive);
    InstallWorldPaint(worldFive,worldFiveFoot);
   }}
  }
  void Add(string id,string resource,GameObject old,float fallback){var b=Bounds(old);models[id]=Load(resource,cityRoot.transform,new Vector3(b.center.x,b.min.y,b.center.z),b.size.sqrMagnitude>.1f?Mathf.Max(b.size.x,b.size.z):fallback);
   if(id=="bastion"&&models[id]){var gate=Entrance(models[id]);models[id].transform.position+=new Vector3(b.center.x-gate.x,0,b.min.z+.5f-gate.z);}
  }
  // The approved meshes have different authored facade axes (measured from wall planes).
  // Align the entrance face with the city's -Z approach, not with its diagonal mesh AABB.
  public static float HeadingFor(string id){switch(id){
   case "bastion-v":return 235f;
   case "aserradero-v":return 313f;
   case "cuartel-v":return 231f;
   case "granero-v":return 306f;
   case "cantera-v":return 318f;
   default:return 0f;
  }}
  // Door threshold measured on the immutable approved mesh, in imported scene coordinates.
  // Renderer.bounds is a rotated mesh AABB; its southern edge is not the actual facade.
  static Vector3 Entrance(GameObject model)=>model.transform.TransformPoint(new Vector3(-.327f,-.39831066f,.286f));
  static void FitHitbox(BoxCollider hit,Bounds worldBounds){
   var min=worldBounds.min;var max=worldBounds.max;var local=new Bounds(hit.transform.InverseTransformPoint(min),Vector3.zero);
   for(int x=0;x<2;x++)for(int y=0;y<2;y++)for(int z=0;z<2;z++)local.Encapsulate(hit.transform.InverseTransformPoint(new Vector3(x==0?min.x:max.x,y==0?min.y:max.y,z==0?min.z:max.z)));
   hit.center=local.center;hit.size=local.size+Vector3.one;
  }
  static Bounds Bounds(GameObject g){var painted=g.GetComponent<ValoriaPaintedBuilding>();if(painted)return painted.OriginalBounds();var rs=g.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)return new Bounds(g.transform.position,Vector3.zero);var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
  GameObject Load(string id,Transform parent,Vector3 point,float width,bool worldPoint=false){var catalog=host.City.GetComponent<ValoriaCityModelPaint>();var source=catalog?catalog.Find(id):Resources.Load<GameObject>(id=="stoneworks-base"?"BastionIII/Granary/StoneWorkshop":"BastionIVV/Models/"+id);if(!source){Debug.LogError("BASTION_IV_V_MISSING_ART "+id);return null;}
   var model=Instantiate(source,parent);model.name=id=="stoneworks-base"?"Stone workshop I-IV":"Tier V "+id;Normalize(model,worldPoint?parent.InverseTransformPoint(point):point,width);if(id!="stoneworks-base"){var b=Bounds(model);model.transform.RotateAround(new Vector3(b.center.x,b.min.y,b.center.z),Vector3.up,HeadingFor(id));}return model;
  }
  static void Normalize(GameObject model,Vector3 point,float width){model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.identity;model.transform.localScale=Vector3.one;model.SetActive(true);
   foreach(var r in model.GetComponentsInChildren<Renderer>(true)){for(var t=r.transform;t&&t!=model.transform.parent;t=t.parent)t.gameObject.SetActive(true);r.enabled=true;}
   foreach(var lod in model.GetComponentsInChildren<LODGroup>(true)){var levels=lod.GetLODs();if(levels.Length==0)continue;var first=new HashSet<Renderer>(levels[0].renderers);lod.enabled=false;foreach(var r in lod.GetComponentsInChildren<Renderer>(true))r.enabled=first.Contains(r);}
   foreach(var c in model.GetComponentsInChildren<Collider>(true))Destroy(c);
   var b=Bounds(model);model.transform.localScale*=width/Mathf.Max(.001f,Mathf.Max(b.size.x,b.size.z));b=Bounds(model);model.transform.localPosition+=point-model.transform.parent.InverseTransformPoint(new Vector3(b.center.x,b.min.y,b.center.z));
  }
  void LateUpdate(){if(!host||!host.Ready)return;if(cached==null||!ReferenceEquals(cachedGateway,host.City.Gateway)||Time.unscaledTime>=nextStatePoll)Apply();else Render(cached);}
  public void Apply(){if(!host||host.City.Gateway==null)return;cachedGateway=host.City.Gateway;cached=host.City.Gateway.Snapshot();nextStatePoll=Time.unscaledTime+.2f;Render(cached);}
  void Render(PlayerState s){foreach(var light in keepTorches)if(light.root)light.root.SetActive(s.BastionLevel<5&&light.wasActive);foreach(var tree in quarryTrees)if(tree.root)tree.root.SetActive(!(s.BastionLevel>=5&&s.ChapterThree.StoneworksLevel>0)&&tree.wasActive);cityRoot.SetActive(!host.InWorld&&s.BastionLevel>=5);
   if(s.BastionLevel<5){if(worldFive)worldFive.SetActive(false);return;}LoadUnlockedAssets();
   Set("bastion",s.BastionLevel);Set("sawmill",s.SawmillLevel);Set("barracks",s.BarracksLevel);Set("granary",s.ChapterThree.GranaryLevel);Set("stoneworks",s.ChapterThree.StoneworksLevel);
   // Keep authoritative hotspots, deadlines and the established I-IV source objects intact.
   if(ModelFor("bastion")&&s.BastionLevel>=5)host.City.BastionTwo.SetActive(false);
   if(ModelFor("sawmill")&&s.SawmillLevel>=5)host.City.Parcels.LeftBuilt.SetActive(false);
   if(ModelFor("barracks")&&s.BarracksLevel>=5)host.City.Parcels.RightBuilt.SetActive(false);
   stoneSite.SetActive(s.BastionLevel>=5);if(stoneBase)stoneBase.SetActive(s.ChapterThree.StoneworksLevel>0&&s.ChapterThree.StoneworksLevel<5);
   foreach(var stock in stoneStock)stock.model.SetActive((s.ChapterThree.StoneworksLevel==0&&stock.level<=2)||(s.ChapterThree.StoneworksLevel>=stock.level&&s.ChapterThree.StoneworksLevel<5));
   if(worldFive){if(worldFive.layer!=host.WorldRoot.layer)foreach(var t in worldFive.GetComponentsInChildren<Transform>(true))t.gameObject.layer=host.WorldRoot.layer;float zoom=host.WorldCamera.orthographicSize;float strategicScale=Mathf.Lerp(1f,1.8f,Mathf.InverseLerp(110f,280f,zoom))*Mathf.Max(1f,zoom/280f);worldFive.transform.localScale=worldFiveScale*strategicScale;var wb=Bounds(worldFive);var shift=worldFiveFoot-Entrance(worldFive);shift.y=0;worldFive.transform.position+=shift;wb=Bounds(worldFive);float ground=host.WorldHome.y+RegionOneCanonicalLandscape.SampleHeight(wb.center.x-host.WorldHome.x,wb.center.z-host.WorldHome.z)+.12f;worldFive.transform.position+=Vector3.up*(ground-wb.min.y);worldFive.SetActive(s.BastionLevel>=5);if(s.BastionLevel>=5)host.WorldBastionTwo.SetActive(false);{var target=host.FindTarget("valoria-map-city");var hit=target?target.GetComponent<BoxCollider>():null;if(hit){wb=Bounds(worldFive);FitHitbox(hit,wb);}}
    if(worldPaintMaterial)worldPaintMaterial.SetFloat("_BillboardScale",ValoriaStrategicPaint.Width(wb,Entrance(worldFive),host.WorldCamera,worldPaintAspect));
   }
  }
  void InstallWorldPaint(GameObject model,Vector3 gate) {
   var binding=model.GetComponent<ValoriaPaintedBuilding>();
   if(!binding)return;
   var texture=binding.paint.sharedMaterial.mainTexture;
   worldPaintMaterial=ValoriaStrategicPaint.MaterialFor(texture);
   worldPaintAspect=(float)texture.width/texture.height;
   var frame=binding.surface.transform;
   var localGate=frame.InverseTransformPoint(gate);
   var uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
   const float pivot=.063712f;
   worldPaintMesh=new Mesh{name="Bastion V world painting",vertices=Enumerable.Repeat(localGate,4).ToArray(),
     uv=uv,uv2=uv.Select(p=>new Vector2(p.x-.5f,(p.y-pivot)/worldPaintAspect)).ToArray(),triangles=new[]{0,1,2,0,2,3}};
   var corners=new List<Vector3>();
   binding.AppendCorners(corners,false);
   var hull=new Bounds(localGate,Vector3.zero);
   foreach(var corner in corners)hull.Encapsulate(frame.InverseTransformPoint(corner));
   worldPaintMesh.bounds=hull;
   binding.surface.sharedMesh=worldPaintMesh;binding.paint.sharedMaterial=worldPaintMaterial;
   binding.paint.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   binding.paint.receiveShadows=false;
  }
  void OnDestroy(){if(worldPaintMaterial)Destroy(worldPaintMaterial);if(worldPaintMesh)Destroy(worldPaintMesh);}
  void Set(string id,int level){if(models.TryGetValue(id,out var model)&&model)model.SetActive(level>=5);}
 }
}
