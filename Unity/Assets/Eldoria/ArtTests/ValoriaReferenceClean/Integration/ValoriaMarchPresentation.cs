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
  readonly ValoriaExpeditionLight[] signals=new ValoriaExpeditionLight[3];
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
    // Keep every ornament inside the same MarkerFootprint as the clock
    // and slot number. Never add interactive surfaces to the world map.
    var wing=CreateRect("Expedition / company and result",marker,layer.gameObject.layer);
    wing.sizeDelta=new Vector2(184,120);wing.anchoredPosition=new Vector2(0,-30);
    signals[i]=wing.gameObject.AddComponent<ValoriaExpeditionLight>();
    signals[i].raycastTarget=false;
    var cloud=CreateRect("Expedition / ground sparks",layer,layer.gameObject.layer);
    cloud.sizeDelta=new Vector2(162,162);cloud.SetAsFirstSibling();
    var dust=cloud.gameObject.AddComponent<ValoriaArrivalDust>();
    dust.raycastTarget=false;dust.enabled=false;signals[i].Dust=dust;
    for(int side=0;side<2;side++){
     var seat=CreateRect("Company portrait "+side,wing,wing.gameObject.layer);
     seat.sizeDelta=new Vector2(40,40);
     seat.anchoredPosition=new Vector2(side==0?-65:68,30);
     var portrait=seat.gameObject.AddComponent<Image>();
     portrait.raycastTarget=false;portrait.enabled=false;portrait.preserveAspect=true;
     signals[i].Seats[side]=portrait;
    }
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
  internal Vector2 Project(Vector3 world){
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
      active[i]=false;signals[i].Forget();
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
     if(!active[i]){signals[i].Forget();continue;}
     var a=origin.transform.position;var b=target.transform.position;
     float fraction=m.Phase=="gathering"?1:m.Phase=="investigating"?
      Mathf.Clamp01((float)((host.City.Clock.UtcTicks-(m.PhaseEndsUtcTicks-TimeSpan.FromMinutes(20).Ticks))/(double)TimeSpan.TicksPerSecond/SliceRules.TravelSeconds)):
      (float)ZoneOneGatewayHost.TravelFraction(host.City.Clock.UtcTicks,m.PhaseEndsUtcTicks,SliceRules.TravelSeconds);
     if(m.Phase=="returning")fraction=1-fraction;
     signals[i].Observe(m,sampled.LastBattleReport,host.City.Clock.UtcTicks,fraction);
     signals[i].Follow(this,b+Vector3.up*3,scale,free,occupied);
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
 // An optional company portrait and travelling glints on the existing standard.
 // Rendering never owns a troop, order, reward or timer.
 public sealed class ValoriaExpeditionLight:MaskableGraphic {
  public readonly Image[] Seats=new Image[2];
  public ValoriaArrivalDust Dust;
  public void Follow(ValoriaMarchPresentation owner,Vector3 targetPoint,float scale,Rect free,List<Rect> occupied){
   if(burstUntil<=Time.unscaledTime){Dust.enabled=false;return;}
   // Frame an actual projected impact only when there is space. The
   // company's smaller trim still works for off-screen encounters.
   var point=owner.Project(targetPoint);
   float radius=81f*scale;
   var area=Rect.MinMaxRect(point.x-radius,point.y-radius,point.x+radius,point.y+radius);
   if(area.xMin<free.xMin-96f*scale||area.xMax>free.xMax+96f*scale||
      area.yMin<free.yMin-92f*scale||area.yMax>free.yMax+31f*scale){
    Dust.enabled=false;return;
   }
   foreach(var obstacle in occupied)
    if(obstacle.Overlaps(area)){Dust.enabled=false;return;}
   Dust.rectTransform.anchoredPosition=point;
   Dust.rectTransform.localScale=Vector3.one*scale;
   Dust.Show(reply,burstUntil);
  }
  string target,operation,phase,lead,support;
  long end;
  float progress,burstUntil,nextFrame;
  Color reply;
  static readonly Color Brass=new Color(1f,.76f,.37f,.97f);
  static readonly Color Cold=new Color(.40f,.87f,.95f,.97f);
  static readonly Color Border=new Color(.15f,.08f,.04f,1f);
  public void Forget(){
   target=operation=phase=null;Dust.enabled=false;
   burstUntil=0;
  }
  static string Hero(MarchState m,int index){
   if(m.HeroIds!=null && m.HeroIds.Count>0)
    return index<m.HeroIds.Count?m.HeroIds[index]:null;
   if(m.HeroId=="aldric+lyra")return index==0?"aldric":"lyra";
   return index==0?m.HeroId:null;
  }
  void Paint(int side,string key){
   if(side==0)lead=key;else support=key;
   var portrait=Seats[side];
   portrait.sprite=RoyalGoldV41SourceArt.PaintedHero(key);
   portrait.enabled=portrait.sprite!=null;
  }
  public void Observe(MarchState m,BattleReportState report,long now,float fraction){
   // LocalGateway sets the return deadline relative to the outbound due
   // time. Require the exact same journey, a freshly witnessed reversal
   // and its own matching report. Loading an old save can't replay a win.
   bool same=target==m.TargetId && operation==m.MarchId;
   if(!same||phase!=m.Phase)burstUntil=0;
   if(same && phase=="outbound" && m.Phase=="returning" &&
      m.PhaseEndsUtcTicks-end==TimeSpan.FromSeconds(SliceRules.TravelSeconds).Ticks &&
      now>=end && now-end<TimeSpan.TicksPerSecond && report!=null &&
      report.TargetId==m.TargetId && report.HeroId==m.HeroId && report.Troops==m.Troops.Total){
    reply=report.VersionedOutcome!=null && report.VersionedOutcome.Outcome=="draw"?
     new Color(.83f,.65f,1f,1f):report.Won?new Color(1f,.84f,.39f,1f):new Color(1f,.38f,.19f,1f);
    burstUntil=Time.unscaledTime+1.55f;
   }
   target=m.TargetId;operation=m.MarchId;phase=m.Phase;end=m.PhaseEndsUtcTicks;
   progress=Mathf.Clamp01(phase=="returning"?1-fraction:fraction);
   var first=Hero(m,0);var second=Hero(m,1);
   if(first!=lead)Paint(0,first);
   if(second!=support)Paint(1,second);
   if(Time.unscaledTime>=nextFrame){
    nextFrame=Time.unscaledTime+1f/20f;SetVerticesDirty();
   }
  }
  static void Panel(VertexHelper vh,Vector2 c,float halfW,float halfH,Color col){
   if(halfW<=0f||halfH<=0f)return;
   int n=vh.currentVertCount;
   vh.AddVert(c+new Vector2(-halfW,-halfH),col,Vector2.zero);
   vh.AddVert(c+new Vector2(halfW,-halfH),col,Vector2.right);
   vh.AddVert(c+new Vector2(halfW,halfH),col,Vector2.one);
   vh.AddVert(c+new Vector2(-halfW,halfH),col,Vector2.up);
   vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
  }
  internal static void Glint(VertexHelper vh,Vector2 c,float radius,Color col){
   int n=vh.currentVertCount;
   var fade=col;fade.a=0f;
   vh.AddVert(c,col,Vector2.zero);
   vh.AddVert(c+Vector2.left*radius,fade,Vector2.zero);
   vh.AddVert(c+Vector2.up*radius*.63f,fade,Vector2.zero);
   vh.AddVert(c+Vector2.right*radius,fade,Vector2.zero);
   vh.AddVert(c+Vector2.down*radius*.63f,fade,Vector2.zero);
   for(int i=0;i<4;i++)vh.AddTriangle(n,n+1+i,n+1+(i+1)%4);
  }
  protected override void OnPopulateMesh(VertexHelper vh){
   vh.Clear();if(phase==null)return;
   var origin=rectTransform.rect.center+Vector2.up*30f;
   float t=Time.unscaledTime;
   bool inbound=phase=="returning";
   float burst=Mathf.Clamp01((burstUntil-t)/1.55f);
   var colour=Color.Lerp(inbound?Cold:Brass,reply,burst);
   for(int i=0;i<2;i++){
    if(!Seats[i]||!Seats[i].enabled)continue;
    var c=origin+new Vector2(i==0?-65f:68f,0f);
    Panel(vh,c,23f,23f,Border);
    Panel(vh,c,22f,22f,colour);
    Panel(vh,c,21f,21f,Color.black);
    Glint(vh,c+new Vector2(17f*Mathf.Sin(t*1.6f+i),21f),5f,colour);
   }
   // Animated gold/cyan trim follows the authoritative travel fraction.
   // Stationary work and investigation retain their real clock caption.
   if(phase=="outbound"||inbound){
    var basePoint=origin+new Vector2(0,-89f);
    Panel(vh,basePoint,86f,.9f,Border);
    float dir=inbound?-1f:1f;
    Panel(vh,basePoint+new Vector2((progress-1f)*84f*dir,0),84f*progress,.8f,colour);
    Glint(vh,basePoint+new Vector2((2f*progress-1f)*84f*dir,0),1.5f,Color.white);
   }
   if(burst<=0f)return;
   // Brief scattering over the top and bottom trim. The direction
   // arrow, numeral and troop/ETA lettering stay unobstructed.
   for(int i=0;i<24;i++){
    float life=Mathf.Clamp01((1f-burst)*1.6f-(i%6)*.08f);
    if(life<=0f||life>=1f)continue;
    float x=(i%2==0?1f:-1f)*(35f+49f*(1f-(1f-life)*(1f-life)));
    float y=(i%4<2?1f:-1f)*(22f+3f*Mathf.Sin(i+life*4f));
    var fire=Color.Lerp(reply,Color.white,.52f*burst);
    fire.a=Mathf.Sin(Mathf.PI*life);
    Glint(vh,origin+new Vector2(x,y),6f*(1f-life)+1f,fire);
   }
  }
 }
 // A single, short-lived mesh below the standard and every HUD panel.
 // Paths are ballistic in screen space; the origin follows the map camera.
 public sealed class ValoriaArrivalDust:MaskableGraphic {
  Color lightColour;
  float until,nextFrame;
  public void Show(Color tint,float expires){
   lightColour=tint;until=expires;
   if(!enabled)enabled=true;
   if(Time.unscaledTime<nextFrame)return;
   nextFrame=Time.unscaledTime+1f/30f;
   SetVerticesDirty();
  }
  protected override void OnPopulateMesh(VertexHelper vh){
   vh.Clear();
   float elapsed=1.55f-(until-Time.unscaledTime);
   if(elapsed<0||elapsed>=1.55f)return;
   var center=rectTransform.rect.center;
   for(int i=0;i<36;i++){
    float age=elapsed-.017f*(i%9);
    if(age<=0)continue;
    float angle=i*2.399963f;
    float energy=.63f+.37f*Mathf.Sin(3.1f+i*1.04f);
    float duration=.57f+.74f*energy;
    float u=age/duration;
    if(u>=1f)continue;
    float range=61f*(.57f+.43f*energy)*u;
    var arc=new Vector2(Mathf.Sin(angle)*range,
     Mathf.Cos(angle)*range*.37f+4f*u*(1f-u)*energy*52f);
    var tint=Color.Lerp(Color.white,lightColour,Mathf.Clamp01(3f*u));
    tint.a=.93f*(1f-u*u);
    ValoriaExpeditionLight.Glint(vh,center+arc,(1f-u)*6f+1f,tint);
   }
  }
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
