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
        CheckImporters(evidence, commit);
    }

    [Serializable] sealed class ImportValues
    {
        public string textureSettings, decodedPixels, textureFormat, graphicsFormat, userData, bundle, variant;
        public Platform[] platforms;
        public string[] sprites;
        public string filter, wrapU, wrapV, wrapW, alphaSource;
        public bool sRGB, mips, alphaIsTransparency;
        public int width, height, mipLevels, maxSize, quality, compression;
        public long textureFileId;
        public bool crunch;
    }
    [Serializable] sealed class Platform
    {
        public string name, raw;
        public int maximumSize, format, compression, quality, resizeAlgorithm;
        public bool overridden, crunch, alphaSplit;
    }
    static Platform ReadPlatform(TextureImporter importer, string name)
    {
        var p = name == "DefaultTexturePlatform" ? importer.GetDefaultPlatformTextureSettings() : importer.GetPlatformTextureSettings(name);
        return new Platform { name=name, raw=JsonUtility.ToJson(p), maximumSize=p.maxTextureSize, format=(int)p.format,
            compression=(int)p.textureCompression, quality=p.compressionQuality, resizeAlgorithm=(int)p.resizeAlgorithm,
            overridden=p.overridden, crunch=p.crunchedCompression, alphaSplit=p.allowsAlphaSplitting };
    }
    [Serializable] sealed class ImportReceipt
    {
        public string commit, unityVersion, path, canonicalMeta, actualMeta, sourceImage, guid, referenceGuid;
        public ImportValues actual, reference;
    }

    static string Hash(byte[] bytes)
    {
        using (var hash = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    static string DecodedPixels(Texture2D texture)
    {
        var previous = RenderTexture.active;
        var render = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true);
        try
        {
            Graphics.Blit(texture, render);
            RenderTexture.active = render;
            pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0, false);
            return Hash(pixels.GetRawTextureData());
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(render);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
    }

    static ImportValues ReadImport(string path, TextureImporter importer, TextureImporterSettings settings, string[] platforms)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null || importer.GetExternalObjectMap().Count != 0)
            throw new InvalidOperationException("Unexpected texture or external object remap at " + path);
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture, out string textureGuid, out long textureFileId) ||
            textureGuid != AssetDatabase.AssetPathToGUID(path))
            throw new InvalidOperationException("Cannot identify imported texture at " + path);
        importer.ReadTextureSettings(settings);
        return new ImportValues {
            textureSettings = JsonUtility.ToJson(settings), decodedPixels = DecodedPixels(texture),
            textureFormat = texture.format.ToString(), graphicsFormat = texture.graphicsFormat.ToString(), textureFileId = textureFileId,
            width = texture.width, height = texture.height, mipLevels = texture.mipmapCount,
            maxSize = importer.maxTextureSize, quality = importer.compressionQuality,
            compression = (int)importer.textureCompression, crunch = importer.crunchedCompression,
            userData = importer.userData, bundle = importer.assetBundleName, variant = importer.assetBundleVariant,
            platforms = platforms.Select(p => ReadPlatform(importer, p)).ToArray(),
            sRGB=settings.sRGBTexture, mips=settings.mipmapEnabled, filter=settings.filterMode.ToString(),
            wrapU=settings.wrapModeU.ToString(), wrapV=settings.wrapModeV.ToString(), wrapW=settings.wrapModeW.ToString(),
            alphaSource=settings.alphaSource.ToString(), alphaIsTransparency=settings.alphaIsTransparency,
            sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Select(sprite =>
                sprite.name + "|" + JsonUtility.ToJson(sprite.rect) + "|" + JsonUtility.ToJson(sprite.pivot) +
                "|" + JsonUtility.ToJson(sprite.border) + "|" +
                sprite.pixelsPerUnit.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
                .OrderBy(s => s, StringComparer.Ordinal).ToArray()
        };
    }

    static void CheckImporters(string marker, string commit)
    {
        string output = Path.Combine(Path.GetDirectoryName(marker), "world-importers");
        const string parent = "Assets/Eldoria/World4XCanon";
        const string folder = parent + "/ValoriaWorldImporterReferences";
        if (Directory.Exists(folder) || File.Exists(folder + ".meta"))
            throw new IOException("Importer reference folder is occupied");
        Directory.CreateDirectory(Path.Combine(output, "actual"));
        Directory.CreateDirectory(Path.Combine(output, "native"));
        AssetDatabase.CreateFolder(parent, "ValoriaWorldImporterReferences");
        try
        {
            string[] targets = {"CreaturePaint/Boar.png", "CreaturePaint/Spawn.png", "NearResourcePaint/Earth.jpg",
                "NearResourcePaint/Quarry.png", "NearResourcePaint/Timber.png"};
            foreach (string name in targets)
            {
                string actualPath = "Assets/Eldoria/World4XCanon/" + name;
                string basename = Path.GetFileName(name);
                string refPath = folder + "/" + basename;
                byte[] source = File.ReadAllBytes(Path.Combine(output, "source", basename + ".meta"));
                byte[] actualMeta = File.ReadAllBytes(actualPath + ".meta");
                byte[] data = File.ReadAllBytes(actualPath);
                File.WriteAllBytes(Path.Combine(output, "actual", basename + ".meta"), actualMeta);
                var known = System.Text.Encoding.UTF8.GetString(source);
                var guid = System.Text.RegularExpressions.Regex.Match(known, @"(?m)^guid: ([a-f0-9]{32})\s*$");
                if (!guid.Success || AssetDatabase.AssetPathToGUID(actualPath) != guid.Groups[1].Value)
                    throw new InvalidOperationException("Importer GUID mismatch at " + actualPath);
                string refGuid = Guid.NewGuid().ToString("N");
                File.WriteAllBytes(refPath, data);
                File.WriteAllText(refPath + ".meta", known.Remove(guid.Groups[1].Index,32).Insert(guid.Groups[1].Index,refGuid),
                    new System.Text.UTF8Encoding(false));
                AssetDatabase.ImportAsset(refPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                if (AssetDatabase.AssetPathToGUID(refPath) != refGuid)
                    throw new InvalidOperationException("Reference importer GUID mismatch");
                string[] platforms = new[]{"DefaultTexturePlatform","Standalone","Android","iPhone","WebGL"}
                    .Concat(System.Text.RegularExpressions.Regex.Matches(known + "\n" + System.Text.Encoding.UTF8.GetString(actualMeta),
                        @"(?m)^\s*buildTarget:\s*([^\r\n]+)").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value.Trim()))
                    .Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToArray();
                var a = new TextureImporterSettings();
                var b = new TextureImporterSettings();
                var receipt = new ImportReceipt {
                    path = "Unity/" + actualPath + ".meta", commit = commit, unityVersion = Application.unityVersion,
                    guid = guid.Groups[1].Value, referenceGuid = refGuid, canonicalMeta = Hash(source),
                    actualMeta = Hash(actualMeta), sourceImage = Hash(data),
                    actual = ReadImport(actualPath, (TextureImporter)AssetImporter.GetAtPath(actualPath), a, platforms),
                    reference = ReadImport(refPath, (TextureImporter)AssetImporter.GetAtPath(refPath), b, platforms)
                };
                File.WriteAllText(Path.Combine(output, "native", basename + ".json"), JsonUtility.ToJson(receipt, true));
                if (!TextureImporterSettings.Equal(a,b) || JsonUtility.ToJson(receipt.actual) != JsonUtility.ToJson(receipt.reference))
                    throw new InvalidOperationException("Effective importer or rendered texels differ: " + actualPath);
            }
        }
        finally
        {
            if (!AssetDatabase.DeleteAsset(folder))
                throw new IOException("Could not remove temporary native importer references");
        }
    }
}
