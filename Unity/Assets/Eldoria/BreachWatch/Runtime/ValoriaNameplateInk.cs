using Eldoria.UI.RoyalGold;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    // Restrict the artwork to the exposed part of a regional label.
    // The full Button, raycast rectangle, handler and sibling order stay intact.
    [DisallowMultipleComponent]
    public sealed class ValoriaNameplateInk : BaseMeshEffect
    {
        BuildingLabel owner;
        RectTransform plate;
        RawImage symbol;
        Rect ink;
        readonly Vector3[] corners=new Vector3[4];

        public void Bind(BuildingLabel label)
        {
            owner=label;
            plate=(RectTransform)transform;
            ink=plate.rect;
            string key=label.name switch
            {
                "Guidance hunt-wolf"=>"World4X/Illustrated/Wolf",
                "Guidance meat-valoria"=>"VigiliaArt/FreshArt/food",
                "Guidance quarry-valoria"=>"VigiliaArt/FreshArt/stone",
                "Guidance forest-valoria"=>"VigiliaArt/FreshArt/wood",
                _=>null
            };
            if(key==null)return;
            var texture=Resources.Load<Texture2D>(key);
            if(!texture)return;
            var node=new GameObject("Compact map symbol",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
            node.layer=gameObject.layer;
            node.transform.SetParent(plate,false);
            symbol=node.GetComponent<RawImage>();
            symbol.texture=texture;
            symbol.raycastTarget=false;
            node.SetActive(false);
        }

        static float Score(Rect r)=>r.width<1f || r.height<1f ? 0f :
            Mathf.Min(r.width,120f)*Mathf.Min(r.height,36f)*Mathf.Min(1f,Mathf.Min(r.width,r.height)/22f);

        void Exclude(ref Rect free,RectTransform obstacle)
        {
            obstacle.GetWorldCorners(corners);
            var a=plate.InverseTransformPoint(corners[0]);
            var b=plate.InverseTransformPoint(corners[2]);
            const float gap=2f;
            if(a.x>=free.xMax+gap || b.x<=free.xMin-gap ||
               a.y>=free.yMax+gap || b.y<=free.yMin-gap)return;
            var left=Rect.MinMaxRect(free.xMin,free.yMin,a.x-gap,free.yMax);
            var right=Rect.MinMaxRect(b.x+gap,free.yMin,free.xMax,free.yMax);
            var below=Rect.MinMaxRect(free.xMin,free.yMin,free.xMax,a.y-gap);
            var above=Rect.MinMaxRect(free.xMin,b.y+gap,free.xMax,free.yMax);
            var side=Score(left)>Score(right)?left:right;
            var vertical=Score(below)>Score(above)?below:above;
            free=Score(side)>Score(vertical)?side:vertical;
            if(Score(free)==0f)free=default;
        }

        public void Fit(RectTransform panel)
        {
            if(!isActiveAndEnabled || !owner || !owner.Layer || !owner.Label)return;
            Rect full=plate.rect,free=full;
            if(panel && panel.gameObject.activeInHierarchy)Exclude(ref free,panel);
            for(int i=owner.Layer.childCount-1;i>owner.transform.GetSiblingIndex() && free.width>0f;i--)
            {
                var node=owner.Layer.GetChild(i);
                if(!node.gameObject.activeInHierarchy || !node.TryGetComponent<BuildingLabel>(out var other) ||
                   !other.Select || !other.Select.isActiveAndEnabled)continue;
                Exclude(ref free,(RectTransform)other.Select.transform);
            }
            if(free!=ink){ink=free;graphic.SetVerticesDirty();}
            bool readable=free.width>=18f && free.height>=15f;
            var caption=owner.Label;
            bool compact=readable && symbol && free.width<caption.preferredWidth*.76f+12f;
            if(symbol)
            {
                if(symbol.gameObject.activeSelf!=compact)symbol.gameObject.SetActive(compact);
                if(compact)
                {
                    float size=Mathf.Min(free.width,free.height)*.82f;
                    symbol.rectTransform.sizeDelta=new Vector2(size,size);
                    symbol.rectTransform.localPosition=free.center;
                }
            }
            caption.canvasRenderer.SetAlpha(readable && !compact ? 1f:0f);
            if(!readable || compact)return;
            // Do not change fontSize: BuildingLabel uses it to size the original target.
            caption.resizeTextForBestFit=true;
            caption.resizeTextMinSize=10;
            caption.resizeTextMaxSize=caption.fontSize;
            var inset=new Vector2(10f,Mathf.Min(5f,free.height*.10f));
            var text=caption.rectTransform;
            if(text.offsetMin!=free.min-full.min+inset)text.offsetMin=free.min-full.min+inset;
            if(text.offsetMax!=free.max-full.max-inset)text.offsetMax=free.max-full.max-inset;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive() || !plate || ink==plate.rect)return;
            var vertex=new UIVertex();
            for(int i=0;i<mesh.currentVertCount;i++)
            {
                mesh.PopulateUIVertex(ref vertex,i);
                if(ink.width<18f || ink.height<15f)vertex.color=new Color32(0,0,0,0);
                else vertex.position=Rect.NormalizedToPoint(ink,Rect.PointToNormalized(plate.rect,vertex.position));
                mesh.SetUIVertex(vertex,i);
            }
        }
    }
}
