using System;
using System.Linq;
using Eldoria.Domain;
using Eldoria.Application;
using Eldoria.UI.RoyalGold;
using Eldoria.World4XPrototype;

// Isolated diagnostic only. Synthetic state, exact shipped domain and binding;
// not a Unity UI, save migration, browser, or release acceptance test.
static class OfferProbe
{
 sealed class Clock : IClock {
  public long UtcTicks { get; set; } = new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc).Ticks;
  public void Tick() => UtcTicks += TimeSpan.TicksPerSecond;
 }
 sealed class Store : IStateStore {
  public PlayerState Value;
  public PlayerState Load()=>Value;
  public void Save(PlayerState s)=>Value=s;
 }
 sealed class AuditGateway : ICommandGateway {
  readonly LocalGateway actual;
  public int ExecuteCalls;
  public AuditGateway(LocalGateway a){actual=a;}
  public Action<PlayerState> InspectOverride;
  public PlayerState Snapshot(){var s=actual.Snapshot();InspectOverride?.Invoke(s);return s;}
  public bool Advance()=>actual.Advance();
  public CommandResult Execute(GameCommand c){ExecuteCalls++;return actual.Execute(c);}
 }
 static int checks;
 static void Check(bool yes,string name) {
  if(!yes)throw new Exception("FAIL "+name);
  checks++;Console.WriteLine("PASS "+name);
 }
 static (Clock clock,AuditGateway gateway,ExistingSliceBinding binding,ZoneOneGatewayHost world) Setup() {
  var clock=new Clock();
  var state=new PlayerState{
   BastionLevel=4,SawmillLevel=2,BarracksLevel=2,JourneyComplete=true,
   ScoutDefeated=true,EngendroDefeated=true,
   Resources=new ResourceWallet{Wood=500,Stone=600,Food=900},
   Available=new ArmyRoster{ArcherT1=40},ForestRemaining=900,QuarryRemaining=1500,
   ChapterThree=new BastionThreeState{DevelopmentPriority="production",GranaryLevel=2,FissureClosed=true,
      Inventory=new System.Collections.Generic.List<string>{"iron-brace","treated-hide","stone-tusk"}}
  };
  var gateway=new AuditGateway(new LocalGateway(clock,new Store{Value=state}));
  return (clock,gateway,new ExistingSliceBinding(gateway,clock),new ZoneOneGatewayHost(gateway,null,()=>clock.UtcTicks));
 }
 // Mirrors precisely the non-chapter-three world branch in
 // ValoriaIntegratedWorld.Read: binding.Read first, then external RoyalAction.
 static RoyalAction Display(AuditGateway gateway,ExistingSliceBinding binding,ZoneOneGatewayHost world,string target,bool register=true) {
  var d=binding.Read(target,false);
  Check(d.Building==null,"base binding has no displayed resource offer");
  var action=world.Inspect(target);
  var s=gateway.Snapshot();
  Check(action.Enabled&&action.Kind=="Gather","authoritative resource offer enabled");
  var offer=new RoyalAction(action.Kind,target,action.Label,"",s.Revision,action.Enabled);
  if(register)binding.RememberWorldGatherOffer(offer,s,false,current=>StillEnabled(gateway,world,current,target));
  return offer;
 }
 // Exact intended host revalidation: no gateway execution; same revision
 // before and after the canonical Inspect; same selected target not in flight.
 static bool StillEnabled(AuditGateway gateway,ZoneOneGatewayHost world,PlayerState current,string target){
  if(gateway.Snapshot().Revision!=current.Revision)return false;
  var fresh=world.Inspect(target);
  if(!fresh.Enabled||fresh.Kind!="Gather"||fresh.TargetId!=target)return false;
  foreach(var march in MarchCapacityRules.WorldMarches(current))
   if(march.Phase!="idle"&&march.TargetId==target)return false;
  return gateway.Snapshot().Revision==current.Revision;
 }
 static void Supersede(Clock c,AuditGateway g,RoyalAction a){
  for(int n=0;n<60&&g.Snapshot().Revision==a.Revision;n++){c.Tick();g.Advance();}
  Check(g.Snapshot().Revision>a.Revision,"ordinary passive revision superseded offer");
 }
 static int Gathered(PlayerState s,string target)=>target=="forest-valoria"?s.ChapterProgress.GatheredWood:s.ChapterProgress.GatheredStone;
 static int Remaining(PlayerState s,string target)=>LocalGateway.ResourceRemaining(s,target);
 static int Balance(PlayerState s,string target)=>target=="forest-valoria"?s.Resources.Wood:s.Resources.Stone;
 static void Return(Clock clock,AuditGateway g,string target,PlayerState before) {
  for(int n=0;n<120&&Gathered(g.Snapshot(),target)<=Gathered(before,target);n++){clock.Tick();g.Advance();}
  var after=g.Snapshot();
  int gathered=Gathered(after,target)-Gathered(before,target);
  Check(gathered>0&&Remaining(before,target)-Remaining(after,target)==gathered&&Balance(after,target)>=Balance(before,target)+gathered,"canonical return credited with node debit");
  Check(!MarchCapacityRules.WorldMarches(after).Any(m=>m.Phase!="idle"&&m.TargetId==target),"resource march returned");
 }
 static void Main(){
  SliceContentProfiles.SetRuntimeProfileOverride(SliceContentProfiles.OwnerIiiId);
  foreach(var target in new[]{"forest-valoria","quarry-valoria"}){
   var (clock,g,binding,world)=Setup();
   var offer=Display(g,binding,world,target);
   var before=g.Snapshot();
   Check(binding.Submit(offer).Ok&&g.ExecuteCalls==1,"same-revision registered offer dispatches to real gateway");
   Return(clock,g,target,before);
   (clock,g,binding,world)=Setup();
   offer=Display(g,binding,world,target);
   var atOffer=g.Snapshot();
   Supersede(clock,g,offer);
   var later=g.Snapshot();
   Check(world.Inspect(target).Enabled&&Remaining(later,target)==Remaining(atOffer,target),"unchanged enabled resource remains");
   Check(binding.Submit(offer).Ok&&g.ExecuteCalls==1,"FIXED: original stale offer dispatches once after exact revalidation");
   Check(!binding.Submit(offer).Ok&&g.ExecuteCalls==1,"duplicate click with original command identity does not dispatch again");
   Return(clock,g,target,later);

   (clock,g,binding,world)=Setup();
   offer=Display(g,binding,world,target,false);
   Supersede(clock,g,offer);
   Check(!binding.Submit(offer).Ok&&g.ExecuteCalls==0,"unregistered stale offer still rejected");

   (clock,g,binding,world)=Setup();
   offer=Display(g,binding,world,target);
   var other=Display(g,binding,world,target);
   before=g.Snapshot();
   Check(binding.Submit(other).Ok&&g.ExecuteCalls==1,"control dispatch for same target");
   Check(!binding.Submit(offer).Ok&&g.ExecuteCalls==1,"stale offer while same target in flight is rejected");
   Return(clock,g,target,before);
   Check(!binding.Submit(offer).Ok&&g.ExecuteCalls==1,"stale offer after remaining quantity changed is rejected");

   (clock,g,binding,world)=Setup();
   offer=Display(g,binding,world,target);
   Supersede(clock,g,offer);
   // Deliberate negative input fixture: simulate a newly observed generation
   // of the same target without changing its remaining resource amount.
   g.InspectOverride=s=>{
    var site=s.WorldResourceLocations.Find(x=>x.TargetId==target);
    if(site==null)s.WorldResourceLocations.Add(new WorldResourceLocation{TargetId=target,SiteId="synthetic-new-site",Generation=9});
    else site.Generation+=1;
   };
   Check(!binding.Submit(offer).Ok&&g.ExecuteCalls==0,"same resource amount but changed generation is rejected");

   (clock,g,binding,world)=Setup();
   offer=Display(g,binding,world,target);
   Supersede(clock,g,offer);
   g.InspectOverride=s=>s.Available=new ArmyRoster();
   Check(!binding.Submit(offer).Ok&&g.ExecuteCalls==0,"authoritative disabled resource offer rejected");
  }
  var (c,gg,bb,ww)=Setup();
  var building=bb.Read("sawmill",false).Building.Action;
  Check(building.Enabled,"ordinary building offer enabled");
  Supersede(c,gg,building);
  Check(bb.Submit(building).Ok&&gg.ExecuteCalls==1,"ordinary existing building revalidation still works");
  SliceContentProfiles.SetRuntimeProfileOverride(null);
  Console.WriteLine("PR201_WORLD_OFFER_FIX_DOMAIN_PASS checks="+checks);
 }
}
