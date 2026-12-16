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

        // A grade is a presentation of an existing completed upgrade. The
        // district and the individual workshop can level up independently.
        // Keep the baked geometry and all gameplay hit boxes unchanged.
        static readonly List<ValoriaPaintedBuilding> workshops = new List<ValoriaPaintedBuilding>(6);
        static readonly int[] grades = new int[4];
        static readonly int pigment = Shader.PropertyToID("_MainTex");
        int workshop = -1;
        string originalArt;
        MaterialPropertyBlock inks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPaint() {
            workshops.Clear();
            Array.Clear(grades, 0, grades.Length);
        }

        void OnEnable() {
            if (!paint || !paint.sharedMaterial || !paint.sharedMaterial.mainTexture) return;
            originalArt = paint.sharedMaterial.mainTexture.name;
            switch (originalArt) {
                case "sawmill_i_hd": workshop = 0; break;
                case "barracks": workshop = 1; break;
                case "granary": workshop = 2; break;
                case "stoneworks": workshop = 3; break;
                default: return;
            }
            if (!workshops.Contains(this)) workshops.Add(this);
            DressWorkshop();
        }

        void OnDisable() {
            if (workshop >= 0) workshops.Remove(this);
        }

        internal static void ApplyGrades(int mill, int barracks, int granary, int quarry) {
            if (mill == grades[0] && barracks == grades[1] && granary == grades[2] && quarry == grades[3]) return;
            grades[0] = mill;
            grades[1] = barracks;
            grades[2] = granary;
            grades[3] = quarry;
            foreach (var binding in workshops)
                if (binding) binding.DressWorkshop();
        }

        void DressWorkshop() {
            if (!paint || !paint.sharedMaterial || workshop < 0) return;
            int grade = Mathf.Clamp(grades[workshop], 1, 5);
            // The authored tier III is already bound to the scene and to the
            // late prefabs. Only load a variant when a different tier is shown.
            Texture picture = grade == 3 ? null :
                Resources.Load<Texture2D>("ValoriaCityDistricts/Guild-" + originalArt + "-" + grade);
            if (!picture) picture = paint.sharedMaterial.mainTexture;
            if (inks == null) inks = new MaterialPropertyBlock();
            paint.GetPropertyBlock(inks);
            inks.SetTexture(pigment, picture);
            paint.SetPropertyBlock(inks);
        }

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
