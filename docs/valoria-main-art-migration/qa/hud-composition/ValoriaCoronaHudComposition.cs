// PROPOSAL ONLY: donor PlayerRibbon (Modular25DInterface.cs, 949–1151) and
// DockButton (1185–1215), source pin 6057c260. Do not copy into Assets or
// invoke until the complete HUD handoff, import audit and native checks pass.
// No Canvas, EventSystem, command, gateway, save, camera or extra input route.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    internal sealed class ValoriaCoronaHudComposition
    {
        const string Prefix = "ValoriaModular25D/UI/";
        static readonly Color32 WarmWhite = new Color32(248,238,220,255);
        static readonly Color32 PaleGold = new Color32(245,213,156,255);
        readonly RectTransform ribbon, identity, ring, face, resourceRow;
        readonly RectTransform[] chips = new RectTransform[3];
        readonly Image[] resourceIcons = new Image[3];
        readonly Text[] values = new Text[3];
        readonly Text title, power;
        readonly Sprite wallet;
        public RectTransform Identity => identity;
        public RectTransform ResourceRow => resourceRow;
        public RectTransform[] ResourceChips => chips;
        public Image[] ResourceIllustrations => resourceIcons;
        public Text IdentityName => title;
        public Text IdentityPower => power;
        public Text[] ResourceAmounts => values;

        // Create INSTEAD OF the old profile, crest material and resource stones.
        // Existing HUD controls continue to own their original positions.
        // Inputs are checked before any scene object is created.
        public ValoriaCoronaHudComposition(RectTransform parent, Font font,
            Sprite wood, Sprite stone, Sprite food)
        {
            if (!parent || !font || !wood || !stone || !food)
                throw new ArgumentException("Missing pinned HUD dependency");
            // Unity Transform.Find interprets '/' as a path separator, not
            // as part of a literal Main GameObject name. Compare children.
            foreach (Transform child in parent)
                if (child.name=="Shared player and resource ribbon" ||
                    child.name=="Identity / basalt crest" ||
                    child.name=="Separate resource stones" ||
                    child.name=="Valoria identity" || child.name=="Independent resources")
                    throw new InvalidOperationException("HUD already built; replace at origin");
            var velvet = Need(Prefix+"CoronaBrecha/top_velvet_ribbon");
            wallet = Need(Prefix+"CoronaBrecha/wallet_inset");
            var bezel = Need(Prefix+"CoronaBrecha/portrait_ring");
            var avatar = Need(Prefix+"UmbralII/aldric_avatar");
            ribbon = Art("Shared player and resource ribbon",parent,velvet,false);
            identity = Art("Valoria identity",parent,null,true);
            ring = Art("Sir Aldric portrait bezel",identity,bezel,true);
            face = Art("Authentic Sir Aldric character portrait",ring,avatar,true);
            title = Ink("Player name",identity,font,WarmWhite,TextAnchor.MiddleLeft);
            power = Ink("Realm power",identity,font,PaleGold,TextAnchor.MiddleLeft);
            resourceRow = RectNode("Independent resources",parent);
            Sprite[] symbols={wood,stone,food};
            string[] names={"MADERA","PIEDRA","COMIDA"};
            for (int i=0;i<3;i++)
            {
                chips[i]=Art("Resource "+names[i],resourceRow,wallet,true);
                var plate=chips[i].GetComponent<Image>();
                plate.color=new Color(.83f,.83f,.87f,.52f);
                plate.raycastTarget=true; // same shield extent as the old Main chip
                var symbol=Art(names[i]+" original resource art",chips[i],symbols[i],true);
                resourceIcons[i]=symbol.GetComponent<Image>();
                values[i]=Ink("Actual quantity",chips[i],font,WarmWhite,TextAnchor.MiddleRight);
                var shadow=values[i].gameObject.AddComponent<Shadow>();
                shadow.effectColor=new Color(.07f,.03f,.13f,.9f);
                shadow.effectDistance=new Vector2(1f,-1f);
            }
            identity.GetComponent<Image>().raycastTarget=true; // Main shield, not an action
        }

        // All rectangles use Main's existing top-left local coordinates.
        // Layout is presentation-only; the existing Reflow still determines
        // the identity and chip hit bounds and the visible-resource count.
        public void Layout(Rect identityBounds, Rect rowBounds, Rect[] chipBounds, int count,
            int nameSize, int powerSize, int amountSize, float symbolSize)
        {
            if (chipBounds==null || chipBounds.Length!=3 || (count!=2 && count!=3))
                throw new ArgumentException("Exact Main wallet contract required");
            if(identityBounds.width<=0 || identityBounds.height<=0 ||
                rowBounds.width<=0 || rowBounds.height<=0)
                throw new ArgumentException("Invalid Main bounds");
            for(int i=0;i<count;i++)
                if(chipBounds[i].width<=0 || chipBounds[i].height<=0)
                    throw new ArgumentException("Invalid visible Main chip");
            float left=Mathf.Min(identityBounds.xMin,rowBounds.xMin);
            float top=Mathf.Min(identityBounds.yMin,rowBounds.yMin);
            float right=Mathf.Max(identityBounds.xMax,rowBounds.xMax);
            float bottom=Mathf.Max(identityBounds.yMax,rowBounds.yMax);
            Put(ribbon,new Rect(left,top,right-left,bottom-top));
            Put(identity,identityBounds);
            Put(resourceRow,rowBounds);
            float diameter=Mathf.Min(35f,identityBounds.height-4f);
            float cy=(identityBounds.height-diameter)*.5f;
            Put(ring,new Rect(2f,cy,diameter,diameter));
            float avatarSize=diameter*.8f;
            float offset=(diameter-avatarSize)*.5f;
            Put(face,new Rect(offset,offset,avatarSize,avatarSize));
            float textX=diameter+6f;
            float textWidth=Mathf.Max(1f,identityBounds.width-textX-4f);
            float line=identityBounds.height*.5f;
            Put(title.rectTransform,new Rect(textX,0f,textWidth,line));
            Put(power.rectTransform,new Rect(textX,line,textWidth,line));
            Fit(title,nameSize,10); Fit(power,powerSize,10);
            for(int i=0;i<3;i++)
            {
                chips[i].gameObject.SetActive(i<count);
                if(i>=count)continue;
                Put(chips[i],chipBounds[i]);
                float w=chipBounds[i].width,h=chipBounds[i].height;
                float d=Mathf.Min(symbolSize,Mathf.Min(w*.30f,h-4f));
                Put(resourceIcons[i].rectTransform,new Rect(5f,(h-d)*.5f,d,d));
                float amountX=5f+d+4f;
                Put(values[i].rectTransform,new Rect(amountX,0f,
                    Mathf.Max(1f,w-amountX-5f),h));
                Fit(values[i],amountSize,10);
            }
        }

        // Main supplies exactly the current strings, including its true
        // power and formatting; no donor fallback state or resource mutation.
        public void Refresh(string realName,string realPower,string wood,string stone,string food)
        {
            title.text=realName; power.text=realPower;
            values[0].text=wood; values[1].text=stone; values[2].text=food;
        }

        internal sealed class DockEntry
        {
            public string Action;  // exact Main action key; not inferred from art filename
            public Button Button;  // pre-existing canonical control, listeners untouched
            public Sprite ApprovedWholeFace;
            public string ApprovedEvidence; // exact reviewed donor-to-action mapping
            public string Caption;
        }
        // Main owns all five canonical buttons, masks and hit areas. The
        // complete set must be resolved first; no partial dock or legacy fallback.
        public static Image[] CreateDockFaces(DockEntry[] entries,Font font)
        {
            string[] keys={"REINO","RECURSOS","EJÉRCITO","EXPLORAR","HÉROES"};
            if(entries==null || entries.Length!=keys.Length || !font)
                throw new ArgumentException("Complete canonical dock required");
            for(int i=0;i<keys.Length;i++)
            {
                var e=entries[i];
                if(e==null || e.Action!=keys[i] || !e.Button ||
                    !e.ApprovedWholeFace || string.IsNullOrWhiteSpace(e.ApprovedEvidence) ||
                    !(e.Button.targetGraphic is Image touch) ||
                    touch.transform!=e.Button.transform || touch.sprite || touch.overrideSprite ||
                    touch.color.a!=0f || !touch.raycastTarget ||
                    e.Button.transform.childCount!=0 ||
                    e.Button.GetComponents<Graphic>().Length!=1)
                    throw new InvalidOperationException("Unresolved or already drawn dock: "+keys[i]);
                if(e.ApprovedWholeFace.name=="icon_supplies" ||
                    (e.ApprovedWholeFace.name=="icon_world" && e.Action!="EXPLORAR"))
                    throw new InvalidOperationException("Donor icon action mismatch: "+keys[i]);
                for(int j=0;j<i;j++)
                    if(entries[j].Button==e.Button || entries[j].ApprovedWholeFace==e.ApprovedWholeFace)
                        throw new InvalidOperationException("Duplicate control or donor face");
            }
            var result=new Image[keys.Length];
            for(int i=0;i<keys.Length;i++)
            {
                var e=entries[i];
                var parent=(RectTransform)e.Button.transform;
                var art=Art("One original sculpted medallion",parent,e.ApprovedWholeFace,true);
                art.anchorMin=Vector2.zero; art.anchorMax=Vector2.one;
                art.offsetMin=Vector2.zero; art.offsetMax=Vector2.zero;
                result[i]=art.GetComponent<Image>();
                var word=Ink("Caption",parent,font,WarmWhite,TextAnchor.MiddleCenter);
                word.text=e.Caption;
                word.rectTransform.anchorMin=word.rectTransform.anchorMax=new Vector2(.5f,0f);
                word.rectTransform.pivot=new Vector2(.5f,0f);
                word.rectTransform.sizeDelta=new Vector2(74f,21f);
                word.rectTransform.anchoredPosition=Vector2.zero;
                Fit(word,14,11);
                var outline=word.gameObject.AddComponent<Outline>();
                outline.effectColor=new Color(.075f,.045f,.12f,.92f);
                outline.effectDistance=new Vector2(.65f,-.65f);
            }
            return result;
        }

        static Sprite Need(string key)
        {
            var s=Resources.Load<Sprite>(key);
            if(!s)throw new InvalidOperationException("Missing original donor: "+key);
            return s;
        }
        static RectTransform RectNode(string name,Transform parent)
        {
            var g=new GameObject(name,typeof(RectTransform));
            g.transform.SetParent(parent,false);
            return (RectTransform)g.transform;
        }
        static RectTransform Art(string name,Transform parent,Sprite skin,bool aspect)
        {
            var r=RectNode(name,parent);
            var image=r.gameObject.AddComponent<Image>();
            image.sprite=skin; image.type=Image.Type.Simple;
            image.color=skin?Color.white:Color.clear;
            image.preserveAspect=aspect; image.raycastTarget=false;
            return r;
        }
        static Text Ink(string name,Transform parent,Font font,Color color,TextAnchor align)
        {
            var r=RectNode(name,parent);
            var label=r.gameObject.AddComponent<Text>();
            label.font=font; label.color=color; label.alignment=align;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
            label.verticalOverflow=VerticalWrapMode.Overflow;
            label.raycastTarget=false;
            return label;
        }
        static void Fit(Text t,int max,int min)
        {
            t.fontSize=max; t.resizeTextForBestFit=true;
            t.resizeTextMinSize=Mathf.Min(min,max); t.resizeTextMaxSize=max;
        }
        static void Put(RectTransform r,Rect bounds)
        {
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0f,1f);
            r.anchoredPosition=new Vector2(bounds.x,-bounds.y);
            r.sizeDelta=new Vector2(bounds.width,bounds.height);
        }
    }
}
