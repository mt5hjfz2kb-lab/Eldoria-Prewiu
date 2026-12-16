using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.ReferenceClean;
using UnityEngine;
using UnityEngine.Rendering;
namespace Eldoria.World4XCanon
{
 // Reference-derived strategic representations attached to existing destinations.
 // Never creates or moves a gameplay target, collider, command or save field.
 [DefaultExecutionOrder(1200)]
 public sealed class RegionOneReferenceNodes : MonoBehaviour
 {
  public const float BastionOneVisualWidth=24f;
  ValoriaIntegratedWorld host;Material nodes,trees;bool before,canonicalCity,hasDedicatedResourceArt;
  [Serializable] sealed class CityAnchor {public float u,v;}
  readonly List<Material> cityMaterials=new List<Material>();
  int shownBastionLevel;
  GameObject hiddenFive;
  readonly Sprite[] citySprites=new Sprite[6];
  BoxCollider cityHit;Vector3 cityHitCenter,cityHitSize;bool cityHitCached;
  readonly Dictionary<string,Vector3> resourceOrigins=new Dictionary<string,Vector3>();
  readonly List<Renderer> old=new List<Renderer>();readonly List<bool> states=new List<bool>();readonly List<bool> mountains=new List<bool>();
  readonly List<LODGroup> lods=new List<LODGroup>();readonly List<bool> lodStates=new List<bool>();
  readonly List<Renderer> current=new List<Renderer>();readonly List<GameObject> gates=new List<GameObject>();readonly List<Mesh> meshes=new List<Mesh>();
  public static RegionOneReferenceNodes Install(Transform parent,ValoriaIntegratedWorld host)
  {
   bool modular=RegionOneModularArt.Enabled;
   var texture=modular?null:RegionOnePaintLibrary.Load<Texture2D>("World4X/RegionOneReferenceNodes");
   var shader=Shader.Find("Eldoria/World4X/LocalCanopy");
   if((!texture&&!modular)||!shader)return null;
   var c=parent.gameObject.AddComponent<RegionOneReferenceNodes>();c.host=host;
   c.hasDedicatedResourceArt=modular || Resources.Load<GameObject>("World4X/Blender/RegionOneResources");
   c.nodes=new Material(shader){name=modular?"Region1 modular city art":"Region1 reference city quarry ruin"};
   if(texture)c.nodes.mainTexture=texture;
   if(!modular){
    c.trees=new Material(shader){name="Region1 real wood node grove"};
    c.trees.mainTexture=RegionOnePaintLibrary.Load<Texture2D>("World4X/RegionOnePaintedForest");
   }
   c.canonicalCity=RegionOneModularArt.Enabled ||
     (RegionOnePaintLibrary.Load<Texture2D>("ValoriaStrategic/BastionI")&&
      RegionOnePaintLibrary.Load<Texture2D>("ValoriaStrategic/BastionII"));
   c.Build();RegionOneStoneBridge.Install(parent,host);return c;
  }
  Transform Find(string name)=>host.WorldRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
  Bounds BoundsOf(GameObject go)
  {var rs=go.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)return new Bounds(go.transform.position,Vector3.one);var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
  void Hide(GameObject go,bool mountain=false)
  {if(!go)return;foreach(var lod in go.GetComponentsInChildren<LODGroup>(true))if(!lods.Contains(lod)){lods.Add(lod);lodStates.Add(lod.enabled);lod.enabled=false;}foreach(var r in go.GetComponentsInChildren<Renderer>(true))if(!old.Contains(r)){old.Add(r);states.Add(r.enabled);mountains.Add(mountain);}}
  Vector3 GroundFoot(Vector3 p){p.y=host.WorldHome.y+RegionOneCanonicalLandscape.SampleHeight(p.x-host.WorldHome.x,p.z-host.WorldHome.z)+.08f;return p;}
  Vector3 Foot(Bounds b)=>GroundFoot(new Vector3(b.center.x,b.min.y,b.min.z));
  void Build()
  {
   if(host.WorldBastionOne){var b=BoundsOf(host.WorldBastionOne);Sprite("Reference city Bastion I",Foot(b),BastionOneVisualWidth,0,host.WorldBastionOne);Hide(host.WorldBastionOne);}
   if(host.WorldBastionTwo){var b=BoundsOf(host.WorldBastionTwo);Sprite("Reference city Bastion II",Foot(b),28,0,host.WorldBastionTwo);Hide(host.WorldBastionTwo);}
   Hide(host.WorldSawmill);
   var quarry=host.FindTarget("quarry-valoria");if(quarry){var f=quarry.transform.position;f.y=host.WorldHome.y+RegionOneCanonicalLandscape.SampleHeight(f.x-host.WorldHome.x,f.z-host.WorldHome.z)+.1f;Sprite("Reference existing quarry",f,13,1,null);}
   foreach(var t in host.WorldRoot.GetComponentsInChildren<Transform>(true))
   {
    if(t.name.StartsWith("Existing Holotna rock",StringComparison.Ordinal))
    {var b=BoundsOf(t.gameObject);if(t.gameObject.activeInHierarchy&&t.name!="Existing Holotna rock.001")Sprite("Reference pale field rock "+t.name,Foot(b),Mathf.Clamp(b.size.x,4,9),1,null);Hide(t.gameObject);}
    if(t.name.StartsWith("Valoria map / retained ruins",StringComparison.Ordinal)||t.name.StartsWith("Zone1 quarry /",StringComparison.Ordinal)||t.name.StartsWith("Retained functional quarry equipment /",StringComparison.Ordinal)||t.name=="pile_of_planks"||t.name.StartsWith("Quarry ",StringComparison.Ordinal)||t.name=="Connected graded extraction apron"||t.name=="Forest cut timber and sawbuck"||t.name=="Forest fallen timber / retained clearing")Hide(t.gameObject);
   }
   var ruin=host.FindTarget("old-watch-ruin");
   if(ruin)
   {var f=ruin.transform.position;f=GroundFoot(f);Sprite("Reference existing neutral watch ruin",f,11,2,null);
    foreach(var name in new[]{"Recovered neutral ruin Arch_Gothic.fbx","Recovered neutral ruin Wall_Broken.fbx","Recovered neutral ruin Column_Round.fbx"}){var t=Find(name);if(t)Hide(t.gameObject);}}
   var timber=Find("Wood resource existing timber stock");var wood=host.FindTarget("forest-valoria");
   if(timber&&wood){
    if(!RegionOneModularArt.Enabled)BuildWoodGrove(GroundFoot(wood.transform.position));
    // The resource is represented solely by its modular 2.5D worksite.
    Hide(timber.gameObject);
   }
   foreach(var t in host.WorldRoot.GetComponentsInChildren<Transform>(true))
    if(t.name.StartsWith("Existing Holotna mountain",StringComparison.Ordinal))Hide(t.gameObject,true);
   foreach(var id in new[]{"forest-valoria","quarry-valoria"}){var t=host.FindTarget(id);if(t)resourceOrigins[id]=t.transform.position;}
   Debug.Log("REGION1_REFERENCE_NODES visuals="+current.Count+" old_renderers="+old.Count+" new_hotspots=0 new_colliders=0");Refresh();
  }
  // Normalized gate contact points in the five original city paintings.
  // A full-texture world quad must register its gate on the north abutment.
  static readonly float[] gateHeight={.048f,.069556f,.069909f,.070265f,.063712f};
  // Centres and elliptical rims of the brass sundials in the five city
  // paintings. Pixel measurements start at the upper left of each 1440px
  // source. This registration affects light only, independently of gate UV.
  static Vector4 DialUV(float height,float x,float y,float rx,float ry)
   =>new Vector4(x/1440f,1f-y/height,1440f/rx,height/ry);
  static readonly Vector4[] sundials={
   DialUV( 942,716,393,118,107),
   DialUV( 992,743,510,101, 92),
   DialUV( 987,723,543, 72, 70),
   DialUV( 982,720,600, 77, 69),
   DialUV(1083,700,738, 55, 50)
  };
  static Vector2 GatePivot(int level)=>new Vector2(.5f,gateHeight[Mathf.Clamp(level,1,5)-1]);
  static Sprite ApprovedValoriaBastion(int level)
  {
   // One authored building sprite across city and world; no Keep1-5 substitute.
   if(level<=1){
    var hd=RegionOnePaintLibrary.Load<Sprite>("ValoriaModular25D/bastion_i_hd");
    if(hd)return hd;
   }
   string resource=level<=1?"ValoriaModular25D/bastion_i"
     :"ValoriaModular25D/Progression/bastion_"+Mathf.Clamp(level,2,5);
   var original=RegionOnePaintLibrary.Load<Sprite>(resource);
   if(!original)throw new InvalidOperationException("Missing approved Valoria Bastion "+resource);
   return original;
  }
  void Sprite(string name,Vector3 foot,float width,int cell,GameObject gate)
  {
   if(cell==0&&gate&&canonicalCity){
    string key=gate==host.WorldBastionTwo?"BastionII":"BastionI";
    Texture2D texture;
    CityAnchor anchor;
    if(RegionOneModularArt.Enabled){
     // Do not load the retired ValoriaStrategic painted atlas or its anchor:
     // the world has no dependency on obsolete city backplates.
     int level=gate==host.WorldBastionTwo?2:1;
     var art=ApprovedValoriaBastion(level);
     texture=art.texture;
     var pivot=GatePivot(level);
     anchor=new CityAnchor{u=pivot.x,v=pivot.y};
    }else{
     texture=RegionOnePaintLibrary.Load<Texture2D>("ValoriaStrategic/"+key);
     anchor=JsonUtility.FromJson<CityAnchor>(
       Resources.Load<TextAsset>("ValoriaStrategic/"+key+"-anchor").text);
    }
    var material=new Material(nodes){name="Valoria approved original "+key,mainTexture=texture};
    if(RegionOneModularArt.Enabled){
     material.SetFloat("_SoftEdges",1f);
     // Keep the actual Bastion I-V façade fully visible in front of raised
     // terrain at ALL camera scales, as a city SpriteRenderer would do.
     // Only shader depth changes; the canon city hotspot remains untouched.
     material.SetFloat("_CameraFacingDepth",23f);
    }
    cityMaterials.Add(material);
    // Real phone capture: the previously 31m approved sprite became a
    // miniature among larger resource/worksite drawings. Raise its readable
    // near-world silhouette, retaining the same pivot and saved city hotspot.
    width=RegionOneModularArt.Enabled ? 40f : BastionOneVisualWidth;float h=width*texture.height/texture.width;
    if(RegionOneModularArt.Enabled)foot=Vector3.zero;
    else foot=GroundFoot(host.WorldHome+new Vector3(3.3f,0,-7.5f))+Vector3.up*.10f;
    Create(name,new[]{foot,foot,foot,foot},new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up},
     new[]{new Vector2(-width*anchor.u,-h*anchor.v),new Vector2(width*(1-anchor.u),-h*anchor.v),new Vector2(width*(1-anchor.u),h*(1-anchor.v)),new Vector2(-width*anchor.u,h*(1-anchor.v))},new[]{0,1,2,0,2,3},material,gate);return;
   }
   if(RegionOneModularArt.Enabled && cell!=0){
    var kit=host.WorldRoot.GetComponentInChildren<RegionOneModularArt>(true);
    if(kit && name!="Reference existing quarry")kit.Place(transform,cell==2?"Ruin":"Crag",width,foot);
    return;
   }
   // Measured alpha bounds in the original2172x724asset, no destructive cropping.
   var boxes=new[]{new Vector4(56,16,675,681),new Vector4(773,111,1420,643),new Vector4(1515,129,2130,650)};
   var b=boxes[cell];float height=width*(b.w-b.y)/(b.z-b.x);
   var uv=new[]{new Vector2(b.x/2172f,1-b.w/724f),new Vector2(b.z/2172f,1-b.w/724f),new Vector2(b.z/2172f,1-b.y/724f),new Vector2(b.x/2172f,1-b.y/724f)};
   Create(name,new[]{foot,foot,foot,foot},uv,new[]{new Vector2(-width/2,0),new Vector2(width/2,0),new Vector2(width/2,height),new Vector2(-width/2,height)},new[]{0,1,2,0,2,3},nodes,gate);
  }
  void BuildWoodGrove(Vector3 centre)
  {
   var v=new List<Vector3>();var uv=new List<Vector2>();var offsets=new List<Vector2>();var tris=new List<int>();
   for(int i=0;i<7;i++)
   {float a=i*2.4f,r=i==0?0:2.5f+i*.19f;var foot=centre+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);float h=5.8f+(i%3)*.7f,w=h*.65f;int n=v.Count;
    for(int k=0;k<4;k++){bool right=k==1||k==2,top=k>=2;v.Add(foot);uv.Add(new Vector2((i%3+(right?.995f:.005f))/3f,top?1:0));offsets.Add(new Vector2((right?.5f:-.5f)*w,top?h:0));}tris.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
   Create("Reference existing wood grove",v.ToArray(),uv.ToArray(),offsets.ToArray(),tris.ToArray(),trees,null);
  }
  void Create(string name,Vector3[] v,Vector2[] uv,Vector2[] offsets,int[] tris,Material material,GameObject gate)
  {
   var mesh=new Mesh{name=name,vertices=v,uv=uv,uv2=offsets,triangles=tris};mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(65);mesh.bounds=bounds;meshes.Add(mesh);
   var go=new GameObject(name);go.transform.SetParent(transform,true);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;current.Add(r);gates.Add(gate);
  }
  public void SetBefore(bool value){before=value;Refresh();}
  public void Refresh()
  {
   if(!host||!host.WorldCamera)return;float zoom=host.WorldCamera.orthographicSize;bool far=zoom>=152;float near=host.WorldCamera.aspect<.8f?72:41;
   for(int i=0;i<lods.Count;i++)if(lods[i])lods[i].enabled=before&&lodStates[i];
   for(int i=0;i<old.Count;i++)if(old[i])old[i].enabled=before&&!far&&states[i]&&(!mountains[i]||zoom<=near);
   bool panorama=RegionOneResourcePlacement.IsPanoramic(zoom,host.WorldNavigation.globalZoom);
   float cityScale=Mathf.Lerp(1f,1.8f,Mathf.InverseLerp(110f,280f,zoom))*Mathf.Max(1f,zoom/280f);
   nodes.SetFloat("_BillboardScale",cityScale);
   // The authentic square-tower silhouette is shorter than the former atlas city.
   // Preserve the close bridge connection, then recover strategic legibility smoothly.
   float canonicalCityScale=cityScale*Mathf.Lerp(1f,1.12f,Mathf.InverseLerp(near,110f,zoom));
   float originalCityScale=canonicalCityScale;
   if(RegionOneModularArt.Enabled)canonicalCityScale*=Mathf.Lerp(1f,.82f,Mathf.InverseLerp(110f,700f,zoom));
   float cityInkScale=canonicalCityScale;
   if(RegionOneModularArt.Enabled){
    float wideView=Mathf.InverseLerp(.36f*host.WorldNavigation.globalZoom,host.WorldNavigation.globalZoom,zoom);
    cityInkScale*=Mathf.SmoothStep(1f,.53f,wideView);
   }
   foreach(var material in cityMaterials)material.SetFloat("_BillboardScale",cityInkScale);
   var state=host.City.Gateway.Snapshot();
   var tierFive=host.GetComponent<BastionIVVWorldPresentation>();
   bool meshCity=state.BastionLevel>=5&&tierFive&&tierFive.WorldModel&&tierFive.WorldModel.activeInHierarchy;
   if(RegionOneModularArt.Enabled && canonicalCity){
    int level=Mathf.Clamp(state.BastionLevel,1,5);
    if(shownBastionLevel!=level){
     if(!citySprites[level])citySprites[level]=ApprovedValoriaBastion(level);
     var sprite=citySprites[level];
     if(sprite){
      var pivot=GatePivot(level);
      Debug.Log("REGION1_CITY_GATE level="+level+" authored="+pivot+
                " imported="+new Vector2(sprite.pivot.x/sprite.rect.width,sprite.pivot.y/sprite.rect.height));
      float width=40f,height=width*sprite.rect.height/sprite.rect.width;
      foreach(var renderer in current){
       if(!renderer.name.StartsWith("Reference city Bastion",StringComparison.Ordinal))continue;
       renderer.sharedMaterial.mainTexture=sprite.texture;
       renderer.sharedMaterial.SetVector("_Sundial",sundials[level-1]);
       var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
       mesh.uv2=new[]{new Vector2(-width*pivot.x,-height*pivot.y),new Vector2(width*(1-pivot.x),-height*pivot.y),
        new Vector2(width*(1-pivot.x),height*(1-pivot.y)),new Vector2(-width*pivot.x,height*(1-pivot.y))};
      }
      shownBastionLevel=level;
     }
    }
    if(meshCity && hiddenFive!=tierFive.WorldModel){
     hiddenFive=tierFive.WorldModel;
     foreach(var renderer in hiddenFive.GetComponentsInChildren<Renderer>(true))renderer.forceRenderingOff=true;
    }
   }
   if(!cityHitCached){
    var target=host.FindTarget("valoria-map-city");cityHit=target?target.GetComponent<BoxCollider>():null;
    if(cityHit){cityHitCenter=cityHit.center;cityHitSize=cityHit.size;cityHitCached=true;}
   }
   // The real V mesh owns its fitted hitbox; synchronous zoom Refresh must
   // not reset it to the obsolete I-IV billboard footprint before LateUpdate.
   if(cityHit&&!meshCity){cityHit.center=cityHitCenter;cityHit.size=cityHitSize;}
   for(int i=0;i<current.Count;i++)if(current[i]){
    string id=current[i].name=="Reference existing quarry"?"quarry-valoria":current[i].name=="Reference existing wood grove"?"forest-valoria":null;
    bool available=id==null||(id=="forest-valoria"?state.ForestRemaining>0:state.QuarryRemaining>0);
    if(id!=null&&resourceOrigins.TryGetValue(id,out var original)){var target=host.FindTarget(id);if(target){var delta=target.transform.position-original;var saved=state.WorldResourceLocations.Find(x=>x.TargetId==id);if(saved!=null&&saved.Generation>0)delta.y=target.transform.position.y-GroundFoot(original).y;current[i].transform.position=delta;}}
    bool city=current[i].name.StartsWith("Reference city Bastion",StringComparison.Ordinal);
    current[i].enabled=!(id!=null&&hasDedicatedResourceArt)&&!before&&
     (city?(canonicalCity||!panorama):!far)&&available&&(!gates[i]||gates[i].activeInHierarchy||
      (RegionOneModularArt.Enabled&&meshCity&&gates[i]==host.WorldBastionTwo));
    if(city){
     if(RegionOneModularArt.Enabled && canonicalCity && cityHit)
      current[i].transform.position=GroundFoot(cityHit.transform.position);
     var mesh=current[i].GetComponent<MeshFilter>().sharedMesh;var foot=mesh.vertices[0];
     float renderedScale=canonicalCity?canonicalCityScale:cityScale;
     mesh.bounds=new Bounds(foot,Vector3.one*65f*renderedScale);
     if(current[i].enabled&&cityHit&&zoom>=110f){
      if(RegionOneModularArt.Enabled && canonicalCity){
       // At V the original world model already supplies its own fitted volume.
       if(!meshCity)FitOriginalCityHit(gates[i]==host.WorldBastionTwo,originalCityScale);
       continue;
      }
      var offsets=mesh.uv2;var bounds=new Bounds(cityHit.transform.InverseTransformPoint(current[i].transform.TransformPoint(foot)),Vector3.zero);
      foreach(var offset in offsets)bounds.Encapsulate(cityHit.transform.InverseTransformPoint(
       current[i].transform.TransformPoint(foot)+(host.WorldCamera.transform.right*offset.x+host.WorldCamera.transform.up*offset.y)*renderedScale));
      cityHit.center=bounds.center;cityHit.size=Vector3.Max(bounds.size+Vector3.one*.5f,cityHitSize);
     }
    }
   }
  }
  // Main's strategic Bastion sprite registered its interaction quad at this
  // ground contact. Keep its original dimensions and pivot as input data only.
  void FitOriginalCityHit(bool second,float scale){
   Vector2 pivot=second?new Vector2(.355158895f,.036254540f):new Vector2(.355756640f,.039620809f);
   float height=BastionOneVisualWidth*(second?714f/772f:699f/816f);
   Vector3 foot=host.WorldHome+new Vector3(3.3f,0f,-7.5f);
   foot.y=host.WorldHome.y+RegionOneCanonicalLandscape.SampleHeight(3.3f,-7.5f)+.18f;
   var bounds=new Bounds(cityHit.transform.InverseTransformPoint(foot),Vector3.zero);
   for(int corner=0;corner<4;corner++){
    float x=((corner&1)-pivot.x)*BastionOneVisualWidth;
    float y=((corner>>1)-pivot.y)*height;
    bounds.Encapsulate(cityHit.transform.InverseTransformPoint(foot+scale*
     (host.WorldCamera.transform.right*x+host.WorldCamera.transform.up*y)));
   }
   cityHit.center=bounds.center;
   cityHit.size=Vector3.Max(bounds.size+Vector3.one*.5f,cityHitSize);
  }
  void LateUpdate(){Refresh();}
  void OnDestroy(){for(int i=0;i<lods.Count;i++)if(lods[i])lods[i].enabled=lodStates[i];for(int i=0;i<old.Count;i++)if(old[i])old[i].enabled=states[i];foreach(var r in current)if(r)Destroy(r.gameObject);foreach(var m in meshes)if(m)Destroy(m);foreach(var material in cityMaterials)if(material)Destroy(material);if(nodes)Destroy(nodes);if(trees)Destroy(trees);}
 }
}
