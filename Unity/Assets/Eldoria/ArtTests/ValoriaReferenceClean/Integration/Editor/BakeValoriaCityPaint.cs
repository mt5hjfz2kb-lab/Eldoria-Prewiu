using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.ReferenceClean;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BakeValoriaCityPaint {
    const string Folder = "Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/";
    const string Art = Folder + "ValoriaCityPaint/";

    public static void Bake() {
        var scene = EditorSceneManager.OpenScene(Folder + "Valoria_City_World_UI.unity");
        var city = UnityEngine.Object.FindFirstObjectByType<ValoriaReferenceCleanGameplay>();
        if (!city || !city.PlayerCamera) throw new InvalidOperationException("Missing Main city camera");
        if (!Resources.Load<GameObject>("BastionIII/Granary/Granary") ||
            !Resources.Load<GameObject>("BastionIII/Granary/StoneWorkshop"))
            throw new InvalidOperationException("Prepare the native Main granary and stone workshop in this checkout first.");
        Replace(city.BastionOne, city.PlayerCamera, 2, "bastion_i_hd");
        Replace(city.BastionTwo, city.PlayerCamera, 2, "bastion_2", "bastion_3", "bastion_4");
        Replace(city.Parcels.LeftBuilt, city.PlayerCamera, 6, "sawmill_i_hd");
        Replace(city.Parcels.LeftConstruction, city.PlayerCamera, 3, "sawmill_under_construction");
        Replace(city.Parcels.RightBuilt, city.PlayerCamera, 7, "barracks");
        var inputs = new[] {
            ("bastion-v", "BastionIVV/Models/bastion-v", "bastion_5"),
            ("aserradero-v", "BastionIVV/Models/aserradero-v", "sawmill_i_hd"),
            ("cuartel-v", "BastionIVV/Models/cuartel-v", "barracks"),
            ("granero-v", "BastionIVV/Models/granero-v", "granary"),
            ("cantera-v", "BastionIVV/Models/cantera-v", "stoneworks"),
            ("stoneworks-base", "BastionIII/Granary/StoneWorkshop", "stoneworks"),
            ("granary", "BastionIII/Granary/Granary", "granary")
        };
        city.gameObject.AddComponent<ValoriaCityModelPaint>();
        if(!AssetDatabase.IsValidFolder(Folder+"Resources/ValoriaPaintedCity"))
            AssetDatabase.CreateFolder(Folder+"Resources","ValoriaPaintedCity");
        foreach(var input in inputs) BakeModel(input.Item1,input.Item2,input.Item3,city.PlayerCamera);
        BakeValoriaCityEnvironment.Apply(scene,city.PlayerCamera);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed");
        GroupedCityPaint.VerifySavedScene(scene.path);
    }

    static void BakeModel(string key,string path,string name,Camera camera) {
        var source = Resources.Load<GameObject>(path);
        if (!source) throw new InvalidOperationException("Missing Main model " + path);
        var instance = UnityEngine.Object.Instantiate(source);
        try {
            if(PrefabUtility.IsPartOfPrefabInstance(instance))
                PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            instance.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,BastionIVVWorldPresentation.HeadingFor(key),0));
            instance.transform.localScale=Vector3.one;
            if (key!="granary") {
                // Duplicate Main's V/stone workshop LOD selection before recording the source bounds.
                foreach(var r in instance.GetComponentsInChildren<Renderer>(true)) {
                    for(var t=r.transform; t; t=t.parent) t.gameObject.SetActive(true);
                    r.enabled=true;
                }
                foreach(var lod in instance.GetComponentsInChildren<LODGroup>(true)) {
                    var levels=lod.GetLODs();
                    if(levels.Length==0) continue;
                    var first=new HashSet<Renderer>(levels[0].renderers);
                    foreach(var r in lod.GetComponentsInChildren<Renderer>(true)) r.enabled=first.Contains(r);
                }
            }
            foreach(var lod in instance.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(lod);
            foreach(var c in instance.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            // Reject any behaviour requiring a separate dependency audit.
            var components=instance.GetComponentsInChildren<Component>(true);
            if(components.Any(c=>!(c is Transform || c is MeshFilter || c is MeshRenderer)))
                throw new InvalidOperationException("Unreviewed components on " + path);
            Replace(instance,camera,instance.GetComponentsInChildren<Renderer>(true).Length,name);
            instance.transform.rotation=Quaternion.identity;
            var resource=ValoriaCityModelPaint.ResourcePath(key);
            if(resource.StartsWith("BastionIVV/Models/",StringComparison.Ordinal)){
                const string archive=Folder+"RetiredCityModels";
                if(!AssetDatabase.IsValidFolder(archive))AssetDatabase.CreateFolder(Folder.TrimEnd('/'),"RetiredCityModels");
                string sourcePath=AssetDatabase.GetAssetPath(source);
                if(sourcePath!=Folder+"Resources/"+resource+".glb")throw new InvalidOperationException("Unexpected V model path "+sourcePath);
                string error=AssetDatabase.MoveAsset(sourcePath,archive+"/"+key+".glb");
                if(!string.IsNullOrEmpty(error))throw new InvalidOperationException(error);
            }
            var output=Folder+"Resources/"+resource+".prefab";
            var prefab=PrefabUtility.SaveAsPrefabAsset(instance,output);
            if(!prefab) throw new InvalidOperationException("Failed to write " + output);
        } finally { UnityEngine.Object.DestroyImmediate(instance); }
    }

    static void Replace(GameObject root, Camera camera, int expected, params string[] names) {
        if (root.GetComponent<ValoriaPaintedBuilding>()) throw new InvalidOperationException("Already baked " + root.name);
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length != expected || renderers.Any(r => !(r is MeshRenderer)))
            throw new InvalidOperationException("Unexpected source renderers in " + root.name);
        var paint = root.AddComponent<ValoriaPaintedBuilding>();
        paint.source = renderers.Select(r => new ValoriaPaintedBuilding.SourceBox {
            owner = r.transform, local = r.localBounds, previewMesh = r.GetComponent<MeshFilter>().sharedMesh.bounds, previewEnabled = r.enabled, visible = r.enabled && !r.forceRenderingOff
        }).ToArray();
        var samples = new List<Vector3>();
        foreach (var r in renderers.Where(r => r.enabled && !r.forceRenderingOff)) {
            var b = r.localBounds;
            for (int i = 0; i < 8; i++)
                samples.Add(camera.transform.InverseTransformPoint(r.transform.TransformPoint(
                    new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z))));
        }
        if (samples.Count == 0) throw new InvalidOperationException("Missing source silhouette " + root.name);
        var lo = samples.Aggregate(Vector3.Min);
        var hi = samples.Aggregate(Vector3.Max);
        paint.tiers = names.Select(MaterialFor).ToArray();
        paint.meshes=paint.tiers.Select(material => {
            var texture = material.mainTexture;
            float width = hi.x-lo.x;
            float height = width*texture.height/texture.width;
            if (height > hi.y-lo.y) { height = hi.y-lo.y; width=height*texture.width/texture.height; }
            var bottom = new Vector3((lo.x+hi.x)/2,lo.y,(lo.z+hi.z)/2);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            var pivot = importer.spritePivot;
            var corners = new[] {new Vector2(-.5f,0),new Vector2(.5f,0),new Vector2(-.5f,1),new Vector2(.5f,1)};
            var mesh = new Mesh {name=material.name, vertices=corners.Select(c => root.transform.InverseTransformPoint(
                camera.transform.TransformPoint(bottom+new Vector3((c.x+.5f-pivot.x)*width,(c.y-pivot.y)*height,0)))).ToArray(),
                uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one}, triangles=new[]{0,2,1,1,2,3}};
            mesh.RecalculateBounds(); mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Art+material.name+".asset"));
            return mesh;
        }).ToArray();
        foreach(var r in renderers) {
            var filter = r.GetComponent<MeshFilter>();
            UnityEngine.Object.DestroyImmediate(r);
            if(filter) UnityEngine.Object.DestroyImmediate(filter);
        }
        var visual = new GameObject("Pintura Valoria");
        visual.layer=root.layer;
        visual.transform.SetParent(root.transform,false);
        paint.surface=visual.AddComponent<MeshFilter>();
        paint.surface.sharedMesh=paint.meshes[0];
        paint.paint=visual.AddComponent<MeshRenderer>();
        paint.paint.sharedMaterial=paint.tiers[0];
    }

    internal static Material MaterialFor(string name) {
        var path = Art+name+".png";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(Art+name+".mat");
        if(existing) return existing;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var shader = Shader.Find("Eldoria/Valoria City Paint");
        if (!texture || !shader) throw new InvalidOperationException("Missing paint or shader " + name);
        var material = new Material(shader) {name=name, mainTexture=texture};
        AssetDatabase.CreateAsset(material,Art+name+".mat");
        return material;
    }
}
