using System;
using System.Collections.Generic;
using Eldoria.Domain;
using Eldoria.Application;

namespace Eldoria.UI.RoyalGold {
 /// <summary>Reads the existing state and requests gateway commands. No persistence, clock advancement or profile selection.</summary>
 public sealed class ExistingSliceBinding:IRoyalSession {
  readonly ICommandGateway gateway; readonly IClock clock; readonly bool test;
  readonly HashSet<string> submitted=new HashSet<string>(); readonly Queue<string> recent=new Queue<string>(); bool submitting;
  sealed class DisplayedOffer { public string Selection, Terms; public bool English; public Func<PlayerState,bool> ExternalGatherStillValid; }
  readonly Dictionary<string,DisplayedOffer> displayed=new Dictionary<string,DisplayedOffer>();
  readonly Queue<string> displayedOrder=new Queue<string>();
  static string Terms(RoyalBuilding b)=>b==null?"":b.Level+"|"+b.Costs+"|"+b.Time+"|"+b.Function+"|"+b.Result+"|"+b.Action?.Kind+"|"+b.Action?.Target;
  void RememberDisplayedOffer(string id,DisplayedOffer offer){
   displayed[id]=offer;displayedOrder.Enqueue(id);
   while(displayedOrder.Count>64)displayed.Remove(displayedOrder.Dequeue());
  }
  static bool SameGatherSite(WorldResourceLocation a,WorldResourceLocation b){
   if(a==null||b==null)return a==b;
   return a.TargetId==b.TargetId&&a.SiteId==b.SiteId&&a.Generation==b.Generation&&
    a.ResourceKind==b.ResourceKind&&a.Level==b.Level&&a.Capacity==b.Capacity&&a.Remaining==b.Remaining&&
    a.X==b.X&&a.Y==b.Y&&a.Z==b.Z&&a.RespawnUtcTicks==b.RespawnUtcTicks&&a.DepletedUtcTicks==b.DepletedUtcTicks;
  }
  // Resource cards projected by the integrated world are not produced by
  // Building(). Register the exact rendered offer, never a new command ID.
  // A passive revision may be refreshed only if the selected node, quantity,
  // identity and authoritative availability are unchanged.
  public void RememberWorldGatherOffer(RoyalAction offer,PlayerState shown,bool en,Func<PlayerState,bool> stillEnabled){
   if(offer==null||shown==null||stillEnabled==null||!offer.Enabled||offer.Kind!="Gather"||offer.Revision!=shown.Revision)return;
   string target=offer.Target,kind=LocalGateway.ResourceKind(shown,target);
   if(kind!="wood"&&kind!="stone")return;
   int remaining=LocalGateway.ResourceRemaining(shown,target);
   if(remaining<=0)return;
   var site=shown.WorldResourceLocations?.Find(x=>x!=null&&x.TargetId==target)?.Copy();
   string actor=shown.PlayerId,realm=shown.RealmId,worldId=shown.WorldId;
   RememberDisplayedOffer(offer.Id,new DisplayedOffer{Selection=target,English=en,
    ExternalGatherStillValid=current=>current!=null&&current.PlayerId==actor&&current.RealmId==realm&&current.WorldId==worldId&&
     LocalGateway.ResourceKind(current,target)==kind&&LocalGateway.ResourceRemaining(current,target)==remaining&&
     SameGatherSite(site,current.WorldResourceLocations?.Find(x=>x!=null&&x.TargetId==target))&&stillEnabled(current)});
  }
  string observedRecruitment="";int observedRecruitCount,completedRecruitCount;long completionShownUntil;
  public ExistingSliceBinding(ICommandGateway gateway,IClock clock,bool test=false){this.gateway=gateway??throw new ArgumentNullException(nameof(gateway));this.clock=clock??throw new ArgumentNullException(nameof(clock));this.test=test;}
  public RoyalSnapshot Read(string selection,bool en){
   var s=gateway.Snapshot(); if(s==null)throw new InvalidOperationException("PlayerState unavailable"); var p=SliceRules.TotalPower(s);
   var d=new RoyalSnapshot{Revision=s.Revision,Wood=s.Resources.Wood,Stone=s.Resources.Stone,Food=s.Resources.Food,Power=p.Total,
    BastionLevel=s.BastionLevel,Available=s.Available.Total,Wounded=s.Wounded.Total,Prepared=s.PreparedTroops.Total,HeroPower=p.Heroes+(s.ChapterThree.LyraRecruited?1278:0),
    Hero=s.PreparedHeroId=="aldric"?"Sir Aldric":s.PreparedHeroId,IsTest=test,Profile=SliceContentProfiles.ActiveRuntimeProfile,
    Chapter=L(en,"BASTIÓN ","BASTION ")+(s.BastionLevel<=1?"I":s.BastionLevel==2?"II":s.BastionLevel==3?"III":s.BastionLevel==4?"IV":"V"),March=MarchText(s,en)};
   if(s.ChapterThree.LyraRecruited)d.Hero="Sir Aldric · Lyra ("+s.ChapterThree.LyraXp+" XP)";
   d.ShowFood=s.BastionLevel>=3;
   ObserveRecruitment(s);Mission(s,d,en); d.Building=Building(s,selection,en);
   if(d.Building?.Action!=null)RememberDisplayedOffer(d.Building.Action.Id,new DisplayedOffer{Selection=selection,English=en,Terms=Terms(d.Building)});
   return d;
  }
  public RoyalResult Submit(RoyalAction offer){
   if(offer==null||!offer.Enabled||string.IsNullOrEmpty(offer.Kind))return new RoyalResult(false,"Acción no disponible / Action unavailable");
   if(submitting||submitted.Contains(offer.Id))return new RoyalResult(false,"Solicitud ya enviada / Already submitted");
   var current=gateway.Snapshot();
   if(current.Revision!=offer.Revision){
    // Passive production may advance the revision while a player reads the
    // card. Revalidate the displayed price/action, never silently buy a new tier.
    if(!displayed.TryGetValue(offer.Id,out var shown))return new RoyalResult(false,"Actualiza la selección antes de continuar / Refresh the selection to continue");
    if(shown.ExternalGatherStillValid!=null){
     if(offer.Kind!="Gather"||offer.Target!=shown.Selection||!shown.ExternalGatherStillValid(current))
      return new RoyalResult(false,L(shown.English,"La acción ha cambiado. Revisa la selección.","The action has changed. Review the selection."));
    }else{
     var fresh=Building(current,shown.Selection,shown.English);
     if(fresh?.Action==null||!fresh.Action.Enabled||Terms(fresh)!=shown.Terms)
      return new RoyalResult(false,!string.IsNullOrEmpty(fresh?.Requirements)?fresh.Requirements:L(shown.English,"La acción ha cambiado. Revisa la selección.","The action has changed. Review the selection."));
    }
   }
   submitting=true; submitted.Add(offer.Id); recent.Enqueue(offer.Id); while(recent.Count>64)submitted.Remove(recent.Dequeue());
   try{var r=gateway.Execute(new GameCommand("royal-ui:"+offer.Id,current.PlayerId,offer.Kind,offer.Target,current.Revision));return new RoyalResult(r.Ok,r.Message);}finally{submitting=false;}
  }
  static string L(bool en,string es,string eg)=>RoyalFormatting.L(en,es,eg);
  // Read the same V2 rates that LocalGateway actually credits; the previous
  // level/second label overstated stone, wood and food production in Unity.
  static string V2ProductionLabel(string resource,int level,bool en){
   decimal perSecond=EconomyProductionV2.Rate(resource,level)/(decimal)EconomyProductionV2.Scale;
   var culture=en?System.Globalization.CultureInfo.InvariantCulture:System.Globalization.CultureInfo.GetCultureInfo("es-ES");
   string label=resource=="stone"?L(en," piedra/s"," stone/s"):resource=="food"?L(en," comida/s"," food/s"):L(en," madera/s"," wood/s");
   return perSecond.ToString("0.##",culture)+label;
  }
  void ObserveRecruitment(PlayerState s){
   // A completion message follows an observed, completed gateway task. Reloading never grants troops or invents a result.
   if(s.RecruitmentCompletesUtcTicks>0){observedRecruitment=s.RecruitmentTaskId??"";observedRecruitCount=s.PendingRecruitArchers;completionShownUntil=0;}
   else if(observedRecruitment.Length>0){
    if(s.CompletedTaskIds.Contains(observedRecruitment)){completedRecruitCount=observedRecruitCount;completionShownUntil=clock.UtcTicks+TimeSpan.FromSeconds(12).Ticks;}
    observedRecruitment="";
   }
  }
  string MarchText(PlayerState s,bool en){
   if(s.ChapterThree.InvestigationEndsUtcTicks>clock.UtcTicks)return L(en,"Aldric · Investigando la fisura · ","Aldric · Investigating the fissure · ")+RoyalFormatting.Remaining(s.ChapterThree.InvestigationEndsUtcTicks,clock.UtcTicks,en);
   string phase=s.March.Phase??"idle",label;
   switch(phase){case "outbound":label=L(en,"En marcha","Outbound");break;case "gathering":label=L(en,"Recolectando","Gathering");break;case "returning":label=L(en,"Regresando","Returning");break;default:label=L(en,"Marcha disponible","March ready");break;}
   return label+(phase=="idle"?"":" · "+TargetName(s.March.TargetId,en)+" · "+RoyalFormatting.Remaining(s.March.PhaseEndsUtcTicks,clock.UtcTicks,en));
  }
  static string TargetName(string id,bool en){switch(id){case "ash-stalker-valoria":return L(en,"Acechador de Ceniza","Ash Stalker");case "meat-valoria":return L(en,"Reserva de carne","Meat reserve");case "hunt-wolf":return L(en,"Lobos cenicientos","Ash wolves");case "hunt-boar":return L(en,"Jabalí de roca","Rock boar");case "fissure-valoria":return L(en,"Fisura","Fissure");case "forest-valoria":return L(en,"Bosque","Forest");case "quarry-valoria":return L(en,"Cantera","Quarry");case "corrupt-scout":return L(en,"Ruta corrupta","Corrupted route");case "engendro-valoria":return L(en,"Engendro","Spawn");default:return L(en,"Valoria","Valoria");}}
  static void Mission(PlayerState s,RoyalSnapshot d,bool en){
   var p=s.ChapterProgress; string key=SliceRules.CurrentObjectiveKey(s); int done=0,total=1; string title;
   switch(key){
    case "b1.build-sawmill":title=L(en,"Construye el aserradero","Build the sawmill");done=s.SawmillLevel;break;
    case "b1.gather-wood":title=L(en,"Reúne madera para Valoria","Gather wood for Valoria");done=p?.GatheredWood??0;total=SliceContentProfiles.Active.Chapter1GatherWood;break;
    case "b1.gather-stone":title=L(en,"Reúne piedra para el Bastión","Gather stone for the Bastion");done=p?.GatheredStone??0;total=SliceContentProfiles.Active.Chapter1GatherStone;break;
    case "b1.clear-route":title=L(en,"Despeja la ruta corrupta","Clear the corrupted route");break;
    case "b1.return":title=L(en,"Regresa a Valoria","Return to Valoria");break;
    case "b1.ascend":title=L(en,"Mejora el Bastión a nivel II","Upgrade the Bastion to level II");break;
    case "b2.build-barracks":title=L(en,"Construye el cuartel","Build the barracks");done=s.BarracksLevel;break;
    case "b2.train-archers":title=L(en,"Entrena arqueros","Train archers");done=p?.TrainedArchers??0;total=SliceContentProfiles.Active.Chapter2TrainArchers;break;
    case "b2.prepare-march":title=L(en,"Prepara y confirma la marcha","Prepare and confirm the march");break;
    case "b2.raise-expedition-power":title=L(en,"Refuerza la expedición","Strengthen the expedition");done=p?.ConfirmedExpeditionPower??0;total=SliceContentProfiles.Active.Chapter2ExpeditionPower;break;
    case "b2.defeat-engendro":title=L(en,"Derrota al Engendro","Defeat the Spawn");break;
    case "b2.complete":title=L(en,"Eleva el Bastión a nivel III","Upgrade the Bastion to level III");break;
    case "b3.granary":title=L(en,"Construye el Granero","Build the Granary");break;
    case "b3.food":title=L(en,"Reúne 500 comida","Gather 500 food");done=s.Resources.Food;total=500;break;
    case "b3.hunt":title=L(en,"Completa dos cacerías","Complete two hunts");done=s.ChapterThree.Hunts;total=2;break;
    case "b3.investigate":title=L(en,"Investiga la fisura","Investigate the fissure");break;
    case "b3.lyra":title=L(en,"Investiga las huellas humanas","Investigate the human tracks");break;
    case "b3.fissure":title=L(en,"Asalta la fisura junto a Lyra","Assault the fissure with Lyra");break;
    case "b3.infrastructure":title=L(en,"Aserradero, Cuartel y Granero a nivel 2","Sawmill, Barracks and Granary to level 2");break;
    case "b3.complete":title=L(en,"Eleva el Bastión a nivel IV","Upgrade the Bastion to level IV");break;
    case "b4.priority":title=L(en,"Elige el desarrollo de Valoria","Choose Valoria's development priority");break;
    case "b4.ascend":title=L(en,"Eleva el Bastión a nivel V","Upgrade the Bastion to level V");break;
    case "b5.stoneworks":title=L(en,"Construye la Cantera productiva","Build the Stoneworks");break;
    case "b5.stone":title=L(en,"Mantén 1.200 piedra disponible","Keep 1,200 stone available");done=s.Resources.Stone;total=1200;break;
    case "b5.army":title=L(en,"Alcanza 60 arqueros","Reach 60 archers");done=s.Available.Total+s.Wounded.Total;foreach(var march in MarchCapacityRules.WorldMarches(s))if(march!=null&&march.Phase!="idle")done+=march.Troops.Total;total=60;break;
    case "b5.rare":title=L(en,"Derrota al Acechador de Ceniza","Defeat the Ash Stalker");done=s.ChapterThree.AshStalkerDefeated?1:0;break;
    case "b5.infrastructure":title=L(en,"Desarrolla los edificios a nivel V","Develop each building to level V");break;
    case "b5.complete":title=L(en,"Valoria asegurada · Recorrido completado","Valoria secured · Journey complete");done=1;break;
    default:title=L(en,"Sin objetivo disponible","No objective available");total=0;break;
   }
   d.Objective=title;d.MissionFraction=total>0?Math.Min(1f,Math.Max(0f,done/(float)total)):0;d.ObjectiveProgress=total>0?Math.Min(done,total)+" / "+total:"";
   // Chapter checklist is a pure projection of the current AUTHORITATIVE
   // PLAYER STATE. It never grants resources or creates tutorial-only quests.
   // Chapter-I gathering uses cumulative recovered totals, NOT wallet balance.
   // Expedition power is independent from the realm's total power.
   if(s.BastionLevel<2){
    d.MissionSteps=new[]{
     new RoyalMissionStep(L(en,"Aserradero construido","Sawmill built"),s.SawmillLevel>0),
     new RoyalMissionStep(L(en,"Madera recolectada","Wood recovered"),p!=null&&p.GatheredWood>=SliceContentProfiles.Active.Chapter1GatherWood),
     new RoyalMissionStep(L(en,"Piedra recolectada","Stone recovered"),p!=null&&p.GatheredStone>=SliceContentProfiles.Active.Chapter1GatherStone),
     new RoyalMissionStep(L(en,"Ruta corrupta despejada","Corrupted route cleared"),s.ScoutDefeated||p!=null&&p.RouteCleared),
     new RoyalMissionStep(L(en,"Regreso a Valoria","Return to Valoria"),s.JourneyComplete),
     new RoyalMissionStep(L(en,"Bastión II alcanzado","Bastion II reached"),s.BastionLevel>=2)
    };
   }else if(s.BastionLevel>=5){
    int available=s.Available.Total+s.Wounded.Total;
    foreach(var march in MarchCapacityRules.WorldMarches(s))if(march!=null&&march.Phase!="idle")available+=march.Troops.Total;
    d.MissionSteps=new[]{
     new RoyalMissionStep(L(en,"Construye la Cantera","Build the Stoneworks"),s.ChapterThree.StoneworksLevel>0),
     new RoyalMissionStep(L(en,"Mantén 1.200 piedra","Hold 1,200 stone"),p?.GrantedRewards?.Contains("c5-stone")??false),
     new RoyalMissionStep(L(en,"Alcanza 60 arqueros","Reach 60 archers"),(p?.GrantedRewards?.Contains("c5-army")??false)||available>=60),
     new RoyalMissionStep(L(en,"Derrota al Acechador de Ceniza","Defeat the Ash Stalker"),s.ChapterThree.AshStalkerDefeated)};
   }else if(s.BastionLevel==4){
    d.MissionSteps=new[]{
     new RoyalMissionStep(L(en,"Aserradero nivel 2","Sawmill level 2"),s.SawmillLevel>=2),
     new RoyalMissionStep(L(en,"Granero nivel 2","Granary level 2"),s.ChapterThree.GranaryLevel>=2),
     new RoyalMissionStep(L(en,"Cuartel nivel 2","Barracks level 2"),s.BarracksLevel>=2),
     new RoyalMissionStep(L(en,"Prioridad de desarrollo elegida","Development priority chosen"),!string.IsNullOrEmpty(s.ChapterThree.DevelopmentPriority)),
     new RoyalMissionStep(L(en,"Bastión V alcanzado","Bastion V reached"),s.BastionLevel>=5)};
   }else if(s.BastionLevel>=3){
    d.MissionSteps=new[]{new RoyalMissionStep(L(en,"Granero construido","Granary built"),s.ChapterThree.GranaryLevel>0),
     new RoyalMissionStep(L(en,"500 comida reunida","500 food gathered"),p.GrantedRewards.Contains("c3-food")),
     new RoyalMissionStep(L(en,"Dos cacerías","Two hunts"),s.ChapterThree.Hunts>=2),
     new RoyalMissionStep(
      s.ChapterThree.FissureClosed?
       L(en,"Fisura cerrada · Lyra reclutada","Fissure closed · Lyra recruited"):
      s.ChapterThree.LyraContacted?
       L(en,"Cierra la fisura junto a Lyra","Close the fissure with Lyra"):
       L(en,"Investiga la anomalía de la frontera","Investigate the frontier anomaly"),
      s.ChapterThree.FissureClosed),
     new RoyalMissionStep(L(en,"Infraestructura a nivel 2","Infrastructure at level 2"),s.SawmillLevel>=2&&s.BarracksLevel>=2&&s.ChapterThree.GranaryLevel>=2)};
   }else{
    d.MissionSteps=new[]{
     new RoyalMissionStep(L(en,"Cuartel construido","Barracks built"),s.BarracksLevel>0),
     new RoyalMissionStep(L(en,"Arqueros entrenados","Archers trained"),p!=null&&p.TrainedArchers>=SliceContentProfiles.Active.Chapter2TrainArchers),
     new RoyalMissionStep(L(en,"Marcha confirmada","March confirmed"),s.MarchConfigured&&p!=null&&p.MarchConfirmed),
     new RoyalMissionStep(L(en,"Poder de expedición","Expedition power"),p!=null&&p.ConfirmedExpeditionPower>=SliceContentProfiles.Active.Chapter2ExpeditionPower),
     new RoyalMissionStep(L(en,"Engendro derrotado","Spawn defeated"),s.EngendroDefeated)
    };
   }
  }
  RoyalBuilding ChapterThreeBuilding(PlayerState s,string id,bool en){
   var c=s.ChapterThree;
   bool ascend=id=="bastion"&&s.BastionLevel>=2&&s.BastionLevel<5;
   bool building=(s.BastionLevel>=1&&id=="sawmill"&&s.SawmillLevel>0)||
    (s.BastionLevel>=2&&id=="upgrade-barracks"&&s.BarracksLevel>0)||
    s.BastionLevel>=3&&(id=="granary"||id=="stoneworks");
   bool world=s.BastionLevel>=3&&LocalGateway.IsChapterThreeTarget(id);
   if(!ascend&&!building&&!world)return null;
   var b=new RoyalBuilding{Id=id};string kind="",target=id,label="",reason="";int wood=0,stone=0,food=0,seconds=0;long deadline=0;
   if(ascend){
    var next=BastionProgressionCatalog.ForLevel(s.BastionLevel+1);
    b.Name=L(en,"Bastión","Bastion");b.Level=s.BastionLevel;wood=next.WoodCost;stone=next.StoneCost;food=next.FoodCost;seconds=next.DurationSeconds;kind="AdvanceBastion";
    label=L(en,"Elevar a Bastión ","Upgrade to Bastion ")+(next.Level==3?"III":next.Level==4?"IV":"V");
    b.Function=next.Level==3?L(en,"Granero, comida, caza y una frontera más amplia.","Granary, food, hunting and an expanded frontier."):next.Level==4?L(en,"Elige cómo desarrollar Valoria: producción, defensa o vida civil.","Choose production, defense or civil development."):L(en,"Cantera productiva y nueva arquitectura al mejorar cada edificio a nivel V.","Stoneworks and new architecture when each building reaches level V.");
    reason=BastionProgressionCatalog.MissingSummary(s,next);deadline=s.BastionUpgradeCompletesUtcTicks;
   }else if(building){
    target=id=="upgrade-barracks"?"barracks":id;
    b.Name=target=="stoneworks"?L(en,"Cantera","Stoneworks"):target=="granary"?L(en,"Granero","Granary"):target=="sawmill"?L(en,"Aserradero","Sawmill"):L(en,"Cuartel","Barracks");
    b.Level=target=="stoneworks"?c.StoneworksLevel:target=="granary"?c.GranaryLevel:target=="sawmill"?s.SawmillLevel:s.BarracksLevel;
    b.Function=target=="barracks"?L(en,"Infraestructura militar. Recluta desde el Cuartel.","Military infrastructure. Recruit from the Barracks."):
     V2ProductionLabel(target=="stoneworks"?"stone":target=="granary"?"food":"wood",b.Level,en);
    if(target!="barracks"&&b.Level<s.BastionLevel)
     b.Function+=L(en," → Al mejorar: "," → After upgrade: ")+
      V2ProductionLabel(target=="stoneworks"?"stone":target=="granary"?"food":"wood",b.Level+1,en);
    // Bastion III+ reuses the *original* Build gateway for a first Sawmill
    // or Barracks. It does NOT use the later chapter-three cost/duration
    // formula until the first building exists. Display exactly what the
    // gateway will charge rather than an invented higher introductory price.
    bool initialLegacy=b.Level==0&&(target=="sawmill"||target=="barracks");
    wood=initialLegacy?(target=="sawmill"?SliceRules.SawmillWoodCost:SliceRules.BarracksWoodCost):
        b.Level==0?(target=="stoneworks"?500:240):(target=="barracks"?140:120)*b.Level;
    stone=initialLegacy?(target=="sawmill"?0:SliceRules.BarracksStoneCost):
        b.Level==0?(target=="stoneworks"?0:180):(target=="barracks"?90:78)*b.Level;
    food=b.Level==0&&target=="stoneworks"?200:0;
    seconds=initialLegacy?(target=="sawmill"?SliceRules.SawmillBuildSeconds:SliceRules.BarracksBuildSeconds):
        b.Level==0?(target=="stoneworks"?12:9):8+b.Level*2;
    kind=b.Level==0?"Build":"UpgradeBuilding";
    label=L(en,b.Level==0?"Construir":"Mejorar",b.Level==0?"Build":"Upgrade");
    if(target=="stoneworks"&&s.BastionLevel<5)reason=L(en,"Requiere Bastión V.","Requires Bastion V.");
    if(b.Level>=s.BastionLevel||b.Level>=5)reason=L(en,"Nivel máximo para el Bastión actual.","Maximum level for the current Bastion.");
    if(b.Level>=2&&target!="barracks"&&!c.Inventory.Contains(target=="sawmill"?"iron-brace":target=="stoneworks"?"stone-tusk":"treated-hide"))reason=L(en,"Falta material especial del mundo.","Requires a special world material.");
    // Both valid sources of construction are represented: initial I-II
    // tasks ("sawmill:<id>"/"barracks:<id>") and chapter-three upgrades
    // ("c3:<building>:<id>"). An already paid initial build must not
    // turn into an empty offer or lose its timer on reload.
    var task=s.BuildingTaskId??"";
    if(task.StartsWith("c3:"+target+":",StringComparison.Ordinal)||
       (initialLegacy&&task.StartsWith(target+":",StringComparison.Ordinal)))
        deadline=s.BuildingCompletesUtcTicks;
    else if(s.BuildingCompletesUtcTicks>0||s.BastionUpgradeCompletesUtcTicks>0)
        reason=L(en,"Otra obra está en curso.","Another construction is in progress.");
   }else{
    b.Name=id=="fissure-valoria"?L(en,"Fisura","Fissure"):id=="hunt-wolf"?L(en,"Lobo ceniciento","Ash wolf"):id=="hunt-boar"?L(en,"Jabalí de roca","Rock boar"):id=="ash-stalker-valoria"?L(en,"Acechador de Ceniza","Ash Stalker"):L(en,"Reserva de carne","Meat reserve");
    kind=id=="meat-valoria"?"Gather":"Fight";label=L(en,"Enviar expedición","Send expedition");
    if(id=="fissure-valoria"){
     if(c.FissureClosed){b.State=L(en,"Fisura cerrada","Fissure closed");return b;}
     kind=!c.FissureExplored?"InvestigateFissure":!c.LyraContacted?"ContactLyra":"Fight";
     label=L(en,kind=="InvestigateFissure"?"Investigar · 20 min":kind=="ContactLyra"?"Acercarse a la arquera":"Asaltar con Lyra",kind=="InvestigateFissure"?"Investigate · 20 min":kind=="ContactLyra"?"Approach the archer":"Assault with Lyra");
     int knowledge=NarrativeCoherenceRules.FissureKnowledgeStage(s);
    b.Function=knowledge==0?
     L(en,"Una fractura extraña cerca de Valoria. Aldric debe investigar antes de acercarse.","An unusual fracture near Valoria. Aldric must investigate before approaching."):
     knowledge==1?
     L(en,"La investigación ha encontrado huellas humanas. Acércate para descubrir quién las dejó.","The investigation found human tracks. Approach to discover who left them."):
     L(en,"Lyra busca a su hermano desaparecido. Combatirá junto a Aldric; todavía no se ha unido al reino.","Lyra is searching for her missing brother. She will fight beside Aldric, but has not yet joined the realm.");
     deadline=c.InvestigationEndsUtcTicks;seconds=kind=="InvestigateFissure"?1200:0;
    }else if(id=="meat-valoria")b.Function=c.MeatRemaining+L(en," comida disponible"," food available");
    else if(id=="ash-stalker-valoria"){
     b.Function=L(en,"Enemigo raro del Bastión V. Su emboscada exige una marcha preparada.","Rare Bastion-V enemy. Its ambush requires a prepared expedition.");
     if(s.BastionLevel<5)reason=L(en,"Requiere Bastión V.","Requires Bastion V.");
     if(c.AshStalkerRespawnUtcTicks>clock.UtcTicks)reason=L(en,"El Acechador aún no ha regresado.","The Stalker has not returned yet.");
    }
    else b.Function=id=="hunt-wolf"?L(en,"Poder requerido: 1450 · 140 comida y piel curtida.","Required power: 1450 · 140 food and treated hide."):L(en,"Poder requerido: 2050 · 190 comida y colmillo pétreo.","Required power: 2050 · 190 food and stone tusk.");
    if(c.InvestigationEndsUtcTicks>0&&id!="fissure-valoria")reason=L(en,"Aldric está investigando la fisura.","Aldric is investigating the fissure.");
    if(s.March.Phase!="idle"){reason=L(en,"Espera al regreso de la marcha.","Wait for the march to return.");if(s.March.TargetId==id){deadline=s.March.PhaseEndsUtcTicks;seconds=s.March.Phase=="gathering"?Math.Max(7,Math.Min(35,(c.MeatRemaining+119)/120)):SliceRules.TravelSeconds;}}
    if(id=="meat-valoria"&&c.MeatRemaining<=0)reason=L(en,"Reserva agotada.","Reserve depleted.");
    if(id=="hunt-wolf"&&c.WolfRespawnUtcTicks>clock.UtcTicks||id=="hunt-boar"&&c.BoarRespawnUtcTicks>clock.UtcTicks)reason=L(en,"La caza aún no ha regresado.","The hunt has not returned yet.");
   }
   if(deadline>0){b.OperationActive=true;b.State=L(en,"En curso","In progress");b.Time=RoyalFormatting.Remaining(deadline,clock.UtcTicks,en);b.Progress=seconds>0?Math.Max(0,Math.Min(1,1-(float)((deadline-clock.UtcTicks)/(double)TimeSpan.TicksPerSecond)/seconds)):0;return b;}
   b.Costs=wood>0?ResourcesText(wood,stone,en)+(food>0?" · "+food+L(en," comida"," food"):""):"";b.Time=seconds>0?TimeSpan.FromSeconds(seconds).ToString(@"m\:ss"):"";
   if(s.Resources.Wood<wood||s.Resources.Stone<stone||s.Resources.Food<food)reason=L(en,"Faltan recursos.","Insufficient resources.");
   if(kind=="Fight"&&deadline==0){
    string hero=s.MarchConfigured?s.PreparedHeroId:
     MarchCapacityRules.HeroAvailable(s,"aldric")?"aldric":c.LyraRecruited&&MarchCapacityRules.HeroAvailable(s,"lyra")?"lyra":"";
    int capacity=MarchCapacityRules.Capacity(s,hero);
    var troops=s.MarchConfigured?s.PreparedTroops:MarchCapacityRules.AutoSelect(s.Available,capacity);
    bool fits=MarchCapacityRules.Fits(troops,s.Available,capacity);
    b.Function+=fits?L(en,"\nTu marcha: ","\nYour march: ")+troops.Total+L(en," tropas · Poder "," troops · Power ")+SliceRules.Expedition(troops,hero).Power:
     L(en,"\nTropas disponibles: ","\nAvailable troops: ")+s.Available.Total;
    if(!fits&&s.MarchConfigured&&string.IsNullOrEmpty(reason)){kind="OpenMarch";label=L(en,"Ajustar marcha","Adjust march");}
   }
   b.Requirements=reason;b.Action=new RoyalAction(kind,target,label,reason,s.Revision,string.IsNullOrEmpty(reason));return b;
  }
  RoyalBuilding Building(PlayerState s,string id,bool en){
   if(string.IsNullOrEmpty(id))return null;
   var three=ChapterThreeBuilding(s,id,en);if(three!=null)return three;
   var b=new RoyalBuilding{Id=id}; int wood=0,stone=0,duration=0; string command="",target=id,action="",reason=""; long deadline=0;
   bool constructionBusy=s.BuildingCompletesUtcTicks>0||BastionTiming.Deadline(s)>0;
   if(id=="sawmill"){
    b.Name=L(en,"Aserradero","Sawmill");b.Level=s.SawmillLevel;b.Function=L(en,"Instalación de madera del reino.","The realm's timber facility.");
    if(b.Level==0){wood=SliceRules.SawmillWoodCost;duration=SliceRules.SawmillBuildSeconds;command="Build";action=L(en,"Construir","Build");if(constructionBusy)reason=L(en,"Otra obra está en curso.","Another construction is in progress.");}
    if((s.BuildingTaskId??"").StartsWith("sawmill:",StringComparison.Ordinal))deadline=s.BuildingCompletesUtcTicks;
   }else if(id=="barracks"){
    b.Name=L(en,"Cuartel","Barracks");b.Level=s.BarracksLevel;b.Function=L(en,"Recluta y prepara a tus arqueros.","Recruit and prepare your archers.");
    if(b.Level==0){wood=SliceRules.BarracksWoodCost;stone=SliceRules.BarracksStoneCost;duration=SliceRules.BarracksBuildSeconds;command="Build";action=L(en,"Construir","Build");if(s.BastionLevel<2)reason=L(en,"Requiere Bastión II.","Requires Bastion II.");else if(constructionBusy)reason=L(en,"Otra obra está en curso.","Another construction is in progress.");}
    else{int count=s.RecruitmentCompletesUtcTicks>0&&s.PendingRecruitArchers>0?s.PendingRecruitArchers:SliceRules.RecruitArchers;wood=SliceRules.RecruitWoodCostFor(count);stone=SliceRules.RecruitStoneCostFor(count);duration=SliceRules.RecruitSecondsFor(count);command="Recruit";target="archer:t1";action=L(en,"Entrenar ","Train ")+SliceRules.RecruitArchers+L(en," arqueros"," archers");deadline=s.RecruitmentCompletesUtcTicks;}
    if((s.BuildingTaskId??"").StartsWith("barracks:",StringComparison.Ordinal))deadline=s.BuildingCompletesUtcTicks;
   }else if(id=="bastion"){
    b.Name=L(en,"Bastión","Bastion");b.Level=s.BastionLevel;b.Function=L(en,"Centro de gobierno y progreso de Valoria.","Valoria's centre of government and progression.");
    if(b.Level==1){wood=SliceRules.Bastion2WoodCost;stone=SliceRules.Bastion2StoneCost;duration=BastionTiming.DurationSeconds;command="AdvanceBastion";action=L(en,"Mejorar a Bastión II","Upgrade to Bastion II");if(!s.JourneyComplete)reason=L(en,"Completa los objetivos de Bastión I.","Complete the Bastion I objectives.");else if(constructionBusy)reason=L(en,"Otra obra está en curso.","Another construction is in progress.");}
    deadline=BastionTiming.Deadline(s);
   }else if(id=="march-main"){
    b.Name=L(en,"Marcha","March");b.Function=L(en,"Confirma las tropas disponibles para la expedición.","Confirm available troops for the expedition.");command="ConfigureMarch";action=L(en,"Confirmar marcha","Confirm march");
    if(s.BastionLevel<2||s.BarracksLevel<1)reason=L(en,"Requiere Bastión II y cuartel.","Requires Bastion II and barracks.");else if(s.March.Phase!="idle")reason=L(en,"Espera al regreso de la marcha.","Wait for the march to return.");else if(s.Available.Total<1)reason=L(en,"No hay tropas disponibles.","No troops available.");
   }else return null;
   if(deadline>0){
    b.OperationActive=true;
    bool recruitment=command=="Recruit";
    b.State=recruitment?L(en,"Entrenando ","Training ")+s.PendingRecruitArchers+L(en," arqueros"," archers"):
     command=="AdvanceBastion"?L(en,"Mejorando a Bastión II","Upgrading to Bastion II"):L(en,"Construyendo ","Building ")+b.Name;
    b.Time=L(en,"Tiempo restante · ","Time remaining · ")+RoyalFormatting.Remaining(deadline,clock.UtcTicks,en);
    b.Costs=L(en,"Coste pagado\n","Cost paid\n")+ResourcesText(wood,stone,en);
    b.Result=recruitment?L(en,"Al terminar: +","On completion: +")+s.PendingRecruitArchers+L(en," arqueros disponibles."," available archers."):
     command=="AdvanceBastion"?L(en,"Al terminar: Bastión II y acceso al cuartel.","On completion: Bastion II and barracks unlocked."):
     L(en,"Al terminar: ","On completion: ")+b.Name+L(en," operativo."," operational.");
    double remaining=Math.Max(0,(deadline-clock.UtcTicks)/(double)TimeSpan.TicksPerSecond);
    b.Progress=duration>0?(float)Math.Min(1,Math.Max(0,1-remaining/duration)):0;
    // Paid operations have no second purchase offer and no new affordability warning.
    return b;
   }
   b.State=id=="march-main"?MarchText(s,en):b.Level>0?L(en,"Operativo","Operational"):L(en,"Por construir","Not built");
   b.Time=duration>0?L(en,"Duración · ","Duration · ")+TimeSpan.FromSeconds(duration).ToString(@"m\:ss"):"";
   if(id=="barracks"&&b.Level>0){
    bool completed=clock.UtcTicks<completionShownUntil;
    b.State=completed?L(en,"Entrenamiento completado","Training complete"):b.State;
    b.Result=(completed?"+"+completedRecruitCount+L(en," arqueros incorporados.\n"," archers added.\n"):"")+
     L(en,"Arqueros disponibles: ","Available archers: ")+s.Available.Total+
     L(en," · Entrenados: "," · Trained: ")+(s.ChapterProgress?.TrainedArchers??0);
   }
   if(id=="march-main"){
    b.Result=L(en,"Tropas disponibles: ","Available troops: ")+s.Available.Total+
     (s.MarchConfigured?L(en," · Preparadas: "," · Prepared: ")+s.PreparedTroops.Total:"");
    if(s.March.Phase!="idle"){
     b.OperationActive=true;b.Requirements="";b.Time="";
     b.Result=L(en,"Tropas en marcha: ","Troops marching: ")+s.March.Troops.Total;
     if(s.March.PendingWood>0||s.March.PendingStone>0)b.Result+="\n"+L(en,"Llegará a Valoria: ","Returning to Valoria: ")+ResourcesText(s.March.PendingWood,s.March.PendingStone,en);
     return b;
    }
   }
   var missing=new List<string>();
   if(s.Resources.Wood<wood)missing.Add(RoyalFormatting.Amount(wood-s.Resources.Wood,en)+L(en," madera"," wood"));
   if(s.Resources.Stone<stone)missing.Add(RoyalFormatting.Amount(stone-s.Resources.Stone,en)+L(en," piedra"," stone"));
   if(missing.Count>0)reason+=(reason.Length>0?"\n":"")+L(en,"Faltan ","Missing ")+string.Join(" · ",missing)+".";
   b.Requirements=reason;
   b.Costs=command.Length==0||command=="ConfigureMarch"?"":L(en,"Coste de la acción\n","Action cost\n")+ResourcesText(wood,stone,en);
   if(command.Length>0)b.Action=new RoyalAction(command,target,action,reason,s.Revision,reason.Length==0);
   return b;
  }
  static string ResourcesText(int wood,int stone,bool en){
   var parts=new List<string>();
   if(wood>0)parts.Add(L(en,"Madera ","Wood ")+RoyalFormatting.Amount(wood,en));
   if(stone>0)parts.Add(L(en,"Piedra ","Stone ")+RoyalFormatting.Amount(stone,en));
   return string.Join(" · ",parts);
  }
 }
}

