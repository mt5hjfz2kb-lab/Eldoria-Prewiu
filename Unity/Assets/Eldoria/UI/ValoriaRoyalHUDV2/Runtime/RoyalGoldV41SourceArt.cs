using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.UI.RoyalGold.V2
{
    // Approved source pixels or a cached render of the owner-selected model. No flattened UI or invented numbers,
    // runtime download or additional Canvas. See source provenance beside textures.
    public static class RoyalGoldV41SourceArt
    {
        static readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        public static System.Func<Sprite> LyraPortraitProvider;
        // One non-readable texture per family. Sprite views share the same
        // GPU allocation. Keep the centre seam out of bilinear samples.
        static Sprite Diptych(string key,string resource,bool right)
        {
            if(sprites.TryGetValue(key,out var cached)&&cached)return cached;
            var sheet=Resources.Load<Texture2D>(resource);
            if(!sheet || sheet.width<16 || sheet.height<8)return null;
            float cell=sheet.width*.5f;
            var bounds=new Rect((right?cell:0)+2f,2f,cell-4f,sheet.height-4f);
            var view=Sprite.Create(sheet,bounds,new Vector2(.5f,.5f),100f,0,
                SpriteMeshType.FullRect,Vector4.zero,false);
            view.name=key;
            sprites[key]=view;
            return view;
        }

        public static Sprite PaintedHero(string id)
        {
            if(id!="aldric"&&id!="lyra")return null;
            return Diptych(id=="lyra"?"Sunfall / Lyra":"Sunfall / Aldric",
                "EldoriaV41/sunfall-portraits",id=="lyra");
        }

        public static Sprite HeroPortrait(string id)
        {
            // Profile rotation still uses ReadModelRoot. Menus and march
            // slots need no offscreen readback to show a character face.
            var painted=PaintedHero(id);
            if(painted)return painted;
            if(id=="aldric")return Get("ValoriaModular25D/UI/CoronaBrecha/aldric_guardian");
            if(id!="lyra")return null;
            // The live 3D Lyra portrait is loaded asynchronously. During
            // that first second the provider may legitimately return null.
            // Do not replace an approved heroine with an empty silhouette:
            // display the exact owner-approved illustration until the
            // canonical model render becomes available, then switch over.
            if(LyraPortraitProvider!=null)
            {
                var realModelPortrait=LyraPortraitProvider();
                if(realModelPortrait)return realModelPortrait;
            }
            const string key="approved-lyra-portrait";
            if(sprites.TryGetValue(key,out var cached))return cached;
            var source=Resources.Load<Texture2D>("EldoriaV41/HeroesApprovedMaster");
            if(source==null || source.width!=1536 || source.height!=1024)return null;
            // Exact, text-free face from the owner's six-screen master.
            // No mockup number, skill label or silhouette is rendered as live UI.
            var portrait=Sprite.Create(source,new Rect(1224,182,148,180),
                new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            sprites[key]=portrait;return portrait;
        }
        public static Sprite Get(string id,int border=0)
        {
            string key=id+":"+border;
            if(sprites.TryGetValue(key,out var cached)&&cached)return cached;
            const string recruit="ValoriaModular25D/UI/CoronaBrecha/arquera";
            const string veteran=recruit+"_veterana";
            if(border==0 && (id==recruit||id==veteran)){
                var guard=Diptych(key,"EldoriaV41/sunfall-guard",id==veteran);
                if(guard)return guard;
            }
            bool corona=id.StartsWith("ValoriaModular25D/UI/CoronaBrecha/",System.StringComparison.Ordinal);
            if(corona){
                var imported=Resources.Load<Sprite>(id);
                if(imported){sprites[key]=imported;return imported;}
            }
            var texture=Resources.Load<Texture2D>(corona?id:"EldoriaV41/"+id);
            if(texture==null)return null;
            var sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),
                new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,
                new Vector4(border,border,border,border));
            sprites[key]=sprite;return sprite;
        }
        // The donor wallet is a deliberately quiet bevel, unlike the large
        // gem-centred action and panel art. Preserve its actual corner pixels
        // on dense Main cards without importing the donor's larger grid.
        public static Sprite CoronaPocket()
        {
            const string key="corona-pocket-thin-slice-v1";
            if(sprites.TryGetValue(key,out var cached)&&cached)return cached;
            var donor=Get("ValoriaModular25D/UI/CoronaBrecha/wallet_inset");
            if(!donor||!donor.texture)return null;
            var rect=donor.rect;
            float x=Mathf.Min(28f,rect.width*.2f);
            float y=Mathf.Min(12f,rect.height*.2f);
            var result=Sprite.Create(donor.texture,rect,new Vector2(.5f,.5f),
                donor.pixelsPerUnit,0,SpriteMeshType.FullRect,new Vector4(x,y,x,y));
            result.name="Corona / compact pocket bevel";
            sprites[key]=result;
            return result;
        }
        public static Image Surface(RectTransform parent,string id,int border=0,string replacement=null)
        {
            var node=new GameObject("Approved source / "+id,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            var rect=(RectTransform)node.transform;rect.SetParent(parent,false);
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;rect.SetAsFirstSibling();
            var image=node.GetComponent<Image>();image.sprite=Get(replacement??id,border);
            image.type=image.sprite && image.sprite.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;
            image.raycastTarget=false;return image;
        }
        public static Font Serif=>Resources.Load<Font>("EldoriaRetention/reference-serif")??
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}

