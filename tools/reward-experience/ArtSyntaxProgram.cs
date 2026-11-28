using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

var paths = new[]
{
    "Unity/Assets/Eldoria/Issue186Art/Runtime/Issue186ArtKit.cs",
    "Unity/Assets/Eldoria/Issue186Art/Editor/Issue186ArtAudit.cs",
    "Unity/Assets/Eldoria/Issue186Art/Editor/Issue186NativeEvidence.cs",
    "Unity/Assets/Eldoria/Issue186Art/Editor/Issue186BagCombinedNativeEvidence.cs",
    "Unity/Assets/Eldoria/Issue186Art/Runtime/Issue186NativeEventSystem.cs",
    "Unity/Assets/Eldoria/Issue186Art/Runtime/Issue186NativeRaycaster.cs",
    "Unity/Assets/Eldoria/Scripts/Domain/RewardExperienceRules.cs",
    "Unity/Assets/Eldoria/Issue186Art/Runtime/ResourceExperienceUiBridge.cs",
    "Unity/Assets/Eldoria/Issue186Art/Runtime/Issue186BagOverlay.cs",
    "Unity/Assets/Eldoria/Issue186Art/Runtime/Issue186FirstUseCoach.cs",
    "Unity/Assets/Eldoria/UI/ValoriaRoyalHUDV2/Runtime/RoyalGoldV41MailboxScreen.cs"
};
// Unity 6000.3.23f1 REAL attachment failure 43134015062: MonoBehaviours
// cannot be attached when their scripts live under a Unity Editor folder.
// Keep disposable UNITY_EDITOR-gated fixture helpers inside the owned runtime
// asmref and preserve their imported MonoImporter GUIDs across the move.
foreach (var fixture in new[]
{
    (Name: "Issue186NativeEventSystem", Guid: "e69a23728b864b85a194b9a6dfb2fb3b"),
    (Name: "Issue186NativeRaycaster", Guid: "17d6c579bf0e4986ac3f02b7ede2c3f3")
})
{
    var dir = "Unity/Assets/Eldoria/Issue186Art/";
    var source = dir + "Runtime/" + fixture.Name + ".cs";
    var forbidden = dir + "Editor/" + fixture.Name + ".cs";
    if (File.Exists(forbidden) || !File.Exists(source) ||
        !File.Exists(source + ".meta") ||
        !File.ReadAllText(source + ".meta").Contains("guid: " + fixture.Guid) ||
        !File.ReadAllText(source).Contains("#if UNITY_EDITOR"))
    {
        Console.Error.WriteLine("ISSUE186_UNATTACHABLE_EDITOR_FIXTURE_OR_GUID_MISMATCH " + fixture.Name);
        return 2;
    }
}
// Product regression: the introductory coach is installed into the ONE saved
// RoyalHUD. Source guards do not pretend to certify real Unity pointer hits.
string coachFile="Unity/Assets/Eldoria/Issue186Art/Runtime/Issue186FirstUseCoach.cs";
string bagFile="Unity/Assets/Eldoria/Issue186Art/Runtime/Issue186BagOverlay.cs";
string coachSource=File.ReadAllText(coachFile);
string bagSource=File.ReadAllText(bagFile);
string firstEntryFixture=File.ReadAllText("Unity/Assets/Eldoria/Issue186Art/Editor/Issue186BagCombinedNativeEvidence.cs");
string firstEntryGate=File.ReadAllText(".github/workflows/issue186-native.yml");
if(!File.Exists(coachFile+".meta") ||
   !File.ReadAllText(coachFile+".meta").Contains("MonoImporter:") ||
   !bagSource.Contains("coach.Initialize(owner,authority)") ||
   !bagSource.Contains("gameObject.AddComponent<Issue186FirstUseCoach>()") ||
   !coachSource.Contains("NarrativeCoherenceRules.Seen(state,\"start\")") ||
   !coachSource.Contains("SliceRules.CurrentObjectiveKey(state)") ||
   !coachSource.Contains("GuidedTutorialRules.AttentionOpacity(Time.unscaledTime-targetSince)") ||
   !coachSource.Contains("resolved==\"barracks\"") ||
   !coachSource.Contains("resolved==\"march-main\"") ||
   !coachSource.Contains("ActionInProgress(state)") ||
   !coachSource.Contains("GuidedTutorialRules.ShouldPoint") ||
   !coachSource.Contains("Issue186ArtKit.BindFirstUsePointer") ||
   !coachSource.Contains("EventSystem.current") ||
   !coachSource.Contains("NoUiBlocker") ||
   !coachSource.Contains("no-real-physical-hit") ||
   !coachSource.Contains("state.PlayerName") ||
   !coachSource.Contains("ShowFirstNamePrompt()") ||
   !coachSource.Contains("nickname-input") ||
   !coachSource.Contains("nickname-confirm") ||
   !coachSource.Contains("TryGuideGenuineCityLabel(target,key)") ||
   !coachSource.Contains("if(inWorld)ShowButton(Nav(0),key,") ||
   !coachSource.Contains("ShowButton(Nav(worldTarget?3:0),key,worldTarget") ||
   !coachSource.Contains("if(TryGuideGenuineCityLabel(target,key))") ||
   !coachSource.Contains("if(Visible && TargetId==target)return true;") ||
   !coachSource.Contains("management.VisibleAction,objective") ||
   !coachSource.Contains("void OnDisable(){Hide(\"coach-disabled\");}") ||
   !coachSource.Contains("Hide(\"canonical-session-changed\")") ||
   !coachSource.Contains("placed.Overlaps(avoid)||placed.Overlaps(ink)") ||
   !coachSource.Contains("ScreenBounds((RectTransform)control.transform,camera)") ||
   !coachSource.Contains("ConcealSelectedCityLabel(target)") ||
   !coachSource.Contains("RestoreSelectedCityLabel()") ||
   !firstEntryFixture.Contains("RequireSelectedCityLabelUnpainted(canvas,\"sawmill\",viewport)") ||
   !coachSource.Contains("bool hasActualCaption=") ||
   !firstEntryFixture.Contains("RequireCleanSelfExplainingGuide(canvas,\"nickname input\")") ||
   !firstEntryFixture.Contains("RequireCleanSelfExplainingGuide(canvas,\"first narrative\")") ||
   !coachSource.Contains("EnsureVigiliaBuildingSelection(selected)") ||
   !coachSource.Contains("select.Invoke(vigilia,new object[]{canonical})") ||
   !coachSource.Contains("selected-building-panel-not-rendered") ||
   !coachSource.Contains("ISSUE186_CANONICAL_BUILDING_SELECTION_BRIDGED") ||
   !coachSource.Contains("label.Select,key") ||
   !coachSource.Contains("narrative-continue") ||
   !firstEntryFixture.Contains("firstNicknameInputOnRealHit=true") ||
   !firstEntryFixture.Contains("firstNicknameConfirmOnRealHit=true") ||
   !firstEntryFixture.Contains("firstStoryContinueOnRealHit=true") ||
   !firstEntryFixture.Contains("Click(confirm,camera,target)") ||
   !firstEntryFixture.Contains("TouchRealWorldGuidance(realLabel.Select,camera,rt)") ||
   !firstEntryFixture.Contains("firstBuildingActionHandOnRealHit=true") ||
   !firstEntryFixture.Contains("firstSawmillLabelSelected=true") ||
   // A native SUCCESS was visually false-green: a live Unity panel and hand
   // were reported present but were absent from the 390x844 GPU screenshot.
   // Protect the actual rendered-pixel acceptance gate against accidental
   // removal while other workstreams hold the exclusive Windows runner.
   !firstEntryFixture.Contains("Need(changed>35") ||
   !firstEntryFixture.Contains("if(contrast>48)changed++") ||
   !firstEntryFixture.Contains("(RectTransform)actualAction.transform,actualPanel.gameObject") ||
   !firstEntryFixture.Contains("realHand.rectTransform,realHand.gameObject") ||
   !firstEntryFixture.Contains("Photograph(camera,rt,\"FAILED-first-sawmill-build-guide\",390,844)") ||
   !firstEntryFixture.Contains("ActualScreenRect(camera,actualPanel)") ||
   !firstEntryGate.Contains("@($r.images).Count -ne 28") ||
   !firstEntryGate.Contains("$r.firstBuildingActionViewportFrames -ne 4") ||
   !firstEntryFixture.Contains("RequireActualFirstHitOnButton(action,camera,rt,viewport)") ||
   !firstEntryFixture.Contains("new[]{(900,1600),(844,390),(1600,900)}") ||
   !firstEntryFixture.Contains("report.firstBuildingActionViewportFrames==4") ||
   !firstEntryGate.Contains("$r.realFirstHitClicks -ne 54") ||
   !File.ReadAllText("Unity/Assets/Eldoria/Issue186Art/Editor/Issue186BagCombinedNativeEvidence.cs")
       .Contains("firstSawmillHandOnRealHit") ||
   !File.ReadAllText("Unity/Assets/Eldoria/Issue186Art/Editor/Issue186BagCombinedNativeEvidence.cs")
       .Contains("Actual Aserradero tutorial hand did not find a frontmost hit") ||
   coachSource.Contains("new GameObject(\"Canvas\"") ||
   coachSource.Contains("gateway.Execute("))
{
    Console.Error.WriteLine("ISSUE186_FIRST_USE_REAL_UI_SOURCE_CONTRACT_FAILED");
    return 1;
}
var opts = CSharpParseOptions.Default.WithPreprocessorSymbols("UNITY_EDITOR","UNITY_6000_0_OR_NEWER","UNITY_6000_3_OR_NEWER");
foreach (var file in paths)
{
    if (!File.Exists(file))
    {
        Console.Error.WriteLine("ISSUE186_SOURCE_NOT_FOUND " + file);
        return 2;
    }
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), opts, path:file);
    // Known real Unity compiler regression: Eldoria.Application is a namespace.
    // Syntax alone accepted Application.dataPath/isBatchMode but Unity resolved
    // that name to the game namespace and failed with CS0234. Inspect real
    // syntax nodes (not comments/strings), without pretending to typecheck Unity.
    var ambiguous=tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>()
        .Where(n=>n.Expression is IdentifierNameSyntax id &&
                  id.Identifier.ValueText=="Application").ToArray();
    if(ambiguous.Length>0)
    {
        foreach(var node in ambiguous)
            Console.Error.WriteLine("ISSUE186_UNQUALIFIED_APPLICATION_API "+file+":"+
                (node.GetLocation().GetLineSpan().StartLinePosition.Line+1)+
                " — use explicit UnityEngine.Application inside Eldoria");
        return 1;
    }
    var errors = tree.GetDiagnostics().Where(d=>d.Severity==DiagnosticSeverity.Error).ToArray();
    if (errors.Length > 0)
    {
        foreach(var e in errors) Console.Error.WriteLine(e);
        return 1;
    }
}
foreach(var file in paths.Where(p=>p.EndsWith("Issue186NativeEventSystem.cs")||
                                   p.EndsWith("Issue186NativeRaycaster.cs")))
{
    var source=File.ReadAllText(file);
    var player=CSharpSyntaxTree.ParseText(source,CSharpParseOptions.Default
        .WithPreprocessorSymbols("UNITY_6000_0_OR_NEWER","UNITY_6000_3_OR_NEWER"));
    var editor=CSharpSyntaxTree.ParseText(source,opts);
    string name=Path.GetFileNameWithoutExtension(file);
    if(player.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
        .Any(n=>n.Identifier.ValueText==name) ||
       editor.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
        .Count(n=>n.Identifier.ValueText==name)!=1)
    {
        Console.Error.WriteLine("ISSUE186_NATIVE_HELPER_MUST_BE_EDITOR_ONLY "+file);
        return 1;
    }
}
Console.WriteLine("ISSUE186_ROSLYN_SYNTAX_PASS: " + paths.Length +
    " actual domain, Unity runtime and UNITY_EDITOR sources; explicit Application namespace guard; NOT an actual Unity compilation");
return 0;

