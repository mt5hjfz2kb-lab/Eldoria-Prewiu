using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    /// <summary>
    /// Production-only visual boundary. Gameplay controllers survive; their
    /// retired frame/backdrop painters never render on the new Canvas.
    /// Character/creature portraits and earned-item illustrations are game
    /// content, not a second interface skin. No gateway or save writes here.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(32000)]
    public sealed class BreachWatchProductionPresentation : MonoBehaviour
    {
        public static bool Required => !UnityEngine.Application.isEditor ||
            Environment.GetEnvironmentVariable("ELDORIA_NEW_UI_ONLY")=="1";
        readonly List<Graphic> graphics=new List<Graphic>(512);
        readonly Dictionary<Graphic,Image> replacements=new Dictionary<Graphic,Image>();
        readonly List<Canvas> oldCanvases=new List<Canvas>();
        readonly Dictionary<Graphic,Graphic> iconReplacements=new Dictionary<Graphic,Graphic>();
        readonly Dictionary<Graphic,int> iconKinds=new Dictionary<Graphic,int>();
        readonly Dictionary<Graphic,BreachWatchRetentionRoute> retentionRoutes=
            new Dictionary<Graphic,BreachWatchRetentionRoute>();
        Canvas retired;
        Sprite stone,action,emptyHero;
        readonly Sprite[] resources=new Sprite[3];
        bool applying;
        public int ReplacedDecorations { get; private set; }
        public bool RetiredCanvasDisabled => retired && !retired.enabled;

        public void Initialize(Canvas oldCanvas)
        {
            retired=oldCanvas;
            stone=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/activity_panel_wide");
            action=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/action_arcane");
            emptyHero=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/icon_heroes");
            for(int i=0;i<3;i++)resources[i]=Resources.Load<Sprite>("VigiliaArt/FreshArt/"+(i==0?"wood":i==1?"stone":"food"));
            if(!retired || !stone || !action || !emptyHero || !resources[0] || !resources[1] || !resources[2])
                throw new InvalidOperationException("Production Vigilia source artwork missing");
            // Keep the authoritative world-position projection and existing
            // construction clocks on the new Canvas. This transparent layer
            // owns no artwork; its retired controls are replaced by Enforce.
            var labels=retired.transform.Find("World and construction labels") as RectTransform;
            if(labels)
            {
                labels.SetParent(transform,false);labels.SetAsFirstSibling();
                labels.anchorMin=Vector2.zero;labels.anchorMax=Vector2.one;
                labels.offsetMin=labels.offsetMax=Vector2.zero;
                InstallJourneyNameplates(labels);
            }
            var identity=retired.GetComponentInChildren<Eldoria.PlayerClarity.RoyalPlayerNamePrompt>(true);
            if(identity)
            {
                var root=(RectTransform)identity.transform;
                root.SetParent(transform,false);root.SetAsLastSibling();
                ValoriaControllerArtwork.Mark(root);
                root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;
                root.offsetMin=root.offsetMax=Vector2.zero;
            }
            Canvas.preWillRenderCanvases+=FitRegionalInk;
            Canvas.willRenderCanvases+=Enforce;
            Enforce();
        }
        // Experimental's projected city and world controls share one rune face.
        // Leave Main's projection, collider, Button and event handlers in place.
        readonly List<ValoriaNameplateInk> regionalInk=new List<ValoriaNameplateInk>();
        RectTransform cartouche;
        void InstallJourneyNameplates(RectTransform layer)
        {
            var rune=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/world_rune");
            var font=Resources.Load<Font>("VigiliaArt/Fonts/SourceSans3-Semibold");
            if(!rune || !font)throw new InvalidOperationException("Experimental journey nameplate assets missing");
            foreach(var label in layer.GetComponentsInChildren<Eldoria.UI.RoyalGold.BuildingLabel>(true))
            {
                if(!label.Select || !label.Label || !label.Select.targetGraphic)continue;
                var old=label.Select.targetGraphic;
                if(old is Image installed && installed.sprite==rune)continue;
                var plate=new GameObject("Valoria nameplate",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
                plate.layer=old.gameObject.layer;
                var image=plate.GetComponent<Image>();
                var rect=image.rectTransform;
                rect.SetParent(old.transform,false);
                rect.SetAsFirstSibling();
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                rect.offsetMin=rect.offsetMax=Vector2.zero;
                image.sprite=rune;
                image.raycastTarget=old.raycastTarget;
                old.enabled=false;
                label.Select.targetGraphic=image;
                if(label.name!="Guidance sawmill" && label.name!="Guidance barracks" && label.name!="Guidance granary")
                {
                    var ink=plate.AddComponent<ValoriaNameplateInk>();
                    ink.Bind(label);
                    regionalInk.Add(ink);
                }
                label.Label.font=font;
                label.Label.color=new Color32(248,238,220,255);
            }
            // Clamped projections can stack in portrait. Keep the return label
            // above sibling world labels only, below the HUD and modal stack.
            // Retain every original button, projected rect and event handler.
            cartouche=GetComponent<BreachWatchHud>().BuildingPanel;
            var city=layer.Find("Guidance valoria-map-city");
            if(city)city.SetAsLastSibling();
        }
        // Enumerate decorative donors only. Real heroes, troops, nodes and
        // mission illustrations remain the same authoritative game content.
        public static bool IsRetiredTexture(Texture texture)
        {
            if(!texture)return false;
            string n=texture.name.ToLowerInvariant();
            return n=="blue-panel" || n=="gold-button" || n=="tab-idle" ||
                n=="mail-card" || n=="herocardnineslicegold" ||
                n.StartsWith("heroes-hall-") || n=="scout-parchment-v3" ||
                n=="battle-action-skin-v4" || n=="scout-action-skin-v4" ||
                n=="guardian-banner-v4" || n=="encounter-panel-v3" ||
                n=="scouts-painterly" || n=="scouts-painterly-v2" ||
                n=="clean_backdrop" || n=="vigilants-illustration" || n=="scouts-illustration" ||
                n=="vigilants-painterly" || n=="vigilants-painterly-v2" ||
                n.StartsWith("training-courtyard") || n=="hero-locked" || n=="hero-support";
        }
        public static bool IsRetiredPainter(Graphic graphic)
        {
            if(!graphic || graphic is Text)return false;
            // Explicit owner-authorized recovery: only new Vigilia-owned
            // illustration/material nodes qualify. Old painters stay retired.
            var recovered=graphic.GetComponentInParent<BreachWatchRecoveredRetentionArt>();
            if(recovered && recovered.Owns(graphic))return false;
            // Only exact, non-interactive controller-owned paintings qualify.
            // A second copy of the texture or a namesake remains retired.
            if(ValoriaControllerArtwork.OwnsRetentionPainting(graphic))return false;
            if(graphic.name.StartsWith("Vigilants / original paint plane / "))return true;
            if(graphic.name.StartsWith("March art / "))return true;
            string type=graphic.GetType().Name;
            if(graphic is RawImage content)
                return IsRetiredTexture(content.texture) &&
                    !ValoriaControllerArtwork.OwnsCanonicalHeroPaint(content);
            // Old procedural UI paint is not a valid fallback in production.
            if(type=="RoyalResourcePictogram" || type=="RoyalIconGraphic")return true;
            if(graphic is Image marker && graphic.name.StartsWith("Clarity / ") && !marker.sprite)return true;
            if(type.StartsWith("RoyalGold") || type=="RoyalPanel" ||
               type=="RoyalFrame" || type=="RoyalFrameGraphic" || type=="RoyalButtonGraphic")return true;
            if(graphic is Image image)return IsRetiredTexture(image.sprite?image.sprite.texture:null);
            if(graphic is RawImage raw)return IsRetiredTexture(raw.texture);
            return false;
        }
        RectTransform tierLayer;
        readonly List<Rect> reserved=new List<Rect>(24);
        readonly Vector3[] tierCorners=new Vector3[4];

        Rect TierBounds(RectTransform item)
        {
            item.GetWorldCorners(tierCorners);
            Vector2 lo=tierLayer.InverseTransformPoint(tierCorners[0]);
            Vector2 hi=tierLayer.InverseTransformPoint(tierCorners[2]);
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }

        bool Available(Rect box)
        {
            var bounds=tierLayer.rect;
            if(box.xMin<bounds.xMin || box.yMin<bounds.yMin ||
               box.xMax>bounds.xMax || box.yMax>bounds.yMax)return false;
            box.xMin-=2f;box.yMin-=2f;box.xMax+=2f;box.yMax+=2f;
            foreach(var obstacle in reserved)if(box.Overlaps(obstacle))return false;
            return true;
        }

        // PlayerClarityRuntime projects these non-interactive badges afresh
        // on every render. Only move their artwork, never the projected buttons.
        void SeparateTiers()
        {
            if(!tierLayer || !tierLayer.gameObject.activeInHierarchy)return;
            reserved.Clear();
            foreach(var ink in regionalInk)
                if(ink && ink.isActiveAndEnabled)reserved.Add(TierBounds((RectTransform)ink.transform));
            if(reserved.Count==0)return;
            if(cartouche && cartouche.gameObject.activeInHierarchy)reserved.Add(TierBounds(cartouche));
            for(int i=0;i<tierLayer.childCount;i++)
            {
                var badge=tierLayer.GetChild(i) as RectTransform;
                if(!badge || !badge.gameObject.activeInHierarchy ||
                   !badge.TryGetComponent<Image>(out var face) || face.raycastTarget)continue;
                var box=TierBounds(badge);
                if(!Available(box))
                {
                    var best=box;
                    float distance=float.PositiveInfinity;
                    foreach(var obstacle in reserved)
                    {
                        for(int side=0;side<4;side++)
                        {
                            var candidate=box;
                            if(side==0)candidate.y=obstacle.yMax+4f;
                            if(side==1)candidate.y=obstacle.yMin-box.height-4f;
                            if(side==2)candidate.x=obstacle.xMax+4f;
                            if(side==3)candidate.x=obstacle.xMin-box.width-4f;
                            float delta=(candidate.center-box.center).sqrMagnitude;
                            if(delta>=distance || !Available(candidate))continue;
                            distance=delta;best=candidate;
                        }
                    }
                    badge.anchoredPosition+=best.center-box.center;
                    box=best;
                }
                reserved.Add(box);
            }
        }

        void FitRegionalInk()
        {
            // BuildingLabel projects in LateUpdate. Fit before Unity rebuilds meshes,
            // including synchronous Canvas.ForceUpdateCanvases on rotation.
            foreach(var ink in regionalInk)if(ink)ink.Fit(cartouche);
        }
        public void Enforce()
        {
            if(applying || !retired || !stone)return;
            applying=true;
            try
            {
                // The clarity adapter can bind after the HUD on a later frame.
                // Reparent its one live projection layer, preserving its own
                // camera/collision placement, tier values and visibility rules.
                for(int i=retired.transform.childCount-1;i>=0;i--)
                {
                    var clarity=retired.transform.GetChild(i) as RectTransform;
                    if(!clarity || clarity.name!="Player clarity / non-interactive projected labels")continue;
                    tierLayer=clarity;
                    Canvas.willRenderCanvases-=SeparateTiers;
                    Canvas.willRenderCanvases+=SeparateTiers;
                    clarity.SetParent(transform,false);clarity.SetAsFirstSibling();
                    clarity.anchorMin=Vector2.zero;clarity.anchorMax=Vector2.one;
                    clarity.offsetMin=clarity.offsetMax=Vector2.zero;
                }
                retired.GetComponentsInChildren<Canvas>(true,oldCanvases);
                foreach(var canvas in oldCanvases)
                    if(canvas && !canvas.transform.IsChildOf(transform))canvas.enabled=false;
                retired.enabled=false;
                // Canonical session rebinding calls RoyalHUD.SetBound(true).
                // Keep its data/presenter alive, but never restore retired
                // presentation/input after a load or playtest reset.
                var oldGroup=retired.GetComponent<CanvasGroup>();
                if(oldGroup){oldGroup.alpha=0f;oldGroup.blocksRaycasts=false;oldGroup.interactable=false;}
                var oldInput=retired.GetComponent<GraphicRaycaster>();
                if(oldInput)oldInput.enabled=false;
                GetComponentsInChildren<Graphic>(false,graphics);
                foreach(var graphic in graphics)
                {
                    // The old parchment used dark ink. Its replacement is
                    // stone, so retain live text but restore readable contrast.
                    if(!graphic || !graphic.gameObject.activeInHierarchy)continue;
                    if(ValoriaControllerArtwork.Owns(graphic))continue;
                    if(graphic is Text contract)
                    {
                        var recovered=contract.GetComponentInParent<BreachWatchRecoveredRetentionArt>();
                        if(recovered && recovered.TryStyleText(contract))continue;
                        if(contract.name=="Readable contract heading")
                            contract.color=new Color(.95f,.78f,.47f,1f);
                        else if(contract.name=="Real scout order reward and status")
                            contract.color=new Color(.96f,.91f,.80f,1f);
                    }
                    if(!IsRetiredPainter(graphic))continue;
                    // Parallax children contain independent original PNGs;
                    // disabling their parent Graphic does not hide them.
                    // Never replace clipped cut-outs with clipped stone tiles.
                    if(graphic.name.StartsWith("Vigilants / original paint plane / "))
                    {graphic.enabled=false;continue;}
                    if(graphic is Eldoria.UI.RoyalGold.V2.RoyalGoldV3StageTrailGraphic trail)
                    {
                        if(!retentionRoutes.TryGetValue(trail,out var route) || !route)
                        {
                            var go=new GameObject("Vigilia / live chapter route",
                                typeof(RectTransform),typeof(CanvasRenderer),typeof(BreachWatchRetentionRoute));
                            go.layer=trail.gameObject.layer;
                            var rect=go.GetComponent<RectTransform>();
                            rect.SetParent(trail.transform,false);rect.SetAsFirstSibling();
                            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                            rect.offsetMin=rect.offsetMax=Vector2.zero;
                            route=go.GetComponent<BreachWatchRetentionRoute>();
                            route.Source=trail;route.raycastTarget=false;
                            retentionRoutes[trail]=route;
                        }
                        route.Synchronize();trail.enabled=false;continue;
                    }
                    // Existing Vigilia bridges already replace disabled old
                    // frame painters. Do not add a second surface underneath
                    // their authored replacement. Only our own retained
                    // replacements need synchronization after disabling.
                    if(!graphic.enabled && !replacements.ContainsKey(graphic) && !iconReplacements.ContainsKey(graphic))continue;
                    if(graphic is Eldoria.UI.RoyalGold.RoyalIconGraphic icon)
                    {
                        if(!iconReplacements.TryGetValue(icon,out var replacement) || !replacement || iconKinds[icon]!=icon.Icon)
                        {
                            if(replacement){replacement.gameObject.SetActive(false);Destroy(replacement.gameObject);}
                            iconReplacements[icon]=ReplaceIcon(icon);iconKinds[icon]=icon.Icon;
                        }
                        icon.enabled=false;continue;
                    }
                    // Canonical rim-only overlays sit AFTER portraits and labels.
                    // Replacing their atlas with an opaque panel hides live content.
                    // The new shared theme already owns the card background.
                    if(graphic.name.StartsWith("March art / ") ||
                       (graphic is Image rim && !rim.fillCenter && IsRetiredTexture(rim.sprite?rim.sprite.texture:null)))
                    {graphic.enabled=false;continue;}
                    var button=graphic.GetComponent<Button>();
                    if(graphic is RawImage raw)
                    {
                        raw.texture=stone.texture;
                        raw.uvRect=new Rect(0,0,1,1);
                        raw.color=Color.white;
                    }
                    else if(graphic is Image image)
                    {
                        // Empty hero slots are controls, not hero portraits.
                        // Use the new helm emblem for both slots rather than
                        // retaining the retired blue support silhouette or
                        // replacing the locked slot with a blank stone tile.
                        string donor=image.sprite && image.sprite.texture
                            ?image.sprite.texture.name.ToLowerInvariant():"";
                        bool emptySlot=donor=="hero-locked" || donor=="hero-support";
                        image.sprite=emptySlot?emptyHero:button?action:stone;
                        image.overrideSprite=null;
                        image.type=emptySlot?Image.Type.Simple:Image.Type.Sliced;
                        if(emptySlot)image.preserveAspect=true;
                        image.color=Color.white;
                        if(image.name.StartsWith("Clarity / "))
                            foreach(var outline in image.GetComponents<Outline>())outline.enabled=false;
                    }
                    else
                    {
                        string type=graphic.GetType().Name;
                        var pictogram=graphic as Eldoria.PlayerClarity.RoyalResourcePictogram;
                        bool structural=pictogram || button || type=="RoyalGoldV2FrameGraphic" ||
                            type=="RoyalGoldV41ReportArtwork" ||
                            type.Contains("Parchment") || type.Contains("Contract") ||
                            type=="RoyalPanel" || type=="RoyalFrame" || type=="RoyalFrameGraphic";
                        if(!structural){graphic.enabled=false;continue;}
                        if(!replacements.TryGetValue(graphic,out var surface) || !surface)
                        {
                            var go=new GameObject("Vigilia / exclusive production surface",
                                typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
                            go.layer=graphic.gameObject.layer;
                            var rect=go.GetComponent<RectTransform>();
                            rect.SetParent(graphic.transform,false);rect.SetAsFirstSibling();
                            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                            rect.offsetMin=rect.offsetMax=Vector2.zero;
                            surface=go.GetComponent<Image>();surface.sprite=button?action:stone;
                            surface.type=Image.Type.Sliced;surface.color=Color.white;
                            surface.raycastTarget=graphic.raycastTarget;
                            replacements[graphic]=surface;ReplacedDecorations++;
                            // New mineral paper requires ivory text; do not
                            // leave old dark parchment ink unreadable.
                            foreach(var text in graphic.GetComponentsInChildren<Text>(true))
                                if(text.color.r<.65f && text.color.g<.65f && text.color.b<.65f)
                                    text.color=new Color(.94f,.89f,.77f,text.color.a);
                        }
                        if(pictogram)
                        {
                            surface.sprite=resources[(int)pictogram.Kind];
                            surface.type=Image.Type.Simple;surface.preserveAspect=true;
                            surface.raycastTarget=false;
                        }
                        graphic.enabled=false;
                        if(button){button.targetGraphic=surface;button.transition=Selectable.Transition.None;}
                    }
                }
            }
            finally{applying=false;}
        }
        Graphic ReplaceIcon(Eldoria.UI.RoyalGold.RoyalIconGraphic original)
        {
            var go=new GameObject("Vigilia / exclusive functional icon",typeof(RectTransform),typeof(CanvasRenderer));
            go.layer=original.gameObject.layer;
            var rect=go.GetComponent<RectTransform>();rect.SetParent(original.transform,false);
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            int kind=original.Icon;
            if(kind==11 || kind==13 || kind==14)
            {
                var text=go.AddComponent<Text>();text.text=kind==11?"×":kind==13?"−":"+";
                text.font=Resources.Load<Font>("VigiliaArt/Fonts/SourceSans3-Semibold");
                text.fontSize=24;text.alignment=TextAnchor.MiddleCenter;
                text.resizeTextForBestFit=true;text.resizeTextMinSize=10;text.resizeTextMaxSize=24;
                text.color=new Color(.96f,.91f,.80f);text.raycastTarget=false;return text;
            }
            string asset=kind switch
            {
                0=>"identity_crest", 4=>"icon_heroes", 5=>"icon_army", 6=>"icon_task",
                7=>"icon_supplies", 8=>"icon_world", 9=>"icon_city", 15=>"icon_hammer",
                16=>"icon_world", 17=>"icon_scroll", _=>null
            };
            var sprite=kind>=1 && kind<=3?resources[kind-1]:
                asset!=null?Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/"+asset):null;
            if(sprite)
            {
                var image=go.AddComponent<Image>();image.sprite=sprite;
                image.preserveAspect=true;image.raycastTarget=false;return image;
            }
            var glyph=go.AddComponent<BreachWatchGlyph>();
            glyph.Type=kind==8||kind==16?BreachWatchGlyph.Sigil.World:
                kind==10?BreachWatchGlyph.Sigil.Settings:kind==15?BreachWatchGlyph.Sigil.Hammer:
                BreachWatchGlyph.Sigil.Arrow;
            glyph.raycastTarget=false;return glyph;
        }

        public string FirstVisibleRetiredPainting()
        {
            GetComponentsInChildren<Graphic>(false,graphics);
            foreach(var graphic in graphics)
                if(graphic && graphic.isActiveAndEnabled && IsRetiredPainter(graphic))
                    return graphic.name+" / "+graphic.GetType().Name;
            return "";
        }
        void OnDestroy()
        {
            Canvas.preWillRenderCanvases-=FitRegionalInk;
            Canvas.willRenderCanvases-=SeparateTiers;
            Canvas.willRenderCanvases-=Enforce;
        }
    }
}
