using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.UI.RoyalGold.V2
{
    /// <summary>
    /// Ocaso premium, frameless. Resolution-independent local uGUI vertices;
    /// no textures or new shaders. Panels are a soft translucent veil over
    /// the real scene and primary actions a turquoise enamel fill, so text
    /// and icons float in their original positions with no gold rim, plate
    /// stack or corner ornament. Public fields are kept for serialized
    /// prefabs/scenes; DecorativeCorners no longer draws anything.
    /// </summary>
    [AddComponentMenu("Eldoria/UI/Royal Gold V2 Frame")]
    public sealed class RoyalGoldV2FrameGraphic : MaskableGraphic
    {
        public bool Primary;
        public bool AntiqueGoldAction;
        public bool DecorativeCorners = true;

        // Ocaso: deep teal veil, turquoise enamel action, warm gold accent.
        private static readonly Color VeilLow = new Color(.012f, .045f, .065f, .46f);
        private static readonly Color VeilHigh = new Color(.020f, .075f, .095f, .52f);
        private static readonly Color ActionBase = new Color(.030f, .240f, .270f, .96f);
        private static readonly Color ActionTop = new Color(.070f, .420f, .440f, .96f);
        private static readonly Color GoldBase = new Color(.360f, .220f, .060f, .97f);
        private static readonly Color GoldTop = new Color(.660f, .460f, .160f, .97f);

        private void FillPolygon(VertexHelper mesh, Vector2[] shape, Color low, Color high)
        {
            float bottom = float.MaxValue, top = float.MinValue;
            Vector2 center = Vector2.zero;
            foreach (var p in shape)
            {
                center += p;
                bottom = Mathf.Min(bottom, p.y);
                top = Mathf.Max(top, p.y);
            }
            center /= shape.Length;
            int offset = mesh.currentVertCount;
            mesh.AddVert(center, UnityColor(Color.Lerp(low, high, .5f)), Vector2.zero);
            foreach (var p in shape)
                mesh.AddVert(p, UnityColor(Color.Lerp(low, high, Mathf.InverseLerp(bottom, top, p.y))), Vector2.zero);
            for (int i = 0; i < shape.Length; ++i)
                mesh.AddTriangle(offset, offset + i + 1, offset + ((i + 1) % shape.Length) + 1);
        }

        private Color UnityColor(Color original) =>
            new Color(original.r * color.r, original.g * color.g, original.b * color.b,
                original.a * color.a);

        private void Plate(VertexHelper mesh, Rect outer, float inset, Color low, Color high)
        {
            var r = new Rect(outer.xMin + inset, outer.yMin + inset,
                outer.width - 2f * inset, outer.height - 2f * inset);
            if (r.width < 3f || r.height < 3f) return;
            float cut = Mathf.Min(9.5f, Mathf.Min(r.width, r.height) * .12f);
            FillPolygon(mesh, new[]
            {
                new Vector2(r.xMin + cut, r.yMin),
                new Vector2(r.xMax - cut, r.yMin),
                new Vector2(r.xMax, r.yMin + cut),
                new Vector2(r.xMax, r.yMax - cut),
                new Vector2(r.xMax - cut, r.yMax),
                new Vector2(r.xMin + cut, r.yMax),
                new Vector2(r.xMin, r.yMax - cut),
                new Vector2(r.xMin, r.yMin + cut),
            }, low, high);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width < 14f || r.height < 14f) return;
            // Selective premium framing (owner direction 2026-12-19):
            // a hairline aged-gold edge only where it earns its place --
            // primary actions and large reading panels (mail, retention,
            // context). Small cards and floats stay frameless so the
            // independent scene behind them remains the picture.
            var edgeLow = new Color(.55f, .42f, .20f, .55f);
            var edgeHigh = new Color(.92f, .76f, .45f, .55f);
            if (Primary)
            {
                Plate(vh, r, 0f, edgeLow, edgeHigh);
                Plate(vh, r, 1.5f,
                    AntiqueGoldAction ? GoldBase : ActionBase,
                    AntiqueGoldAction ? GoldTop : ActionTop);
            }
            else if (r.width >= 220f && r.height >= 96f)
            {
                Plate(vh, r, 0f, edgeLow, edgeHigh);
                Plate(vh, r, 1.5f,
                    new Color(.012f, .050f, .070f, .60f),
                    new Color(.025f, .090f, .105f, .64f));
            }
            else
            {
                Plate(vh, r, 0f, VeilLow, VeilHigh);
            }
        }
    }
}
