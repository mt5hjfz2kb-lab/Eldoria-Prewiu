using UnityEngine;
using UnityEngine.UI;
namespace Eldoria.UI.RoyalGold {
 /// <summary>Editable, resolution-independent royal frame. Vertex-colour mesh; no runtime textures or shaders.</summary>
 public sealed class RoyalFrameGraphic:MaskableGraphic {
  public bool Round; public int Variant;
  static readonly Color Gold=new Color(.66f,.51f,.27f,1), Light=new Color(.90f,.78f,.51f,1);
  Color Tint(Color c)=>c*color;
  void Poly(VertexHelper v,Vector2[] points,Color bottom,Color top){
   int start=v.currentVertCount;float lo=float.MaxValue,hi=float.MinValue;var center=Vector2.zero;
   foreach(var p in points){center+=p;lo=Mathf.Min(lo,p.y);hi=Mathf.Max(hi,p.y);}center/=points.Length;
   v.AddVert(center,Tint(Color.Lerp(bottom,top,.5f)),Vector2.zero);
   foreach(var p in points)v.AddVert(p,Tint(Color.Lerp(bottom,top,Mathf.InverseLerp(lo,hi,p.y))),Vector2.zero);
   for(int i=0;i<points.Length;i++)v.AddTriangle(start,start+1+i,start+1+(i+1)%points.Length);
  }
  void Plate(VertexHelper v,Rect r,float inset,Color low,Color high){
   r=new Rect(r.x+inset,r.y+inset,Mathf.Max(0,r.width-2*inset),Mathf.Max(0,r.height-2*inset));
   if(Round){var p=new Vector2[64];for(int i=0;i<p.Length;i++){float a=i*Mathf.PI*2/p.Length;p[i]=r.center+new Vector2(Mathf.Cos(a)*r.width/2,Mathf.Sin(a)*r.height/2);}Poly(v,p,low,high);}
   else{float c=Mathf.Min(12,Mathf.Min(r.width,r.height)/5);Poly(v,new[]{new Vector2(r.xMin+c,r.yMin),new Vector2(r.xMax-c,r.yMin),new Vector2(r.xMax,r.yMin+c),new Vector2(r.xMax,r.yMax-c),new Vector2(r.xMax-c,r.yMax),new Vector2(r.xMin+c,r.yMax),new Vector2(r.xMin,r.yMax-c),new Vector2(r.xMin,r.yMin+c)},low,high);}
  }
  protected override void OnPopulateMesh(VertexHelper vh){
   // Ocaso premium, selective framing (owner direction 2026-12-19):
   // the scene breathes frameless (city, world, Vigilantes), while large
   // panels that carry reading hierarchy (modals, building detail,
   // missions) get one thin aged-gold edge over a deeper teal veil.
   // No studs, no plate stack, nothing moved or re-bound.
   vh.Clear();var r=rectTransform.rect;if(r.width<8||r.height<8)return;
   if(Round){
    // Navigation/action medallions keep a thin enamel rim so the icon
    // still reads as a touch target in its original position.
    Plate(vh,r,0,new Color(.55,.42,.20,.95f),new Color(.92,.76,.45,.95f));
    Plate(vh,r,3f,new Color(.04,.22,.26,.92f),new Color(.07,.34,.38,.92f));
   }else if(r.width>=220f&&r.height>=96f){
    // Reading panel: hairline aged-gold edge, deeper veil inside.
    Plate(vh,r,0,new Color(.55,.42,.20,.60f),new Color(.92,.76,.45,.60f));
    Plate(vh,r,1.5f,new Color(.012,.050,.070,.62f),new Color(.025,.090,.105,.66f));
   }else{
    // Chips and small floats stay frameless over the scene.
    Plate(vh,r,0,new Color(.02,.05,.09,.42f),new Color(.02,.05,.09,.42f));
   }
  }
 }
}
