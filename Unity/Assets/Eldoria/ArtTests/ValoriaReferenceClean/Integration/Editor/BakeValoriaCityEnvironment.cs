using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BakeValoriaCityEnvironment {
    const string Art = "Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/";
    [Serializable] class Binding { public long renderer; public long filter; public string texture; }
    [Serializable] class ListData { public Binding[] bindings; }

    public static void Apply(Scene scene,Camera camera) {
        var file = Path.GetFullPath(Path.Combine(Application.dataPath,"../../tools/valoria-main-art-migration/city/environment.json"));
        var bindings = JsonUtility.FromJson<ListData>("{\"bindings\":"+File.ReadAllText(file)+"}").bindings;
        var byId=scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true))
            .ToDictionary(r=>(long)GlobalObjectId.GetGlobalObjectIdSlow(r).targetObjectId);
        foreach(var binding in bindings) {
            var renderer=byId[binding.renderer];
            var filter=renderer.GetComponent<MeshFilter>();
            if(!filter || (long)GlobalObjectId.GetGlobalObjectIdSlow(filter).targetObjectId!=binding.filter)
                throw new InvalidOperationException("Source mesh mismatch "+binding.renderer);
            var bounds=renderer.localBounds;
            var old=filter.sharedMesh;
            var material=BakeValoriaCityPaint.MaterialFor(binding.texture);
            var mesh=PaintedQuad(renderer,camera,material,bounds);
            // Main uses the disabled pine roots' bounds for the quarry tree test.
            mesh.bounds=old.bounds;
            AssetDatabase.CreateAsset(mesh,Art+"env-"+binding.renderer+".asset");
            filter.sharedMesh=mesh;
            renderer.sharedMaterials=new[]{material};
        }
        GroupedCityPaint.Apply(byId,camera,Path.GetDirectoryName(file));
        ReplacePaving(byId[718051767],"OrganicCobbleRoad.png",3.2f);
        ReplacePaving(byId[2081606698],"DistrictPaving.jpg",3f);
        ReplacePaving(byId[1279767840],"DistrictPaving.jpg",3f);
        var terrain=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Terrain>(true))
            .Single(t=>(long)GlobalObjectId.GetGlobalObjectIdSlow(t).targetObjectId==1423032818);
        ReplaceMeadow(terrain);
        BindBakedLightingToCity(scene);
    }

    // The original LightingDataAsset links back to Valoria_Reference_Clean.unity.
    // That scene references retired shrub meshes. Preserve the Unity 6.3 bake
    // verbatim except for its one external scene GUID in the serialized file header.
    static void BindBakedLightingToCity(Scene scene) {
        const string historicalGuid = "05b7642946ba5934ba822f4204a83e1a";
        const string cityGuid = "844fa996370938f43b54f155a88571f5";
        const string sourceGuid = "6edb5fc6af13c8847b361eabe53f6c1c";
        const string expectedSource = "35a5505c8e3271acfa2acb9c0ea39b798aa547233f9b764424f10033141f4fbd";
        const string expectedCity = "d44f85afd7a4a3707293cf091c961451c204a29387de8744af57442d0fa683c5";
        const string destination = Art + "CityBakedLighting.asset";
        var original = Lightmapping.GetLightingDataAssetForScene(scene);
        var source = AssetDatabase.GUIDToAssetPath(sourceGuid);
        if (!original || AssetDatabase.GetAssetPath(original) != source || AssetDatabase.AssetPathToGUID(scene.path) != cityGuid)
            throw new InvalidOperationException("Unexpected city or baked lighting input");
        if (File.Exists(destination)) throw new InvalidOperationException("City lighting output already exists");
        var bytes = File.ReadAllBytes(source);
        if (GroupedCityPaint.Sha(bytes) != expectedSource)
            throw new InvalidOperationException("Baked lighting layout changed; review its external scene reference");
        const int sceneGuidOffset = 0x4355;
        var expected = UnityGuidBytes(historicalGuid);
        if (!bytes.Skip(sceneGuidOffset).Take(expected.Length).SequenceEqual(expected))
            throw new InvalidOperationException("Original lighting backlink differs");
        UnityGuidBytes(cityGuid).CopyTo(bytes,sceneGuidOffset);
        if (GroupedCityPaint.Sha(bytes) != expectedCity) throw new InvalidOperationException("Baked lighting content changed");
        File.WriteAllBytes(destination,bytes);
        AssetDatabase.ImportAsset(destination,ImportAssetOptions.ForceSynchronousImport);
        var lighting = AssetDatabase.LoadAssetAtPath<LightingDataAsset>(destination);
        if (!lighting) throw new InvalidOperationException("City lighting could not be imported");
        var direct = AssetDatabase.GetDependencies(destination,false);
        if (!direct.Contains(scene.path) || direct.Contains(AssetDatabase.GUIDToAssetPath(historicalGuid)))
            throw new InvalidOperationException("Imported lighting has the wrong scene backlink");
        Lightmapping.SetLightingDataAssetForScene(scene,lighting);
        if (Lightmapping.GetLightingDataAssetForScene(scene) != lighting)
            throw new InvalidOperationException("City lighting could not be assigned");
    }

    static byte[] UnityGuidBytes(string guid) {
        // Binary FileIdentifier GUIDs store the low nibble first in each pair.
        var bytes = new byte[16];
        for (int i=0; i<bytes.Length; i++) {
            int value = Convert.ToInt32(guid.Substring(2*i,2),16);
            bytes[i] = (byte)((value>>4) | ((value&15)<<4));
        }
        return bytes;
    }

    static void ReplacePaving(MeshRenderer renderer,string filename,float meters) {
        var map=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+filename);
        var shader=Shader.Find("Eldoria/Valoria City Paving");
        if(!map || !shader)throw new InvalidOperationException("Missing street material "+filename);
        var path=Art+Path.GetFileNameWithoutExtension(filename)+"-paving.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material) {
            material=new Material(shader){mainTexture=map};
            material.SetFloat("_Meters",meters);
            var earth = AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"HaulersEarth.jpg");
            if (!earth) throw new InvalidOperationException("Missing donor earth paint");
            material.SetTexture("_Earth",earth);
            if (filename=="OrganicCobbleRoad.png") {
                var cobble = AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"DistrictPaving.jpg");
                if (!cobble) throw new InvalidOperationException("Missing donor cobble paint");
                material.SetTexture("_DistrictPaving",cobble);
                material.SetFloat("_CityRoad",1f);
                material.EnableKeyword("_CITY_ROAD");
            }
            AssetDatabase.CreateAsset(material,path);
        }
        renderer.sharedMaterials=Enumerable.Repeat(material,renderer.sharedMaterials.Length).ToArray();
    }

    static Mesh PaintedQuad(Renderer renderer,Camera camera,Material material,Bounds bounds) {
        var t=renderer.transform; var view=camera.transform;
        var low=Vector3.positiveInfinity; var high=Vector3.negativeInfinity;
        for(int i=0;i<8;i++) {
            var corner=new Vector3((i&1)==0?bounds.min.x:bounds.max.x,(i&2)==0?bounds.min.y:bounds.max.y,(i&4)==0?bounds.min.z:bounds.max.z);
            var p=view.InverseTransformPoint(t.TransformPoint(corner));
            low=Vector3.Min(low,p);high=Vector3.Max(high,p);
        }
        var texture=material.mainTexture;
        var ratio=(float)texture.width/texture.height;
        var h=Mathf.Min(high.y-low.y,(high.x-low.x)/ratio);
        var center=new Vector3((low.x+high.x)*.5f,low.y,(low.z+high.z)*.5f);
        var source=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
        var uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
        var mesh=new Mesh{name=renderer.name};
        mesh.vertices=uv.Select(q=>t.InverseTransformPoint(view.TransformPoint(center+
            new Vector3((q.x-source.spritePivot.x)*h*ratio,(q.y-source.spritePivot.y)*h,0)))).ToArray();
        mesh.uv=uv;mesh.triangles=new[]{0,2,1,1,2,3};mesh.RecalculateNormals();
        return mesh;
    }

    static void ReplaceMeadow(Terrain terrain) {
        var original=terrain.terrainData;
        var collider=terrain.GetComponent<TerrainCollider>();
        if(!collider || collider.terrainData!=original) throw new InvalidOperationException("Unrecognised collision terrain");
        var src=AssetDatabase.GetAssetPath(original);
        var dst=Art+"CityGround.asset";
        if(!AssetDatabase.CopyAsset(src,dst))throw new InvalidOperationException("Cannot clone the city terrain");
        var data=AssetDatabase.LoadAssetAtPath<TerrainData>(dst);
        var layers=data.terrainLayers;
        var meadow=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"BastionMeadow.jpg");
        if(!meadow)throw new InvalidOperationException("Missing Experimental meadow");
        var earth=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"HaulersEarth.jpg");
        if(!earth) throw new InvalidOperationException("Missing Experimental earth");
        if(layers.Length<3 || AssetDatabase.AssetPathToGUID(src)!="ad1b0f6782513a645b6383eeea256330")throw new InvalidOperationException("Unexpected Main city terrain layers");
        for(int i=0;i<layers.Length;i++){
            var layer=layers[i];
            // ValoriaGeographyContinuityV1 transfers grass weights (0,1) to
            // worn ground (2). Preserve every other authored layer unchanged.
            if(i>2)continue;
            bool grass=i<2;
            var replacement=UnityEngine.Object.Instantiate(layer);
            replacement.name=layer.name;
            replacement.diffuseTexture=grass?meadow:earth;
            if(i==0)replacement.tileSize=new Vector2(6.5f,6.5f);
            AssetDatabase.CreateAsset(replacement,Art+"GroundLayer-"+i+".terrainlayer");
            layers[i]=replacement;
        }
        data.terrainLayers=layers;EditorUtility.SetDirty(data);
        if(data.size!=original.size || data.heightmapResolution!=original.heightmapResolution ||
           !Equal(data.GetHeights(0,0,data.heightmapResolution,data.heightmapResolution),original.GetHeights(0,0,original.heightmapResolution,original.heightmapResolution)) ||
           !Equal(data.GetHoles(0,0,data.holesResolution,data.holesResolution),original.GetHoles(0,0,original.holesResolution,original.holesResolution)) ||
           !Equal(data.GetAlphamaps(0,0,data.alphamapWidth,data.alphamapHeight),original.GetAlphamaps(0,0,original.alphamapWidth,original.alphamapHeight)))
           throw new InvalidOperationException("Terrain shape, holes or splat coverage changed");
        terrain.terrainData=data; collider.terrainData=data;
    }

    static bool Equal(Array left,Array right) {
        return left.Length==right.Length && left.Cast<object>().SequenceEqual(right.Cast<object>());
    }
}

static class GroupedCityPaint {
    const string Art = "Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/";
    [Serializable] sealed class Piece { public Vector3 low, high, anchor; }
    [Serializable] sealed class Group {
        public long renderer, filter;
        public string name, guid, sourceSha256;
        public Piece[] pieces;
        public string[] textures;
    }
    [Serializable] sealed class SpriteSource {
        public string name, guid, sha256;
        public int width, height;
        public float alphaWidth, alphaTop;
    }
    [Serializable] sealed class Catalog { public Group[] groups; public SpriteSource[] sprites; }

    internal static string Sha(byte[] bytes) {
        using (var hash = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    public static void Apply(Dictionary<long,MeshRenderer> renderers, Camera camera, string directory) {
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(directory, "city-foliage.json")));
        var sources = catalog.sprites.ToDictionary(s => s.name);
        foreach (var source in sources.Values) {
            string path = Art + source.name + ".png";
            if (AssetDatabase.AssetPathToGUID(path) != source.guid || Sha(File.ReadAllBytes(path)) != source.sha256)
                throw new InvalidOperationException("Unexpected foliage image: " + path);
        }
        foreach (var group in catalog.groups) {
            var renderer = renderers[group.renderer];
            var filter = renderer.GetComponent<MeshFilter>();
            if (!filter || filter.name != group.name || filter.GetComponent<Collider>() ||
                (long)GlobalObjectId.GetGlobalObjectIdSlow(filter).targetObjectId != group.filter)
                throw new InvalidOperationException("Unexpected foliage component: " + group.name);
            string path = AssetDatabase.GetAssetPath(filter.sharedMesh);
            if (AssetDatabase.AssetPathToGUID(path) != group.guid)
                throw new InvalidOperationException("Unexpected foliage source: " + path);
            if (Sha(File.ReadAllBytes(path)) != group.sourceSha256 &&
                Sha(System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n", "\n"))) != group.sourceSha256)
                throw new InvalidOperationException("Foliage coordinates changed: " + path);
            var materials = group.textures.Select(BakeValoriaCityPaint.MaterialFor).ToArray();
            var pivots = group.textures.Select(name => ((TextureImporter)AssetImporter.GetAtPath(Art+name+".png")).spritePivot).ToArray();
            var vertices = new List<Vector3>(group.pieces.Length * 4);
            var uvs = new List<Vector2>(group.pieces.Length * 4);
            var indices = materials.Select(_ => new List<int>()).ToArray();
            for (int i=0; i<group.pieces.Length; i++) {
                int slot=i%materials.Length;
                var art=sources[group.textures[slot]];
                AppendCard(renderer.transform,camera.transform,group.pieces[i],art,pivots[slot],vertices,uvs,indices[slot]);
            }
            var mesh = new Mesh { name=group.name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uvs);
            mesh.subMeshCount=materials.Length;
            for (int slot=0;slot<materials.Length;slot++) mesh.SetTriangles(indices[slot],slot,false);
            mesh.RecalculateNormals();
            mesh.bounds=filter.sharedMesh.bounds;
            AssetDatabase.CreateAsset(mesh,Art+"env-"+group.renderer+".asset");
            filter.sharedMesh=mesh;
            renderer.sharedMaterials=materials;
        }
    }

    public static void VerifySavedScene(string path) {
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var dependencies = new HashSet<string>(AssetDatabase.GetDependencies(path, true));
        if (dependencies.Contains(AssetDatabase.GUIDToAssetPath("05b7642946ba5934ba822f4204a83e1a")) ||
            dependencies.Contains(AssetDatabase.GUIDToAssetPath("6edb5fc6af13c8847b361eabe53f6c1c")) ||
            !dependencies.Contains(Art+"CityBakedLighting.asset"))
            throw new InvalidOperationException("Saved city lighting still resolves historical scene content");
        var file = Path.GetFullPath(Path.Combine(Application.dataPath,"../../tools/valoria-main-art-migration/city/city-foliage.json"));
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(file));
        foreach (var group in catalog.groups) {
            var original = AssetDatabase.GUIDToAssetPath(group.guid);
            var replacement = Art+"env-"+group.renderer+".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(replacement);
            if (dependencies.Contains(original) || !dependencies.Contains(replacement) || !mesh ||
                mesh.vertexCount != 4*group.pieces.Length || mesh.subMeshCount != group.textures.Length ||
                mesh.triangles.Length != 6*group.pieces.Length)
                throw new InvalidOperationException($"Incorrect saved foliage {group.name}: original={dependencies.Contains(original)}, replacement={dependencies.Contains(replacement)}, vertices={(mesh ? mesh.vertexCount : -1)}, submeshes={(mesh ? mesh.subMeshCount : -1)}, indices={(mesh ? mesh.triangles.Length : -1)}");
            Debug.Log("VALORIA_FOLIAGE_REPLACED "+group.name+" anchors="+group.pieces.Length+" previous="+original+" current="+replacement);
        }
    }

    static void AppendCard(Transform owner, Transform camera, Piece piece, SpriteSource art,
        Vector2 pivot, List<Vector3> vertices, List<Vector2> uvs, List<int> indices) {
        var origin=camera.InverseTransformPoint(owner.TransformPoint(piece.anchor));
        var low=Vector3.positiveInfinity;
        var high=Vector3.negativeInfinity;
        for(int corner=0;corner<8;corner++) {
            var point=new Vector3((corner&1)==0?piece.low.x:piece.high.x,
                (corner&2)==0?piece.low.y:piece.high.y,(corner&4)==0?piece.low.z:piece.high.z);
            var view=camera.InverseTransformPoint(owner.TransformPoint(point));
            low=Vector3.Min(low,view); high=Vector3.Max(high,view);
        }
        float ratio=(float)art.width/art.height;
        float height=Mathf.Min((high.x-low.x)/(art.alphaWidth*ratio),(high.y-origin.y)/(art.alphaTop-pivot.y));
        if (!(height>0) || float.IsInfinity(height)) throw new InvalidOperationException("Invalid foliage scale: "+art.name);
        int first=vertices.Count;
        for(int i=0;i<4;i++) {
            var uv=new Vector2(i&1,i>>1);
            var offset=new Vector3((uv.x-pivot.x)*height*ratio,(uv.y-pivot.y)*height,0);
            vertices.Add(owner.InverseTransformPoint(camera.TransformPoint(origin+offset)));
            uvs.Add(uv);
        }
        var contact=vertices[first]+pivot.x*(vertices[first+1]-vertices[first])+pivot.y*(vertices[first+2]-vertices[first]);
        if ((contact-piece.anchor).sqrMagnitude>.000001f) throw new InvalidOperationException("Foliage pivot moved");
        indices.Add(first); indices.Add(first+2); indices.Add(first+1);
        indices.Add(first+1); indices.Add(first+2); indices.Add(first+3);
    }
}
