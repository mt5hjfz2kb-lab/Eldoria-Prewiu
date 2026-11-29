using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eldoria.ReferenceClean.Editor {
    // Verify serialized production inputs in every BuildPipeline build of Main's scene.
    // This hook is read-only: asset preparation is an editor authoring operation.
    public sealed class ValoriaCityPaintBuildCheck : IProcessSceneWithReport, IPostprocessBuildWithReport {
        const string Folder="Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/";
        const string ScenePath=Folder+"Valoria_City_World_UI.unity";
        static readonly string[] Dynamic={"granary","stoneworks-base","aserradero-v","cuartel-v","granero-v","cantera-v","bastion-v"};
        public int callbackOrder=>0;

        public void OnProcessScene(Scene scene,BuildReport report) {
            if(report==null || scene.path!=ScenePath)return;
            var city=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<ValoriaReferenceCleanGameplay>(true)).Single();
            if(!city.GetComponent<ValoriaCityModelPaint>())
                throw new BuildFailedException("Missing baked production scene at "+ScenePath);
            foreach(var root in new[]{city.BastionOne,city.BastionTwo,city.Parcels.LeftBuilt,city.Parcels.LeftConstruction,city.Parcels.RightBuilt})
                RequirePaint(root,root.name);
            foreach(var key in Dynamic) {
                string path=ValoriaCityModelPaint.ResourcePath(key);
                RequirePaint(Resources.Load<GameObject>(path),path);
            }
        }

        static void RequirePaint(GameObject root,string name) {
            var binding=root?root.GetComponent<ValoriaPaintedBuilding>():null;
            if(!binding || !binding.paint || !binding.surface || !binding.surface.sharedMesh ||
               binding.tiers.Length==0 || binding.tiers.Any(m=>!m || !m.mainTexture) ||
               root.GetComponentsInChildren<Renderer>(true).Length!=1)
                throw new BuildFailedException("Incomplete or duplicate city representation: "+name);
        }

        public void OnPostprocessBuild(BuildReport report) {
            var entries=report.packedAssets.SelectMany(p=>p.contents).Select(p=>p.sourceAssetPath).ToArray();
            if(!entries.Contains(ScenePath))return;
            var old=entries.Where(p=>!string.IsNullOrEmpty(p)&&
                (p.StartsWith(Folder+"RetiredCityModels/",StringComparison.Ordinal)||
                 p.StartsWith(Folder+"RetiredGranaryBake/",StringComparison.Ordinal)||
                 p.StartsWith(Folder+"Resources/BastionIII/Granary/part-",StringComparison.Ordinal))).Distinct().ToArray();
            if(old.Length>0)throw new BuildFailedException("Retired source assets included in player: "+string.Join(", ",old));
        }
    }
}
