using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.HeroesUI
{
    /// <summary>
    /// Single non-interactive mesh for the two painted braziers and the
    /// light above the nave. The plate's cover crop also moves its lights.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HeroesHallParallaxFinish : MaskableGraphic
    {
        Rect crop;
        bool portrait;
        float nextFrame;
        public static HeroesHallParallaxFinish Install(RectTransform parent)
            =>Install(parent,new Rect(0,0,1,1),false);
        public static HeroesHallParallaxFinish Install(RectTransform parent,Rect visibleUV,bool tall)
        {
            var go=new GameObject("Hall / 2.5D live architectural foreground",
                typeof(RectTransform),typeof(CanvasRenderer),
                typeof(HeroesHallParallaxFinish));
            go.layer=parent.gameObject.layer;
            var rt=(RectTransform)go.transform;
            rt.SetParent(parent,false);
            rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
            rt.offsetMin=rt.offsetMax=Vector2.zero;
            var g=go.GetComponent<HeroesHallParallaxFinish>();
            g.crop=visibleUV;
            g.portrait=tall;
            g.color=Color.white;
            g.raycastTarget=false;
            return g;
        }
        void Update()
        {
            if(!isActiveAndEnabled||Time.unscaledTime<nextFrame)return;
            nextFrame=Time.unscaledTime+1f/15f;
            SetVerticesDirty();
        }
        static Color C(float r,float g,float b,float a)=>new Color(r,g,b,a);
        static void Q(VertexHelper vh,float x0,float y0,float x1,float y1,
            Color bottomLeft,Color bottomRight,Color topRight,Color topLeft)
        {
            if(x1<=x0||y1<=y0)return;
            int k=vh.currentVertCount;
            vh.AddVert(new Vector2(x0,y0),bottomLeft,Vector2.zero);
            vh.AddVert(new Vector2(x1,y0),bottomRight,Vector2.right);
            vh.AddVert(new Vector2(x1,y1),topRight,Vector2.one);
            vh.AddVert(new Vector2(x0,y1),topLeft,Vector2.up);
            vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
        }
        static void Ember(VertexHelper vh,Vector2 center,float rad,float breathe)
        {
            Color inner=C(.97f,.62f,.22f,.11f+breathe*.075f);
            Color outer=C(.97f,.62f,.22f,0f);
            for(int j=0;j<16;j++){
                float a=j*Mathf.PI/8f,b=(j+1)*Mathf.PI/8f;
                Vector2 pa=center+new Vector2(Mathf.Cos(a)*rad,Mathf.Sin(a)*rad*1.7f);
                Vector2 pb=center+new Vector2(Mathf.Cos(b)*rad,Mathf.Sin(b)*rad*1.7f);
                int k=vh.currentVertCount;
                vh.AddVert(center,inner,Vector2.zero);
                vh.AddVert(pa,outer,Vector2.zero);
                vh.AddVert(pb,outer,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var bounds=GetPixelAdjustedRect();
            float x=bounds.xMin,y=bounds.yMin,w=bounds.width,h=bounds.height;
            if(w<50||h<50)return;
            float t=Time.unscaledTime;
            var clear=Color.clear;
            var shade=C(.012f,.026f,.06f,.60f);
            Q(vh,x,y,x+w,y+h*.24f,shade,shade,clear,clear);
            Q(vh,x,y+h*.73f,x+w,y+h,clear,clear,shade,shade);
            if(crop.width<=0f||crop.height<=0f)return;

            // Image-space flame centres measured on the two plates. UVs
            // use a bottom-left origin, like the UI RawImage behind us.
            float scale=Mathf.Min(w,h);
            for(int i=0;i<2;++i){
                float u=portrait?.153f:.211f;
                if(i==1)u=1f-u;
                float v=portrait?.417f:.445f;
                float nx=(u-crop.x)/crop.width,ny=(v-crop.y)/crop.height;
                if(nx<0f||nx>1f||ny<0f||ny>1f)continue;
                float cx=x+w*nx,cy=y+h*ny;
                float phase=2.81f*i;
                float flicker=.50f+.28f*Mathf.Sin(3.9f*t+phase)
                    +.14f*Mathf.Sin(7.7f*t+phase)+.08f*Mathf.Cos(13f*t);
                float radius=Mathf.Min(scale*(.085f+.022f*flicker),Mathf.Min(cx-x,x+w-cx));
                Ember(vh,new Vector2(cx,cy),radius,flicker);

                // Sparks drift upward along a draft and cool over time.
                // All triangles share one canvas material with the glow.
                for(int j=0;j<12;++j){
                    float seed=j*3.71f+phase;
                    float age=Mathf.Repeat(t*(.29f+.018f*j)+seed,1f);
                    float wind=.012f*Mathf.Sin(age*5.2f+seed)+.037f*age*Mathf.Sin(seed);
                    float sx=cx+wind*scale;
                    float sy=cy+age*scale*(.11f+.068f*Mathf.Cos(seed));
                    float r=Mathf.Max(.55f,scale*.00135f)*(1f-age*.55f);
                    if(sx-r<x||sx+r>x+w||sy+2*r>y+h)continue;
                    float energy=.89f*Mathf.Sin(age*Mathf.PI);
                    var gold=C(1f,.84f-age*.31f,.30f,energy);
                    Q(vh,sx-r,sy-r,sx+r,sy+2*r,clear,clear,gold,gold);
                }
            }
        }
    }
}
