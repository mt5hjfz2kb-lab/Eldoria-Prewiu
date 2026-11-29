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
Console.WriteLine("PR198_UI_SYNTAX_PASS "+files.Length+" sources; no Unity compile or native approval");
