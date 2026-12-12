using System;
using System.Collections.Generic;
using UnityEngine;
using Eldoria.UI.RoyalGold.V2;

namespace Eldoria.ReferenceClean {
    public sealed class ValoriaPaintedBuilding : MonoBehaviour, IValoriaPaintedPortrait {
        [Serializable] public struct SourceBox {
            public Transform owner;
            public Bounds local;
            public Bounds previewMesh;
            public bool visible;
            public bool previewEnabled;
        }

        public SourceBox[] source;
        public MeshRenderer paint;
        public Material[] tiers;
        public Mesh[] meshes;
        public MeshFilter surface;

        public void ShowTier(int level) {
            if (tiers.Length < 2) return;
            int index = Mathf.Clamp(level - 2, 0, tiers.Length - 1);
            var material = tiers[index];
            if (surface.sharedMesh != meshes[index]) surface.sharedMesh = meshes[index];
            if (paint.sharedMaterial != material) paint.sharedMaterial = material;
        }

        public void AppendCorners(List<Vector3> points, bool visibleOnly) {
            foreach (var item in source) {
                if (visibleOnly && (!item.visible || !item.owner.gameObject.activeInHierarchy)) continue;
                // Main AddFocusBox uses MultiplyPoint3x4 on renderer.localToWorldMatrix.
                // Keep the same float operations for the retained source box, rather
                // than TransformPoint (which follows a different native math path).
                // Collider positions and the original focus algorithm are unchanged.
                var matrix = item.owner.localToWorldMatrix;
                var min = item.local.min;
                var max = item.local.max;
                for (int i = 0; i < 8; i++)
                    points.Add(matrix.MultiplyPoint3x4(new Vector3((i&1)==0?min.x:max.x,
                        (i&2)==0?min.y:max.y, (i&4)==0?min.z:max.z)));
            }
        }

        public Bounds SourceRendererBounds() {
            var points=new List<Vector3>(source.Length*8);
            foreach(var item in source) {
                if(!item.previewEnabled || !item.owner.gameObject.activeInHierarchy)continue;
                var min=item.local.min;var max=item.local.max;
                for(int i=0;i<8;i++)points.Add(item.owner.TransformPoint(new Vector3((i&1)==0?min.x:max.x,
                    (i&2)==0?min.y:max.y,(i&4)==0?min.z:max.z)));
            }
            return points.Count>0?ValoriaPortraitSurface.BoundsOf(points):new Bounds(transform.position,Vector3.zero);
        }

        public void AppendPreviewCorners(Vector3 offset, bool ignoreRootActive, List<Vector3> points) {
            foreach(var item in source) {
                if(!item.previewEnabled)continue;
                bool shown=true;
                for(var t=item.owner;t && t!=transform.parent;t=t.parent) {
                    if(t==transform && ignoreRootActive)break;
                    if(!t.gameObject.activeSelf){shown=false;break;}
                }
                if(!shown)continue;
                // Both Main preview implementations reconstruct a TRS from the
                // live rotation and lossyScale rather than copying hierarchy shear.
                var matrix=Matrix4x4.TRS(item.owner.position+offset,item.owner.rotation,item.owner.lossyScale);
                var min=item.previewMesh.min;var max=item.previewMesh.max;
                for(int i=0;i<8;i++)points.Add(matrix.MultiplyPoint3x4(new Vector3((i&1)==0?min.x:max.x,
                    (i&2)==0?min.y:max.y,(i&4)==0?min.z:max.z)));
            }
        }

        static Bounds WorldBox(SourceBox part) {
            // Transform each original renderer box once. Repeatedly expanding a
            // running float centre around every single corner accumulates a
            // different rounding error at the two granary fit passes.
            var matrix=part.owner.localToWorldMatrix;
            var e=part.local.extents;
            var result=new Bounds(matrix.MultiplyPoint3x4(part.local.center),Vector3.zero);
            result.extents=new Vector3(
                Mathf.Abs(matrix.m00)*e.x+Mathf.Abs(matrix.m01)*e.y+Mathf.Abs(matrix.m02)*e.z,
                Mathf.Abs(matrix.m10)*e.x+Mathf.Abs(matrix.m11)*e.y+Mathf.Abs(matrix.m12)*e.z,
                Mathf.Abs(matrix.m20)*e.x+Mathf.Abs(matrix.m21)*e.y+Mathf.Abs(matrix.m22)*e.z);
            return result;
        }

        public Bounds OriginalBounds() {
            // Keep the order of the original Renderer[] aggregation, including
            // its first Encapsulate, for both width and ground registration.
            var bounds=WorldBox(source[0]);
            foreach(var part in source)bounds.Encapsulate(WorldBox(part));
            return bounds;
        }
    }
}
