using System;
using Eldoria.Application;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.LegacyProgression.UI
{
    // Native uGUI candidate, explicitly mounted by the production HUD owner
    // after PR201/190. Uses the existing Canvas, gateway and EventSystem.
    // Nothing auto-registers, opens, publishes or edits a scene.
    public static class LegacyProfileViewFactory
    {
        static Color Ink=>LegacyProfileArt.ColorOf("#171923");
        static Color Gold=>LegacyProfileArt.ColorOf("#D8B77B");
        static Color Paper=>LegacyProfileArt.ColorOf("#F3E7D1");
        static Color Muted=>LegacyProfileArt.ColorOf("#D3C6B5");
        static Color Panel=>LegacyProfileArt.ColorOf("#252E39");
        const string Name="Valoria Legacy Profile";
        static RectTransform Rect(Transform parent,string name)
        {
            var obj=new GameObject(name,typeof(RectTransform));obj.layer=parent.gameObject.layer;
            var r=(RectTransform)obj.transform;r.SetParent(parent,false);return r;
        }
        static void Stretch(RectTransform r,float l=0,float b=0,float right=0,float top=0)
        {r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(l,b);r.offsetMax=new Vector2(-right,-top);}
        static LayoutElement Element(RectTransform r,float height=-1,float width=-1,float flexWidth=-1,float flexHeight=-1)
        {
            var le=r.gameObject.AddComponent<LayoutElement>();
            if(height>=0)le.minHeight=le.preferredHeight=height;
            if(width>=0)le.minWidth=le.preferredWidth=width;
            le.flexibleWidth=flexWidth;le.flexibleHeight=flexHeight;return le;
        }
        static Image Paint(RectTransform r,Color c,Sprite art=null,bool hit=false)
        {var i=r.gameObject.AddComponent<Image>();i.color=c;i.sprite=art;i.raycastTarget=hit;return i;}
        static Text Label(RectTransform r,Font font,int size,Color color,TextAnchor alignment=TextAnchor.MiddleLeft)
        {
            var t=r.gameObject.AddComponent<Text>();t.font=font;t.fontSize=size;t.color=color;t.alignment=alignment;
            t.supportRichText=false;t.raycastTarget=false;t.resizeTextForBestFit=true;
            t.resizeTextMinSize=Mathf.Min(12,size);t.resizeTextMaxSize=size;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
        }
        static Button Click(RectTransform r,Image frame)
        {
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=frame;
            var c=b.colors;c.normalColor=Color.white;c.disabledColor=Color.white;c.highlightedColor=new Color(1,.95f,.85f,1);c.pressedColor=new Color(.85f,.8f,.7f,1);b.colors=c;return b;
        }
        static void Outline(Graphic g,Color color)
        {var o=g.gameObject.AddComponent<Outline>();o.effectColor=color;o.effectDistance=new Vector2(1,-1);o.useGraphicAlpha=true;}
        static VerticalLayoutGroup Vertical(RectTransform r,int pad=0,float spacing=0)
        {
            var g=r.gameObject.AddComponent<VerticalLayoutGroup>();g.padding=new RectOffset(pad,pad,pad,pad);g.spacing=spacing;
            g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=true;g.childForceExpandHeight=false;return g;
        }
        static HorizontalLayoutGroup Horizontal(RectTransform r,int pad=0,float spacing=0)
        {
            var g=r.gameObject.AddComponent<HorizontalLayoutGroup>();g.padding=new RectOffset(pad,pad,pad,pad);g.spacing=spacing;
            g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=false;g.childForceExpandHeight=true;g.childAlignment=TextAnchor.MiddleCenter;return g;
        }
        static LegacyProfileRow Row(Transform parent,string name,Font serif,Font body,float height,bool gallery=false,bool podium=false,bool plain=false)
        {
            var r=Rect(parent,name);Element(r,height,flexWidth:1);var bg=Paint(r,Panel,null,true);Outline(bg,LegacyProfileArt.ColorOf("#8C7556"));
            var button=Click(r,bg);Image icon=null;Text rank=null;
            Text title,detail,state=null;
            if(gallery||podium)
            {
                var v=Vertical(r,7,3);v.childAlignment=TextAnchor.MiddleCenter;
                if(podium)
                {
                    var badge=Rect(r,"Position");Element(badge,32);rank=Label(badge,serif,24,Gold,TextAnchor.MiddleCenter);
                }
                else
                {
                    var art=Rect(r,"Illustration");Element(art,79);icon=Paint(art,Color.white);icon.preserveAspect=true;
                }
                var tr=Rect(r,"Title");Element(tr,30);title=Label(tr,serif,16,Paper,TextAnchor.MiddleCenter);
                var dr=Rect(r,"Value");Element(dr,23);detail=Label(dr,body,15,Gold,TextAnchor.MiddleCenter);
                if(!podium){var sr=Rect(r,"State");Element(sr,17);state=Label(sr,body,12,Muted,TextAnchor.MiddleCenter);}
            }
            else
            {
                Horizontal(r,8,9);
                if(!plain){var ar=Rect(r,"Illustration");Element(ar,44,46);icon=Paint(ar,Color.white);icon.preserveAspect=true;}
                var labels=Rect(r,"Labels");Element(labels,flexWidth:1);Vertical(labels,0,2);
                var tr=Rect(labels,"Title");Element(tr,25);title=Label(tr,serif,17,Paper);
                var dr=Rect(labels,"Value");Element(dr,24);detail=Label(dr,body,15,Gold);
                if(!plain){var sr=Rect(labels,"State");Element(sr,14);state=Label(sr,body,12,Muted);}
            }
            var row=r.gameObject.AddComponent<LegacyProfileRow>();row.ConfigureNative(title,detail,button,icon,bg,state,rank,podium);
            r.gameObject.SetActive(false);return row;
        }
        public static LegacyProfilePanel Create(RectTransform host,ICommandGateway authority,Font titleFont,Font bodyFont)
        {
            if(!host||!host.GetComponentInParent<Canvas>())throw new InvalidOperationException("Existing HUD Canvas required");
            if(authority==null||!titleFont||!bodyFont)throw new ArgumentException("Canonical gateway and existing licensed fonts required");
            if(host.Find(Name))throw new InvalidOperationException("Profile kit is already mounted");
            // Preload the required immutable donor images before creating a visible surface.
            foreach(var id in new[]{"hall","relic","profile","power","kingdom","army","vigilants","hunters","explorers","trophy","chronicle","banner","founder","identity_crest"})
                LegacyProfileArt.Get(id);
            var root=Rect(host,Name);Stretch(root);root.gameObject.SetActive(false);
            try
            {
                Paint(root,Ink,null,true);var layout=Vertical(root,12,8);layout.childForceExpandHeight=false;
                var header=Rect(root,"Header");Element(header,46);Horizontal(header,2,8);
                var logo=Rect(header,"Identity");Element(logo,40,80);Paint(logo,Color.white,LegacyProfileArt.Get("identity_crest")).preserveAspect=true;
                var brand=Rect(header,"Brand");Element(brand,flexWidth:1);Label(brand,titleFont,22,Gold).text="VALORIA";
                var close=Rect(header,"Close");Element(close,42,78);var cbg=Paint(close,Panel,null,true);Outline(cbg,Gold);var closeButton=Click(close,cbg);
                var ct=Rect(close,"Label");Stretch(ct,4,2,4,2);Label(ct,bodyFont,15,Paper,TextAnchor.MiddleCenter).text="Cerrar";
                var tabs=Rect(root,"Sections");var tabHeight=Element(tabs,89);var grid=tabs.gameObject.AddComponent<GridLayoutGroup>();
                grid.spacing=new Vector2(5,5);grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=3;grid.cellSize=new Vector2(110,42);
                var hero=Rect(root,"Category");var heroHeight=Element(hero,114);Paint(hero,Ink);hero.gameObject.AddComponent<RectMask2D>();
                var art=Rect(hero,"Original illustration");Stretch(art);var backdrop=Paint(art,new Color(.66f,.62f,.72f,1));backdrop.preserveAspect=true;
                var fitter=art.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fitter.aspectRatio=1;
                var shade=Rect(hero,"Contrast");Stretch(shade);Paint(shade,new Color(.045f,.05f,.08f,.66f));
                var content=Rect(hero,"Hero labels");Stretch(content,8,5,10,5);Horizontal(content,3,10);
                var iconBox=Rect(content,"Category emblem");Element(iconBox,width:67);var heroIcon=Paint(iconBox,Color.white);heroIcon.preserveAspect=true;
                var titleBox=Rect(content,"Heading");Element(titleBox,flexWidth:1);var heading=Label(titleBox,titleFont,27,Paper);
                var viewport=Rect(root,"Scroll viewport");var viewportElement=Element(viewport,flexHeight:1);viewportElement.minHeight=60;Paint(viewport,new Color(0,0,0,.01f),null,true);
                viewport.gameObject.AddComponent<RectMask2D>();var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;
                scroll.movementType=ScrollRect.MovementType.Clamped;scroll.viewport=viewport;
                var rows=Rect(viewport,"Rows");rows.anchorMin=new Vector2(0,1);rows.anchorMax=Vector2.one;rows.pivot=new Vector2(.5f,1);rows.anchoredPosition=Vector2.zero;rows.sizeDelta=Vector2.zero;
                Vertical(rows,0,7);var fit=rows.gameObject.AddComponent<ContentSizeFitter>();fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=rows;
                var feedbackRect=Rect(root,"Feedback");Element(feedbackRect,20);var feedback=Label(feedbackRect,bodyFont,13,Gold,TextAnchor.MiddleCenter);
                var templates=Rect(root,"Inactive templates");templates.gameObject.SetActive(false);
                var tab=Rect(templates,"Tab");var tabBg=Paint(tab,Panel,null,true);Outline(tabBg,LegacyProfileArt.ColorOf("#826944"));var tabButton=Click(tab,tabBg);
                var tl=Rect(tab,"Label");Stretch(tl,3,2,3,2);Label(tl,bodyFont,14,Paper,TextAnchor.MiddleCenter);
                tab.gameObject.SetActive(false);
                var normal=Row(templates,"Normal",titleFont,bodyFont,88);
                var back=Row(templates,"Back",titleFont,bodyFont,70,plain:true);
                var own=Row(templates,"Own rank",titleFont,bodyFont,78,plain:true);
                own.GetComponent<Image>().color=LegacyProfileArt.ColorOf("#384038");
                var podium=Row(templates,"Podium",titleFont,bodyFont,128,podium:true);
                var player=Row(templates,"Player",titleFont,bodyFont,70,plain:true);
                var gallery=Row(templates,"Gallery",titleFont,bodyFont,176,gallery:true);
                var panel=root.gameObject.AddComponent<LegacyProfilePanel>();
                panel.ConfigureNative(tabs,rows,tabButton,closeButton,normal,back,own,podium,player,gallery,heading,feedback,backdrop,heroIcon,grid,tabHeight,heroHeight);
                panel.Bind(authority);return panel;
            }
            catch {root.gameObject.SetActive(false);LegacyProfilePanel.DisposeCandidateObject(root.gameObject);throw;}
        }
    }
}
