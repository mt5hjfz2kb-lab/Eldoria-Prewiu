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
  public PlayerState Snapshot()=>actual.Snapshot();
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
   ChapterThree=new ChapterThreeState{DevelopmentPriority="production",GranaryLevel=2,FissureClosed=true,
      Inventory=new System.Collections.Generic.List<string>{"iron-brace","treated-hide","stone-tusk"}}
  };
  var gateway=new AuditGateway(new LocalGateway(clock,new Store{Value=state}));
  return (clock,gateway,new ExistingSliceBinding(gateway,clock),new ZoneOneGatewayHost(gateway,null,()=>clock.UtcTicks));
 }
 // Mirrors precisely the non-chapter-three world branch in
 // ValoriaIntegratedWorld.Read: binding.Read first, then external RoyalAction.
 static RoyalAction Display(AuditGateway gateway,ExistingSliceBinding binding,ZoneOneGatewayHost world,string target) {
  var d=binding.Read(target,false);
  Check(d.Building==null,"base binding has no displayed resource offer");
  var action=world.Inspect(target);
  var s=gateway.Snapshot();
  Check(action.Enabled&&action.Kind=="Gather","authoritative resource offer enabled");
  return new RoyalAction(action.Kind,target,action.Label,"",s.Revision,action.Enabled);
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
   Check(binding.Submit(offer).Ok&&g.ExecuteCalls==1,"same-revision external offer dispatches to real gateway");
   Return(clock,g,target,before);
   (clock,g,binding,world)=Setup();
   offer=Display(g,binding,world,target);
   var atOffer=g.Snapshot();
   for(int n=0;n<60&&g.Snapshot().Revision==offer.Revision;n++){clock.Tick();g.Advance();}
   var later=g.Snapshot();
   Check(later.Revision>offer.Revision&&g.ExecuteCalls==0,"ordinary elapsed time superseded displayed revision");
   Check(world.Inspect(target).Enabled&&Remaining(later,target)==Remaining(atOffer,target),"unchanged enabled resource remains");
   var rejected=binding.Submit(offer);
   Check(!rejected.Ok&&rejected.Message.StartsWith("Actualiza la selección",StringComparison.Ordinal)&&g.ExecuteCalls==0,"REPRODUCED: unregistered world offer is rejected before gateway");
   Check(Gathered(g.Snapshot(),target)==Gathered(atOffer,target)&&Remaining(g.Snapshot(),target)==Remaining(atOffer,target),"no march return from rejected click");
   var refreshed=Display(g,binding,world,target);
   before=g.Snapshot();
   Check(binding.Submit(refreshed).Ok&&g.ExecuteCalls==1,"new explicit fresh offer dispatches");
   Return(clock,g,target,before);
  }
  SliceContentProfiles.SetRuntimeProfileOverride(null);
  Console.WriteLine("PR201_WORLD_OFFER_DOMAIN_REPRODUCED checks="+checks);
 }
}
