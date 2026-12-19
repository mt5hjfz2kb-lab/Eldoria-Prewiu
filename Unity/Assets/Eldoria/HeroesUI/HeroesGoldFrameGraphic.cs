using UnityEngine;
using UnityEngine.UI;
namespace Eldoria.HeroesUI
{
    /// <summary>
    /// Heroes screen, Ocaso premium and frameless: a soft teal veil over the
    /// heroes' own hall, with no border, inner rim or corner ornaments.
    /// Serialized fields are kept so existing prefabs/scenes keep loading;
    /// only Divider still draws, as one thin gold rule. Positions, sizes,
    /// bindings and the heroes system are untouched.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HeroesGoldFrameGraphic : MaskableGraphic
    {
        public Color Border = new Color(.92f,.76f,.45f,.75f);
        public Color InnerBorder = new Color(.04f,.22f,.26f,.9f);
        public Color SurfaceTop = new Color(.025f,.090f,.105f,.56f);
        public Color SurfaceBottom = new Color(.012f,.050f,.070f,.50f);
        public float BorderWidth = 3;
        public float Inset = 6;
        public bool CornerOrnaments = true;
        public bool Divider = false;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r=rectTransform.rect;
            if(r.width<=0||r.height<=0)return;
            // One veil across the original rect; the hall stays visible.
            Quad(vh,r.xMin,r.yMin,r.width,r.height,
                new Color(.012f,.050f,.070f,.50f),
                new Color(.025f,.090f,.105f,.56f));
            if(Divider)Quad(vh,r.xMin+12,r.center.y-.75f,r.width-24,1.5f,
                new Color(.92f,.76f,.45f,.75f),new Color(.92f,.76f,.45f,.75f));
        }
        void Quad(VertexHelper vh,float x,float y,float w,float h,Color bottom,Color top)
        {
            if(w<=0||h<=0)return;int n=vh.currentVertCount;
            vh.AddVert(new Vector3(x,y),bottom,Vector2.zero);
            vh.AddVert(new Vector3(x,y+h),top,Vector2.up);
            vh.AddVert(new Vector3(x+w,y+h),top,Vector2.one);
            vh.AddVert(new Vector3(x+w,y),bottom,Vector2.right);
            vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
        }
#if UNITY_EDITOR
        protected override void OnValidate(){base.OnValidate();SetVerticesDirty();}
#endif
    }
}

// ocaso-ci-trigger: certify exact branch HEAD in Unity (art only)
