import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';

// This is a byte-level parity check. Lazy World must be an additive experiment
// over the 19-overlay pretester UX: never lose Mailbox, beta milestones, HUD,
// barracks navigation or player persistence while fixing the iPhone P0.
const frozen=readFileSync('tools/eldoria-private-beta/native/ux/ValoriaIntegratedWorld.cs.txt','utf8');
const host=readFileSync('Unity/Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaIntegratedWorld.cs','utf8');
function exactlyOne(haystack,needle){
  assert.ok(needle.length>0,'Empty source anchor');
  assert.equal(haystack.split(needle).length-1,1,'Expected exactly one source anchor: '+needle.slice(0,68));
  return needle;
}
function between(body,start,end){
  exactlyOne(body,start);
  const a=body.indexOf(start),b=body.indexOf(end,a+start.length);
  assert.ok(b>a,'Missing end anchor after '+start);
  return body.slice(a,b);
}

test('lazy-world game host restores exactly to unchanged 19-overlay UX baseline',()=>{
  const oldReady='  public bool Ready=>presentationBindingsReady&&(!worldPresentation||worldPresentation.IsReady);\n';
  const front=between(host,
    '  // Diagnostic-only experiment: isolate city startup',
    '  public bool English=>');
  assert.match(front,/public static bool P0CityOnlyProbe/);
  assert.match(front,/public static bool P0LazyWorldProbe/);
  assert.match(front,/IEnumerator EnterWorldAfterDeferredBuild\(int epoch\)/);
  const city=between(host,'   if(open&&P0CityOnlyProbe){','   if(open&&!CanEnterWorld');
  const defer=between(host,'   if(!open){\n    deferredWorldObjective=null;','   if(InWorld==open)return true;');
  const navigation=between(host,'  // A quest may request a target while the first real Region 1 is still loading.',
    '  public bool Select(string id){');
  assert.match(navigation,/public bool NavigateToObjective\(string id\)/);
  assert.match(navigation,/if\(deferredWorldEntryQueued\)deferredWorldObjective=id;/);
  assert.doesNotMatch(navigation,/PlayerPrefs|Commit\(|Save\(|new LocalGateway/);
  const selectionCancel='   if(deferredWorldEntryQueued&&id!="gate"&&!IsWorldTarget(id)){\n'+
    '    deferredWorldEntryQueued=false;deferredWorldEpoch++;deferredWorldObjective=null;\n   }\n';
  exactlyOne(host,selectionCancel);
  const marker='   if(open&&P0LazyWorldProbe)Debug.Log("ELDORIA_P0_LAZY_WORLD_ENTERED");\n';
  exactlyOne(host,marker);
  let back=host.replace(front,oldReady).replace(city,'').replace(defer,'').replace(marker,'')
    .replace(navigation,'').replace(selectionCancel,'');
  // PR201 replaces only the renderers and preserves their original focus
  // corner geometry. Accept exactly this audited visual adapter, not a
  // regex or arbitrary method-body change. Every other byte stays frozen.
  const originalFocus="  static void AddFocusRenderers(GameObject root,System.Collections.Generic.List<Vector3> points){\n   if(!root||!root.activeInHierarchy)return;\n   foreach(var renderer in root.GetComponentsInChildren<Renderer>())\n    if(renderer.enabled&&!renderer.forceRenderingOff&&(renderer is MeshRenderer||renderer is SkinnedMeshRenderer))\n     AddFocusBox(renderer.localBounds,renderer.localToWorldMatrix,points);\n  }\n";
  const migratedFocus="  static void AddFocusRenderers(GameObject root,System.Collections.Generic.List<Vector3> points){\n   if(!root||!root.activeInHierarchy)return;\n   var paintedBuildings=root.GetComponentsInChildren<ValoriaPaintedBuilding>();\n   foreach(var building in paintedBuildings)building.AppendCorners(points,true);\n   foreach(var renderer in root.GetComponentsInChildren<Renderer>())\n    if(!System.Array.Exists(paintedBuildings,b=>b.paint==renderer)&&renderer.enabled&&!renderer.forceRenderingOff&&(renderer is MeshRenderer||renderer is SkinnedMeshRenderer))\n     AddFocusBox(renderer.localBounds,renderer.localToWorldMatrix,points);\n  }\n";
  if(back.includes(migratedFocus)){
    exactlyOne(back,migratedFocus);
    back=back.replace(migratedFocus,originalFocus);
  }
  exactlyOne(back,originalFocus);
  // The IV wood-return fix revalidates the displayed offer after a passive tick.
  // Remove only those two exact additions before comparing every remaining byte.
  const gatherBindings = [
    `    if(b.Action?.Kind=="Gather")binding.RememberWorldGatherOffer(b.Action,s,english,current=>WorldGatherStillEnabled(current,selected));
`,
    `  bool WorldGatherStillEnabled(PlayerState current,string target){
   if(boundGateway.Snapshot().Revision!=current.Revision)return false;
   var fresh=world.Inspect(target);
   if(!fresh.Enabled||fresh.Kind!="Gather"||fresh.TargetId!=target)return false;
   foreach(var march in MarchCapacityRules.WorldMarches(current))
    if(march.Phase!="idle"&&march.TargetId==target)return false;
   return boundGateway.Snapshot().Revision==current.Revision;
  }
`
  ];
  for (const binding of gatherBindings) back = back.replace(exactlyOne(back, binding), '');
  // These bindings attach the approved districts to the same city root and
  // follow the existing camera and state transitions. Preserve the original
  // calls and verify every other byte of the gameplay host against Main.
  const districts = [
    ['  ValoriaCityDistrictPresentation cityDistricts;\n', ''],
    [`   if(city.GetComponent<ValoriaCityModelPaint>()){
    var districts=new GameObject("Valoria painted urban districts");districts.transform.SetParent(transform,false);
    cityDistricts=districts.AddComponent<ValoriaCityDistrictPresentation>();
    cityDistricts.Initialize(this);
   }
`, ''],
    ['   if(cityDistricts)cityDistricts.gameObject.SetActive(!open);\n', ''],
    ['  public void Apply(PlayerState state){city.Apply(state);if(cityDistricts)cityDistricts.Apply(state);}',
     '  public void Apply(PlayerState state)=>city.Apply(state);']
  ];
  for (const [binding, original] of districts) back=back.replace(exactlyOne(back,binding),original);
  // PR201: invert only the audited, read-only encounter-sheet presentation.
  // The actual command, save, camera and all remaining bytes stay frozen.
  const originalEncounter="    var b=new RoyalBuilding{Id=selected,Name=TargetName(selected),Function=DestinationSummary(selected,s),State=action.Label};\n";
  const migratedEncounter="    var creature=LocalGateway.Creature(s,selected);\n    var b=new RoyalBuilding{Id=selected,State=action.Label};\n    if(creature!=null){\n     // Use the same saved identity and reward table as the actual battle.\n     var stats=WorldCreatureCatalog.For(creature.CreatureKind,creature.Level);\n     b.Level=creature.Level;\n     b.Name=creature.CreatureKind==\"boar\"?L(\"Jabalí\",\"Boar\"):L(\"Engendro\",\"Spawn\");\n     b.Function=creature.Alive?L(\"Botín en caso de victoria: \",\"Victory loot: \")+\n      Reward(stats.RewardWood,stats.RewardStone):L(\"Reapareciendo\",\"Respawning\");\n    }else{\n     b.Name=TargetName(selected);b.Function=DestinationSummary(selected,s);\n     if(selected==\"engendro-valoria\")b.Level=Eldoria.PlayerClarityRuntime.CampaignTier(selected);\n    }\n";
  back=back.replace(exactlyOne(back,migratedEncounter),originalEncounter);
  assert.equal(back,frozen,'Unrelated UX, telemetry, progress, mailbox or save behavior changed');
});

test('lazy option stays isolated from city-only diagnostic and default production',()=>{
  assert.match(host,/#if UNITY_EDITOR\s+return P0LazyWorldEditorTestOverride;\s+#elif UNITY_WEBGL\s+return !P0CityOnlyProbe && UnityEngine\.Application\.absoluteURL\.Contains\("eldoria_p0_lazy_world=1"\);\s+#else\s+return false;/);
  assert.match(host,/if\(open&&P0CityOnlyProbe\)[\s\S]*?return false;/);
  assert.match(host,/if\(open&&P0LazyWorldProbe\)[\s\S]*?worldPresentation\.BeginDeferredLoad\(\)/);
  assert.doesNotMatch(host,/PlayerPrefs\.DeleteAll\(|File\.Delete\(/);
});

test('live UX capabilities survive region streaming experiment',()=>{
  for(const item of ['ScanBetaMilestones();','RoyalGoldV41MailboxScreen',
    'if(section==RoyalSection.Mailbox)','if(state.BarracksLevel>0)id="upgrade-barracks";',
    'betaMetricsEnabled','ELDORIA_P0_LAZY_WORLD_READY_FOR_ENTRY']){
    assert.ok(host.includes(item),'Required retained UX capability: '+item);
  }
});
