using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eldoria.ReferenceClean
{
    public sealed class ValoriaFissurePaint : MonoBehaviour
    {
        ValoriaPaintedBuilding projection;
        Material material;
        Texture openPaint, closedPaint;
        int[] openOnly;
        bool closed;

        public static void Bind(GameObject model)
        {
            var owner = model.transform.parent.gameObject.AddComponent<ValoriaFissurePaint>();
            owner.projection = model.AddComponent<ValoriaPaintedBuilding>();
            owner.projection.paint = model.GetComponentInChildren<MeshRenderer>(true);
            if (owner.projection.paint.transform == model.transform)
                throw new InvalidOperationException("Missing physical fissure surface transform");
            owner.projection.surface = owner.projection.paint.GetComponent<MeshFilter>();
            owner.projection.tiers = Array.Empty<Material>();
            owner.projection.meshes = Array.Empty<Mesh>();
            var bounds = new List<ValoriaPaintedBuilding.SourceBox>();
            var open = new List<int>();
            foreach (var end in model.GetComponentsInChildren<Transform>(true))
            {
                if (!end.name.StartsWith("ValoriaBox_", StringComparison.Ordinal) ||
                    !end.name.EndsWith("_a", StringComparison.Ordinal)) continue;
                var opposite = end.parent.Find(end.name.Substring(0, end.name.Length - 1) + "b");
                if (!opposite) throw new InvalidOperationException("Missing fissure box corner " + end.name);
                var box = new Bounds(LocalPoint(end,model.transform), Vector3.zero);
                box.Encapsulate(LocalPoint(opposite,model.transform));
                if (end.name.EndsWith("_open_a", StringComparison.Ordinal)) open.Add(bounds.Count);
                Destroy(end.gameObject);
                Destroy(opposite.gameObject);
                bounds.Add(new ValoriaPaintedBuilding.SourceBox {
                    owner = model.transform, local = box, previewMesh = box, visible = true, previewEnabled = true
                });
            }
            if (bounds.Count != 15 || open.Count != 3)
                throw new InvalidOperationException("Incomplete original fissure bounds");
            owner.projection.source = bounds.ToArray();
            owner.openOnly = open.ToArray();
            owner.openPaint = Resources.Load<Texture2D>("World4X/ValoriaChapterFault");
            owner.closedPaint = Resources.Load<Texture2D>("World4X/ValoriaChapterSealedFault");
            if (!owner.openPaint || !owner.closedPaint)
                throw new InvalidOperationException("Missing open or closed private fissure painting");
            var shader = Resources.Load<Shader>("World4X/ValoriaPrivateFissurePaint");
            if (!shader) throw new InvalidOperationException("Missing private fissure shader");
            owner.material = new Material(shader);
            owner.projection.paint.sharedMaterial = owner.material;
            owner.ApplyPaint(false);
        }

        static Vector3 LocalPoint(Transform point, Transform root)
        {
            var result = point.localPosition;
            for (var parent = point.parent; parent != root; parent = parent.parent)
                result = Matrix4x4.TRS(parent.localPosition,parent.localRotation,parent.localScale).MultiplyPoint3x4(result);
            return result;
        }

        void ApplyPaint(bool sealedScar)
        {
            var texture = sealedScar ? closedPaint : openPaint;
            material.mainTexture = texture;
            material.SetFloat("_FaultLight",sealedScar ? 0f : 1f);
            float width = sealedScar ? 16f/18f : 1f;
            // Fit in XZ. Both imported illustrated states keep their native aspect.
            projection.paint.transform.localScale = new Vector3(width,1f,width * texture.height / texture.width);
        }

        public void SetClosed(bool value)
        {
            if (closed == value) return;
            closed = value;
            ApplyPaint(value);
            foreach (var index in openOnly)
            {
                projection.source[index].visible = !value;
                projection.source[index].previewEnabled = !value;
            }
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
