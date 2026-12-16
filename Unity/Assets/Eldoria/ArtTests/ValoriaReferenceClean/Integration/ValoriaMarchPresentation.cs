using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.Domain;
using Eldoria.UI.RoyalGold;
using Eldoria.UI.RoyalGold.V2;
using Eldoria.World4XPrototype;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.ReferenceClean {
 // Read-only presentation of the ONE authoritative save and clock. No simulation or rewards here.
 public sealed class ValoriaMarchPresentation:MonoBehaviour {
  ValoriaIntegratedWorld host;
  RectTransform layer,objective,vigilantAccess,scoutAccess,navigation;
  readonly List<Button> buttons=new List<Button>();
  readonly List<Text> hudTexts=new List<Text>();
  readonly List<Rect> occupied=new List<Rect>();
  readonly List<float> placementXs=new List<float>(),placementYs=new List<float>();
  readonly RectTransform[] standards=new RectTransform[3];
  readonly RoyalText[] numbers=new RoyalText[3],labels=new RoyalText[3];
  readonly RoyalIconGraphic[] arrows=new RoyalIconGraphic[3];
  readonly ValoriaMarchRouteGraphic[] routes=new ValoriaMarchRouteGraphic[3];
  readonly Vector2[][] points={new Vector2[25],new Vector2[25],new Vector2[25]};
  readonly Vector2[] placed=new Vector2[3];
  readonly bool[] active=new bool[3];
  readonly MarchState[] operations=new MarchState[3];
  readonly Vector3[] corners=new Vector3[4];
  readonly RectTransform[] headers=new RectTransform[3];
  readonly MarchState investigationMarch=new MarchState{TargetId="fissure-valoria",HeroId="aldric",Phase="investigating"};
  readonly long[] labelSeconds={-1,-1,-1};
  readonly int[] labelTroops={-1,-1,-1};
  readonly bool[] labelEnglish=new bool[3];
  readonly string[] labelHeroes=new string[3],labelPhases=new string[3];
  static readonly Vector2[] Offsets={Vector2.zero,new Vector2(-200,0),new Vector2(200,0),
   new Vector2(0,120),new Vector2(0,-120),new Vector2(0,240),new Vector2(0,-240),new Vector2(-200,120),new Vector2(200,120),
   new Vector2(-200,-120),new Vector2(200,-120)};
  PlayerState sampled;float nextSample;
  string lastPhase="idle",lastTarget="";int lastPendingWood,lastPendingStone,lastTraining;
  bool observed,projecting;
  public Vector3 ObservedPosition {get;private set;}
  public string ObservedPhase {get;private set;}="idle";
  public bool MarkerVisible=>standards[0]&&standards[0].gameObject.activeInHierarchy;
  static RectTransform CreateRect(string name,Transform parent,int uiLayer){
   var r=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer)).GetComponent<RectTransform>();
   r.SetParent(parent,false);r.gameObject.layer=uiLayer;
   r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
   r.anchoredPosition=Vector2.zero;r.localScale=Vector3.one;return r;
  }
  static RoyalText Text(string name,RectTransform parent,int size,Color color,Vector2 dimensions,Vector2 offset){
   var r=CreateRect(name,parent,parent.gameObject.layer);r.sizeDelta=dimensions;r.anchoredPosition=offset;
   var t=r.gameObject.AddComponent<RoyalText>();
   t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=size;
   t.fontStyle=FontStyle.Bold;t.color=color;t.alignment=TextAnchor.MiddleCenter;
   t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;
   t.raycastTarget=false;return t;
  }
  public void Initialize(ValoriaIntegratedWorld value){
   host=value;
   navigation=host.Hud.Navigation?(RectTransform)host.Hud.Navigation.transform:null;
   headers[0]=(RectTransform)host.Hud.Realm.transform;
   headers[1]=(RectTransform)host.Hud.Resources.transform;
   headers[2]=(RectTransform)host.Hud.Settings.transform;
   layer=CreateRect("Expedition route / authoritative clock",host.Hud.transform,host.Hud.gameObject.layer);
   layer.anchorMin=Vector2.zero;layer.anchorMax=Vector2.one;layer.offsetMin=layer.offsetMax=Vector2.zero;
   layer.SetAsFirstSibling();
   var hudRects=host.Hud.GetComponentsInChildren<RectTransform>(true);
   objective=hudRects.FirstOrDefault(x=>x.name=="V2 / current objective");
   vigilantAccess=hudRects.FirstOrDefault(x=>x.name=="Live Vigilants unlocked access");
   scoutAccess=hudRects.FirstOrDefault(x=>x.name=="Live Scouts unlocked access");
   for(int i=0;i<3;i++){
    var line=CreateRect("Authoritative expedition route "+(i+1),layer,layer.gameObject.layer);
    line.anchorMin=Vector2.zero;line.anchorMax=Vector2.one;line.offsetMin=line.offsetMax=Vector2.zero;
    routes[i]=line.gameObject.AddComponent<ValoriaMarchRouteGraphic>();routes[i].raycastTarget=false;
    routes[i].color=i==0?new Color(.96f,.76f,.39f,.94f):new Color(.52f,.84f,.92f,.90f);
    var marker=CreateRect(i==0?"Aldric expedition standard":"Expedition standard "+(i+1),layer,layer.gameObject.layer);
    marker.sizeDelta=new Vector2(58,58);
    var frame=marker.gameObject.AddComponent<RoyalGoldV2FrameGraphic>();
    frame.Primary=true;frame.DecorativeCorners=false;frame.raycastTarget=false;
    numbers[i]=Text("Expedition slot "+(i+1),marker,32,new Color(1,.87f,.54f),new Vector2(52,48),new Vector2(0,2));
    numbers[i].Put((i+1).ToString());
    var caption=CreateRect("Expedition caption backing "+(i+1),marker,layer.gameObject.layer);
    caption.sizeDelta=new Vector2(184,58);caption.anchoredPosition=new Vector2(0,-60);
    var back=caption.gameObject.AddComponent<Image>();back.color=new Color(.025f,.055f,.095f,.94f);back.raycastTarget=false;
    labels[i]=Text("Expedition hero troops and real deadline "+(i+1),caption,20,new Color(1,.94f,.76f),new Vector2(180,56),Vector2.zero);
    var direction=CreateRect("Offscreen expedition direction "+(i+1),marker,layer.gameObject.layer);
    direction.sizeDelta=new Vector2(20,20);direction.anchoredPosition=new Vector2(30,0);
    arrows[i]=direction.gameObject.AddComponent<RoyalIconGraphic>();arrows[i].Icon=12;
    arrows[i].color=new Color(1,.85f,.43f);arrows[i].raycastTarget=false;
    standards[i]=marker;marker.gameObject.SetActive(false);
   }
   Canvas.willRenderCanvases+=SynchronizeForCamera;
  }
  // Move the existing read-only expedition layer onto the canvas that the player
  // actually sees. Its transforms, route sample arrays and authoritative clock
  // keep their original owners. The disabled historical HUD never paints a copy.
  public void UseVisibleHud(RectTransform owner,RectTransform identity,RectTransform wallet,
   RectTransform chapter,RectTransform dock,Font face){
   if(layer.parent==owner)return;
   var paper=RoyalGoldV41SourceArt.CoronaPocket();
   if(!paper||!face)throw new InvalidOperationException("Experimental expedition materials missing");
   layer.SetParent(owner,false);layer.SetAsFirstSibling();
   layer.anchorMin=Vector2.zero;layer.anchorMax=Vector2.one;
   layer.offsetMin=layer.offsetMax=Vector2.zero;
   headers[0]=identity;headers[1]=wallet;headers[2]=null;
   objective=chapter;navigation=dock;vigilantAccess=null;scoutAccess=null;
   for(int i=0;i<standards.Length;i++){
    var marker=standards[i];
    var previous=marker.GetComponent<RoyalGoldV2FrameGraphic>();
    if(previous){previous.enabled=false;Destroy(previous);}
    var rect=CreateRect("Experimental expedition standard",marker,marker.gameObject.layer);
    rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
    rect.offsetMin=rect.offsetMax=Vector2.zero;rect.SetAsFirstSibling();
    var frame=rect.gameObject.AddComponent<MilitaryFrameImage>();
    frame.Configure(true);frame.raycastTarget=false;
    var back=labels[i].transform.parent.GetComponent<Image>();
    back.sprite=paper;back.type=Image.Type.Sliced;back.color=Color.white;
    numbers[i].font=labels[i].font=face;
   }
   nextSample=0;
  }
  void Sample(){
   if(!host||!host.Ready)return;
   if(sampled==null||Time.unscaledTime>=nextSample){
    sampled=host.City.Gateway.Snapshot();nextSample=Time.unscaledTime+.1f;
    buttons.Clear();hudTexts.Clear();
    bool originalHud=layer.parent==host.Hud.transform;
    layer.parent.GetComponentsInChildren<Button>(originalHud,buttons);
    layer.parent.GetComponentsInChildren<Text>(originalHud,hudTexts);
   }
  }
  void LateUpdate(){
   Sample();if(sampled==null)return;
   bool investigating=sampled.ChapterThree.InvestigationEndsUtcTicks>host.City.Clock.UtcTicks;
   ObservedPhase=investigating?"investigating":sampled.March.Phase;
   if(observed&&lastPhase!="idle"&&sampled.March.Phase=="idle"){
    string reward=host.Reward(lastPendingWood,lastPendingStone);
    host.Hud.Feedback.Put((host.English?"Expedition returned from ":"Expedición de regreso de ")+
     ValoriaJourneyGuidance.Name(lastTarget,host.English)+(reward.Length>0?" · "+reward:""));
   }
   if(observed&&sampled.ChapterProgress.TrainedArchers>lastTraining)
    host.Hud.Feedback.Put((sampled.ChapterProgress.TrainedArchers-lastTraining)+(host.English?" archers trained and available.":" arqueros entrenados y disponibles."));
   lastPhase=sampled.March.Phase;lastTarget=sampled.March.TargetId;
   lastPendingWood=sampled.March.PendingWood;lastPendingStone=sampled.March.PendingStone;
   lastTraining=sampled.ChapterProgress.TrainedArchers;observed=true;
  }
  Rect Bounds(RectTransform r){
   r.GetWorldCorners(corners);var a=layer.InverseTransformPoint(corners[0]);var b=layer.InverseTransformPoint(corners[2]);
   return Rect.MinMaxRect(a.x,a.y,b.x,b.y);
  }
  Rect FreeArea(float scale){
   // Read the final actual HUD rectangles WITHOUT recursively forcing canvas rebuilds.
   var free=layer.rect;
   foreach(var header in headers)
    if(header&&header.gameObject.activeInHierarchy)free.yMax=Mathf.Min(free.yMax,Bounds(header).yMin);
   var group=objective?objective.GetComponent<CanvasGroup>():null;
   if(objective&&objective.gameObject.activeInHierarchy&&(!group||group.alpha>.1f))free.yMax=Mathf.Min(free.yMax,Bounds(objective).yMin);
   if(navigation&&navigation.gameObject.activeInHierarchy)
    free.yMin=Mathf.Max(free.yMin,Bounds(navigation).yMax);
   if(vigilantAccess&&vigilantAccess.gameObject.activeInHierarchy)free.yMin=Mathf.Max(free.yMin,Bounds(vigilantAccess).yMax);
   if(scoutAccess&&scoutAccess.gameObject.activeInHierarchy)free.yMin=Mathf.Max(free.yMin,Bounds(scoutAccess).yMax);
   // Include the full caption below each standard, above shortcuts and navigation.
   free.xMin+=98*scale;free.xMax-=98*scale;free.yMin+=100*scale;free.yMax-=34*scale;
   return free;
  }
  Vector2 Project(Vector3 world){
   var p=host.WorldCamera.WorldToViewportPoint(world);var r=layer.rect;
   return new Vector2(r.xMin+p.x*r.width,r.yMin+p.y*r.height);
  }
  static Vector2 Clamp(Vector2 p,Rect r)=>new Vector2(Mathf.Clamp(p.x,r.xMin,r.xMax),Mathf.Clamp(p.y,r.yMin,r.yMax));
  void OccupiedAreas(){
   occupied.Clear();
   foreach(var button in buttons){
    if(!button||!button.gameObject.activeInHierarchy||button.transform.IsChildOf(layer))continue;
    if(button.GetComponentsInParent<CanvasGroup>().Any(g=>g.alpha<.1f))continue;
    occupied.Add(Bounds((RectTransform)button.transform));
   }
   foreach(var text in hudTexts){
    if(!text||!text.isActiveAndEnabled||text.transform.IsChildOf(layer)||
       (layer.parent==host.Hud.transform && !(text is RoyalText))||
       string.IsNullOrEmpty(text.text)||text.text.Length>9||!text.text.Contains(":"))continue;
    if(text.GetComponentsInParent<CanvasGroup>().Any(g=>g.alpha<.1f))continue;
    // The existing world node timers also remain readable underneath their buttons.
    var r=Bounds(text.rectTransform);r.xMin-=7;r.xMax+=7;r.yMin-=7;r.yMax+=7;occupied.Add(r);
   }
  }
  static Rect MarkerFootprint(Vector2 p,float scale)=>
   Rect.MinMaxRect(p.x-96*scale,p.y-90*scale,p.x+96*scale,p.y+31*scale);
  float PlacementPenalty(Vector2 candidate,float scale,int index){
   var footprint=MarkerFootprint(candidate,scale);
   float penalty=0;
   foreach(var r in occupied)if(footprint.Overlaps(r))
    penalty+=(Mathf.Min(footprint.xMax,r.xMax)-Mathf.Max(footprint.xMin,r.xMin))*
     (Mathf.Min(footprint.yMax,r.yMax)-Mathf.Max(footprint.yMin,r.yMin));
   for(int j=0;j<index;j++)if(active[j]&&footprint.Overlaps(MarkerFootprint(placed[j],scale)))
    penalty+=1000000f;
   return penalty;
  }
  static void AddPlacementAxis(List<float> axis,float value,float min,float max){
   value=Mathf.Clamp(value,min,max);
   if(!axis.Contains(value))axis.Add(value);
  }
  void CollectPlacementEdges(Rect obstacle,Rect free,float scale){
   // The full marker, caption and direction arrow fit inside MarkerFootprint.
   // One extra unit leaves clearance when touching an obstacle's edge.
   AddPlacementAxis(placementXs,obstacle.xMin-97*scale,free.xMin,free.xMax);
   AddPlacementAxis(placementXs,obstacle.xMax+97*scale,free.xMin,free.xMax);
   AddPlacementAxis(placementYs,obstacle.yMin-32*scale,free.yMin,free.yMax);
   AddPlacementAxis(placementYs,obstacle.yMax+91*scale,free.yMin,free.yMax);
  }
  Vector2 Place(Vector2 actual,Rect free,float scale,int index){
   var origin=Clamp(actual,free);var best=origin;float bestPenalty=float.MaxValue;
   // Keep the existing near-marker preferences when they already fit.
   foreach(var offset in Offsets){
    var candidate=Clamp(origin+offset*scale,free);
    float penalty=PlacementPenalty(candidate,scale,index);
    if(penalty==0)return candidate;
    if(penalty<bestPenalty){best=candidate;bestPenalty=penalty;}
   }
   // A narrow landscape strip can collapse every vertical offset and leave
   // the third caption covering the first. Search actual free-area boundaries
   // and the edges of live controls and earlier marker footprints, not a
   // larger hard-coded camera offset. Reuse lists; do not resize or hide art.
   placementXs.Clear();placementYs.Clear();
   placementXs.Add(origin.x);placementXs.Add(free.xMin);placementXs.Add(free.xMax);
   placementYs.Add(origin.y);placementYs.Add(free.yMin);placementYs.Add(free.yMax);
   foreach(var obstacle in occupied)CollectPlacementEdges(obstacle,free,scale);
   for(int j=0;j<index;j++)if(active[j])CollectPlacementEdges(MarkerFootprint(placed[j],scale),free,scale);
   float closest=float.MaxValue;
   foreach(float x in placementXs)foreach(float y in placementYs){
    var candidate=new Vector2(x,y);
    float distance=(candidate-origin).sqrMagnitude;
    if(distance<closest&&PlacementPenalty(candidate,scale,index)==0){best=candidate;closest=distance;}
   }
   // If the actual HUD leaves no legal placement, keep the old least-penalty
   // fallback visible; the native legibility gate must still reject overlap.
   return best;
  }
  public void SynchronizeForCamera(){
   if(projecting||!layer||!host||!host.Ready)return;
   projecting=true;
   try{
    Sample();if(sampled==null)return;
    bool investigation=sampled.ChapterThree.InvestigationEndsUtcTicks>host.City.Clock.UtcTicks;
    investigationMarch.Route=sampled.ChapterThree.InvestigationRoute;
    investigationMarch.PhaseEndsUtcTicks=sampled.ChapterThree.InvestigationEndsUtcTicks;
    operations[0]=investigation?investigationMarch:sampled.March;
    operations[1]=operations[2]=null;
    if(investigation){int k=1;foreach(var m in MarchCapacityRules.WorldMarches(sampled))if(m.Phase!="idle"&&k<3)operations[k++]=m;}
    else if(sampled.ExtraMarches!=null)for(int i=0;i<Math.Min(2,sampled.ExtraMarches.Count);i++)operations[i+1]=sampled.ExtraMarches[i];
    if(!host.InWorld || ((operations[0]==null||operations[0].Phase=="idle") &&
       (operations[1]==null||operations[1].Phase=="idle") && (operations[2]==null||operations[2].Phase=="idle"))){
     for(int i=0;i<3;i++){
      active[i]=false;
      if(standards[i].gameObject.activeSelf)standards[i].gameObject.SetActive(false);
      if(routes[i].gameObject.activeSelf)routes[i].gameObject.SetActive(false);
     }
     return;
    }
    var canvas=layer.GetComponentInParent<Canvas>();float scale=Mathf.Clamp(.70f/Mathf.Max(.1f,canvas.scaleFactor),.70f,1.60f);
    var free=FreeArea(scale);OccupiedAreas();var origin=host.FindTarget("valoria-map-city");
    for(int i=0;i<3;i++){
     var m=operations[i];var target=m==null?null:host.FindTarget(m.TargetId);
     active[i]=host.InWorld&&m!=null&&m.Phase!="idle"&&origin&&target&&free.width>0&&free.height>0;
     // Movement and ETA remain authoritative, but the player's map
     // must not show dotted yellow/cyan route strokes.
     standards[i].gameObject.SetActive(active[i]);routes[i].gameObject.SetActive(false);
     if(!active[i])continue;
     var a=origin.transform.position;var b=target.transform.position;
     float fraction=m.Phase=="gathering"?1:m.Phase=="investigating"?
      Mathf.Clamp01((float)((host.City.Clock.UtcTicks-(m.PhaseEndsUtcTicks-TimeSpan.FromMinutes(20).Ticks))/(double)TimeSpan.TicksPerSecond/SliceRules.TravelSeconds)):
      (float)ZoneOneGatewayHost.TravelFraction(host.City.Clock.UtcTicks,m.PhaseEndsUtcTicks,SliceRules.TravelSeconds);
     if(m.Phase=="returning")fraction=1-fraction;
     var position=RoutePosition(m,a,b,fraction)+Vector3.up*3;
     if(i==0)ObservedPosition=position;
     var actual=Project(position);placed[i]=Place(actual,free,scale,i);
     standards[i].anchoredPosition=placed[i];standards[i].localScale=Vector3.one*scale;
     long seconds=Math.Max(0,(m.PhaseEndsUtcTicks-host.City.Clock.UtcTicks)/TimeSpan.TicksPerSecond);
     string hero=PartyCaption(m,host.English);
     if(labelSeconds[i]!=seconds||labelTroops[i]!=m.Troops.Total||labelHeroes[i]!=hero||labelPhases[i]!=m.Phase||labelEnglish[i]!=host.English){
      labels[i].Put(hero+"\n"+(m.Phase=="investigating"?(host.English?"Fissure":"Fisura"):m.Troops.Total+(host.English?" troops":" tropas"))+" · "+
       (seconds/60)+":"+(seconds%60).ToString("00"));
      labelSeconds[i]=seconds;labelTroops[i]=m.Troops.Total;labelHeroes[i]=hero;labelPhases[i]=m.Phase;labelEnglish[i]=host.English;
     }
     bool outside=!free.Contains(actual)||(actual-placed[i]).sqrMagnitude>16f*scale*scale;arrows[i].gameObject.SetActive(outside);
     if(outside){var d=actual-placed[i];arrows[i].rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);}
     for(int j=0;j<25;j++)points[i][j]=Project(RoutePosition(m,a,b,j/24f)+Vector3.up*1.5f);
     routes[i].Clip=Rect.MinMaxRect(free.xMin-70*scale,free.yMin-85*scale,free.xMax+70*scale,free.yMax+25*scale);
     routes[i].SetPoints(points[i]);
    }
   }finally{projecting=false;}
  }
  static string PartyCaption(MarchState march,bool english){
   var slots=march.HeroIds;
   if(slots!=null && slots.Count>0){
    int aldric=slots.IndexOf("aldric"),lyra=slots.IndexOf("lyra");
    if(aldric>=0 && lyra>=0)return aldric<lyra?"Aldric + Lyra":"Lyra + Aldric";
    if(aldric>=0)return "Aldric";
    if(lyra>=0)return "Lyra";
   }else{
    // Older serialized marches carry only the original resolver key.
    if(march.HeroId=="aldric+lyra")return "Aldric + Lyra";
    if(march.HeroId=="aldric")return "Aldric";
    if(march.HeroId=="lyra")return "Lyra";
   }
   return english?"No hero":"Sin héroe";
  }
  static Vector3 RoutePosition(MarchState march,Vector3 from,Vector3 to,float t){
   var route=march.Route;if(route==null||route.Count<2)return Vector3.Lerp(from,to,t);
   float total=0;for(int i=1;i<route.Count;i++)total+=Vector3.Distance(Point(route[i-1]),Point(route[i]));
   float remaining=Mathf.Clamp01(t)*total;
   for(int i=1;i<route.Count;i++){var a=Point(route[i-1]);var b=Point(route[i]);float length=Vector3.Distance(a,b);if(remaining<=length)return Vector3.Lerp(a,b,length>0?remaining/length:0);remaining-=length;}
   return Point(route[route.Count-1]);
  }
  static Vector3 Point(WorldRoutePoint p)=>new Vector3(p.X,p.Y,p.Z);
  void OnDestroy(){Canvas.willRenderCanvases-=SynchronizeForCamera;if(layer)Destroy(layer.gameObject);}
 }
 public sealed class ValoriaMarchRouteGraphic:MaskableGraphic {
  Vector2[] points=Array.Empty<Vector2>();
  public Rect Clip;
  public void SetPoints(Vector2[] value){points=value??Array.Empty<Vector2>();SetVerticesDirty();}
  static bool Edge(float p,float q,ref float min,ref float max){
   if(Mathf.Abs(p)<.00001f)return q>=0;
   float r=q/p;if(p<0){if(r>max)return false;min=Mathf.Max(min,r);}else{if(r<min)return false;max=Mathf.Min(max,r);}return true;
  }
  bool Visible(ref Vector2 a,ref Vector2 b){
   var d=b-a;float min=0,max=1;
   if(!Edge(-d.x,a.x-Clip.xMin,ref min,ref max)||!Edge(d.x,Clip.xMax-a.x,ref min,ref max)||
      !Edge(-d.y,a.y-Clip.yMin,ref min,ref max)||!Edge(d.y,Clip.yMax-a.y,ref min,ref max))return false;
   var start=a;a=start+d*min;b=start+d*max;return true;
  }
  protected override void OnPopulateMesh(VertexHelper vh){
   vh.Clear();float half=Mathf.Clamp(1.2f/Mathf.Max(.1f,canvas?canvas.scaleFactor:1f),1.2f,3f);
   for(int i=1;i<points.Length;i++){
    if((i&1)==0)continue;
    var a=points[i-1];var b=points[i];if(!Visible(ref a,ref b))continue;
    var delta=b-a;if(delta.sqrMagnitude<.01f)continue;
    var n=new Vector2(-delta.y,delta.x).normalized*half;int start=vh.currentVertCount;
    vh.AddVert(a-n,color,Vector2.zero);vh.AddVert(a+n,color,Vector2.zero);vh.AddVert(b+n,color,Vector2.zero);vh.AddVert(b-n,color,Vector2.zero);
    vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
   }
  }
 }
}
