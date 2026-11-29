using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class BakeValoriaWorldProduct
{
    [Serializable] public sealed class Result
    {
        public string commit, unityVersion;
        public string[] keys, assetPaths;
        public int[] renderers;
    }

    public static void Bake()
    {
        var evidence = Environment.GetEnvironmentVariable("VALORIA_WORLD_BAKE_RESULT");
        var commit = Environment.GetEnvironmentVariable("VALORIA_WORLD_BAKE_COMMIT");
        if (string.IsNullOrEmpty(evidence) || !System.Text.RegularExpressions.Regex.IsMatch(commit ?? "", "^[a-f0-9]{40}$"))
            throw new InvalidOperationException("Missing pinned world product identity");
        BakeValoriaCreaturePaint.Bake();
        BakeValoriaNearResourcePaint.Bake();
        string[] keys = {"World4X/Creatures/RockBoarNear", "World4X/Creatures/RockBoarFar",
            "World4X/Creatures/SpawnlingNear", "World4X/Creatures/SpawnlingFar", "World4X/Blender/RegionOneResources"};
        var paths = new string[keys.Length];
        var counts = new int[keys.Length];
        for (int i=0;i<keys.Length;i++)
        {
            var model = Resources.Load<GameObject>(keys[i]);
            paths[i]=AssetDatabase.GetAssetPath(model);
            if (!model || paths[i]!="Assets/Eldoria/World4XCanon/Resources/"+keys[i]+".prefab")
                throw new InvalidOperationException("World model key mismatch: "+keys[i]);
            var renderers=model.GetComponentsInChildren<MeshRenderer>(true);
            counts[i]=renderers.Length;
            if (counts[i]!=(i==4?9:1) || renderers.Any(r=>r.sharedMaterials.Length!=1 || !r.sharedMaterial))
                throw new InvalidOperationException("Unexpected model authority: "+keys[i]);
            var textures=AssetDatabase.GetDependencies(paths[i],true)
                .Where(path=>AssetDatabase.GetMainAssetTypeAtPath(path)==typeof(Texture2D))
                .OrderBy(path=>path,StringComparer.Ordinal).ToArray();
            const string paint="Assets/Eldoria/World4XCanon/";
            string[] expected=i<4 ? new[]{paint+"CreaturePaint/"+(i<2?"Boar":"Spawn")+".png"} :
                new[]{paint+"NearResourcePaint/Earth.jpg",paint+"NearResourcePaint/Quarry.png",paint+"NearResourcePaint/Timber.png"};
            if (!textures.SequenceEqual(expected))
                throw new InvalidOperationException("Unexpected texture ownership: "+keys[i]+" "+string.Join(", ",textures));
        }
        File.WriteAllText(evidence,JsonUtility.ToJson(new Result{commit=commit,unityVersion=Application.unityVersion,
            keys=keys,assetPaths=paths,renderers=counts},true));
    }
}
