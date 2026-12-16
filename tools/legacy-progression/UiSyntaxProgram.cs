using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
var root="Unity/Assets/Eldoria/LegacyProgression/UI";
var files=Directory.GetFiles(root,"*.cs").OrderBy(x=>x).ToArray();
foreach(var path in files)
{
    string text=File.ReadAllText(path);
    var errors=CSharpSyntaxTree.ParseText(text,path:path).GetDiagnostics().Where(x=>x.Severity==DiagnosticSeverity.Error).ToArray();
    if(errors.Length>0)throw new Exception(string.Join("\n",errors.Select(x=>x.ToString())));
    if(text.Contains("typeof(Canvas)")||text.Contains("AddComponent<Canvas>")||text.Contains("RuntimeInitializeOnLoadMethod")||text.Contains("PlayerPrefs")||text.Contains("UnityWebRequest"))throw new Exception("Forbidden independent UI authority: "+path);
}
string factory=File.ReadAllText(root+"/LegacyProfileViewFactory.cs");
string panel=File.ReadAllText(root+"/LegacyProfilePanel.cs");
if(!factory.Contains("GetComponentInParent<Canvas>()")||!factory.Contains("panel.Bind(authority)")||!factory.Contains("ScrollRect")||!panel.Contains("MakeGroup(\"Podium\"")||!panel.Contains("MakeGroup(\"Gallery\"")||!panel.Contains("heroIcon.sprite"))throw new Exception("Native source contract");
string row=File.ReadAllText(root+"/LegacyProfileRow.cs");
if(!row.Contains("[SerializeField] Image nativeIcon,nativeFrame")||!row.Contains("[SerializeField] Text nativeState,nativeRank")||!row.Contains("[SerializeField] bool nativePodium"))throw new Exception("Template clone would lose visual bindings");
if(!panel.Contains("nativeTabsHeight.minHeight=nativeTabsHeight.preferredHeight")||!panel.Contains("nativeHeroHeight.minHeight=nativeHeroHeight.preferredHeight"))throw new Exception("Responsive layout minimum blocks landscape shrink");
var proof="Unity/Assets/Eldoria/LegacyProgression/Editor/LegacyProfileNativeProof.cs";
var proofErrors=CSharpSyntaxTree.ParseText(File.ReadAllText(proof),path:proof).GetDiagnostics().Where(x=>x.Severity==DiagnosticSeverity.Error).ToArray();
if(proofErrors.Length>0)throw new Exception(string.Join("\n",proofErrors.Select(x=>x.ToString())));
Console.WriteLine("PR198_UI_SYNTAX_PASS "+files.Length+" runtime sources + native fixture; no Unity compile or native approval");
