using System;
using UnityEngine;

namespace Eldoria.ReferenceClean
{
    public sealed class ValoriaFoodReservePaint : MonoBehaviour
    {
        Mesh drawing;
        Material pigment;

        public static void Install(GameObject encounter)
        {
            // This same boar prefab is needed by the hunt and the regional fauna.
            // Read its native bounds without spawning animal renderers for the cache.
            var animal = Resources.Load<GameObject>("World4X/Creatures/RockBoarNear");
            var source = animal ? animal.GetComponent<MeshRenderer>() : null;
            var texture = Resources.Load<Texture2D>("World4X/ValoriaHunterCache");
            if (!source || !texture || source.sharedMaterial.shader.name != "Eldoria/World4X/PaintedCreature")
                throw new InvalidOperationException("Missing canonical reserve paint or footprint");

            var parent = encounter.transform;
            var first = FitSourceBox(parent,source.localBounds,Vector3.zero,3.6f);
            var second = FitSourceBox(parent,source.localBounds,new Vector3(2f,0f,2.8f),2.6f);
            var box = first.local;
            box.Encapsulate(second.local);

            var owner = encounter.AddComponent<ValoriaFoodReservePaint>();
            var low = box.min;
            var high = box.max;
            owner.drawing = new Mesh {
                name = "Valoria food reserve",
                vertices = new[]{low,new Vector3(high.x,low.y,low.z),high,new Vector3(low.x,high.y,high.z)},
                uv = new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up},
                triangles = new[]{0,1,2,0,2,3},
                bounds = box
            };
            owner.pigment = new Material(source.sharedMaterial){name="Valoria hunter cache",mainTexture=texture};
            owner.pigment.SetVector("_HullCenter",box.center);
            owner.pigment.SetVector("_HullExtents",box.extents);
            owner.pigment.SetFloat("_PictureAspect",(float)texture.width/texture.height);
            owner.pigment.SetFloat("_Foot",.104387f);

            var projection = encounter.AddComponent<ValoriaPaintedBuilding>();
            // The canonical world layer pass assigns layer 29 to every
            // renderer's GameObject. Main's encounter collider and WorldHotspot
            // must remain together on layer 8 for the existing Pick raycast.
            // Keep the sole painting on a passive identity child, as Main's
            // two source model children were. No extra collider or hotspot.
            var visual = new GameObject("Valoria / food reserve painting");
            visual.transform.SetParent(parent,false);
            visual.layer = 29;
            projection.surface = visual.AddComponent<MeshFilter>();
            projection.surface.sharedMesh = owner.drawing;
            projection.paint = visual.AddComponent<MeshRenderer>();
            projection.paint.sharedMaterial = owner.pigment;
            projection.paint.shadowCastingMode = source.shadowCastingMode;
            projection.paint.receiveShadows = source.receiveShadows;
            projection.source = new[]{first,second};
            projection.tiers = Array.Empty<Material>();
            projection.meshes = Array.Empty<Mesh>();
        }

        static ValoriaPaintedBuilding.SourceBox FitSourceBox(Transform parent,Bounds original,Vector3 site,float width)
        {
            var world = parent.localToWorldMatrix;
            var ext = original.extents;
            var x = world.MultiplyVector(new Vector3(ext.x,0f,0f));
            var y = world.MultiplyVector(new Vector3(0f,ext.y,0f));
            var z = world.MultiplyVector(new Vector3(0f,0f,ext.z));
            var half = new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),
                Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),
                Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
            float scale = width / (2f*Mathf.Max(half.x,half.z));
            var centre = original.center*scale;
            var contact = world.MultiplyPoint3x4(centre)-Vector3.up*(half.y*scale);
            var fitted = new Bounds(centre+site-parent.InverseTransformPoint(contact),original.size*scale);
            return new ValoriaPaintedBuilding.SourceBox {
                owner=parent,local=fitted,previewMesh=fitted,visible=true,previewEnabled=true
            };
        }

        void OnDestroy()
        {
            if (drawing) Destroy(drawing);
            if (pigment) Destroy(pigment);
        }
    }
}
