using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Eldoria.ReferenceClean;
using Eldoria.UI.RoyalGold;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Eldoria.BreachWatch
{
    // New, independent presentation object. The canonical game/session is reused,
    // with exclusive Vigilia artwork in production. Canonical gameplay
    // controllers and their live input bindings remain authoritative.
    [DisallowMultipleComponent]
    public sealed class BreachWatchHud : MonoBehaviour
    {
        const string RootName = "VIGILIA / independent canvas";
        static readonly Color TextIvory = new Color(.98f,.94f,.84f,1f);
        static readonly Color Muted = new Color(.88f,.85f,.79f,1f);
        static readonly Color Copper = new Color(.92f,.70f,.40f,1f);
        static readonly Color Locked = new Color(.38f,.39f,.39f,1f);
        ValoriaIntegratedWorld host;
        Canvas canvas;
        BreachWatchDestinationBridge destinationBridge;
        BreachWatchMailboxBridge mailboxBridge;
        BreachWatchModalBridge modalBridge;
        BreachWatchHeroesBridge heroesBridge;
        BreachWatchRetentionBridge retentionBridge;
        BreachWatchResourceBagBridge resourceBagBridge;
        CanvasScaler scaler;
        GraphicRaycaster raycaster;
        Canvas legacyCanvas;
        bool productionPresentation;
        public bool ProductionPresentation => productionPresentation;
        GraphicRaycaster legacyRaycaster;
        CanvasGroup legacyGroup;
        bool originalCanvas, originalRaycaster, originalBlocks, originalInteractable;
        Func<Vector2,bool> priorPointerBlocker;
        readonly List<RaycastResult> pointerHits = new List<RaycastResult>();
        readonly Dictionary<Camera,int> originalCameraMasks = new Dictionary<Camera,int>();
        float originalAlpha;
        Font font, boldFont, bodyFont, bodyBoldFont;
        RectTransform uiRoot;
        RectTransform identity, objective, panel, portraitFrame, descriptionDivider, buttonRow, utilityRail, feedbackPlate;
        RectTransform closePainted, firstBuildGuide, firstBuildParcel;
        RectTransform[] resourceChips = new RectTransform[3];
        Text identityName, identityPower, chapterName, chapterObjective, chapterProgress;
        int buildingNameMaxFont=18,buildingNameMinFont=16;
        Text[] resourceAmounts = new Text[3];
        Image[] resourceIllustrations = new Image[3];
        Text buildingName, buildingLevel, buildingFunction, buildingCosts, buildingState, actionLabel, feedback, costHeader;
        readonly Image[] costIcons = new Image[2];
        readonly Text[] costQuantities = new Text[2];
        Button actionButton, closeButton;
        Text closeGlyph;
        RawImage portraitView;
        BreachWatchBuildingPortrait buildingPortrait;
        ValoriaWorldPortraits worldPortraits;
        Texture2D destinationPainting;
        BreachWatchCityComposition cityComposition;
        BreachWatchPlate actionPlate;
        Image exactOwnerGoldBorder;
        ValoriaCoronaHudComposition coronaHeader;
        readonly Button[] navButtons = new Button[5];
        Button mailUtilityButton;
        readonly Image[] navFaces = new Image[5];
        static readonly string[] NavigationArtwork = {
            "icon_city", "icon_resources", "icon_army", "icon_world", "icon_heroes"
        };
        string selected="";
        int selectedTab;
        bool fullObjective,lastLaterChapter,lastLongBastionDescription,lastCompactFirstBastion;
        bool laterLandscapeChapterInk;
        bool lastPortrait;
        int lastWidth=-1,lastHeight=-1;
        int lastNavigationMask=-1,lastResourceCount=-1;
        UnityEngine.Rect lastSafeArea=UnityEngine.Rect.zero;
        bool lastWorldMode;
        float nextRefresh;
        float feedbackUntil;
        bool created;
        RoyalSnapshot snapshot;
        readonly string[] navLabels = {"REINO", "RECURSOS", "EJÉRCITO", "EXPLORAR", "HÉROES"};
        // One canonical navigation artwork mapping. The medallion sprites
        // are complete original illustrations; NEVER create vector placeholder
        // icon components behind or on top of these five surfaces.

        public bool IndependentCanvas => canvas && legacyCanvas && canvas!=legacyCanvas
            && canvas.transform.parent != legacyCanvas.transform;
        public bool LegacyPresentationHidden => legacyCanvas && !legacyCanvas.enabled
            && legacyGroup && legacyGroup.alpha<.001f;
        public string SelectedBuildingId => selected;
        public RoyalSnapshot CurrentSnapshot => snapshot;
        public bool HasRealSession => host && host.Read(selected,host.English)!=null;
        public Canvas NativeCanvas => canvas;
        // Staged bridge: management routes remain hidden until native
        // destination proof is accepted. No production-screen takeover.
        public BreachWatchDestinationBridge RealDestinations => destinationBridge;
        public BreachWatchMailboxBridge RealMailbox => mailboxBridge;
        public Button ActualMailboxEntry => mailUtilityButton;
        public BreachWatchHeroesBridge RealHeroes => heroesBridge;
        public BreachWatchRetentionBridge RealRetention => retentionBridge;
        public bool CanonicalModalVisibleOnIndependentCanvas => modalBridge &&
            modalBridge.Installed;
        public Button BuildingAction => actionButton;
        public Button BuildingClose => closeButton;
        public RectTransform BuildingPanel => panel;
        public bool HasLiveBuildingPortrait => buildingPortrait && buildingPortrait.HasLiveBuilding;
        public bool PortraitCityFramed => cityComposition && cityComposition.PortraitFramed;
        public float PortraitCityOrthographicSize => cityComposition?cityComposition.OrthographicSize:0f;
        public bool BuildingPortraitEdgeClipped =>
            buildingPortrait && buildingPortrait.PortraitGeometryClipped;
        public UnityEngine.Rect BuildingPortraitUvRect =>
            portraitView ? portraitView.uvRect : UnityEngine.Rect.zero;
        public UnityEngine.Rect BuildingPortraitMeshUvBounds =>
            buildingPortrait ? buildingPortrait.LastGeometryUvBounds :
                UnityEngine.Rect.zero;
        public string LastFeedback => feedback?feedback.text:"";
        public bool HasVisibleFeedbackPlate =>
            feedbackPlate && feedbackPlate.gameObject.activeInHierarchy;
        public bool BuildingPortraitExclusive => buildingPortrait && buildingPortrait.RenderedFromIsolatedRealMeshes;
        public float BuildingPortraitDrawnFraction => buildingPortrait ? buildingPortrait.NonBackgroundPixelFraction : 0f;
        public float BuildingPortraitTransparentBackground =>
            buildingPortrait ? buildingPortrait.TransparentBackdropFraction : 0f;
        public float BuildingPortraitOpaqueMasonry =>
            buildingPortrait ? buildingPortrait.OpaqueMasonryFraction : 0f;
        public bool HasNativePremiumTypography =>
            font && boldFont && bodyFont && bodyBoldFont &&
            font==Resources.Load<Font>("VigiliaArt/Fonts/CormorantGaramond-Regular") &&
            boldFont==Resources.Load<Font>("VigiliaArt/Fonts/CormorantGaramond-SemiBold") &&
            bodyFont==Resources.Load<Font>("VigiliaArt/Fonts/LibreBaskerville-Regular") &&
            bodyBoldFont==Resources.Load<Font>("VigiliaArt/Fonts/LibreBaskerville-Bold");
        // Historical three-seal Vigilia acceptance predicate.
        public bool HasOwnerApprovedUtilityArtwork => false;
        public bool HasPremiumCarvedQuest
        {
            get
            {
                var tablet=objective?objective.GetComponent<BreachWatchPlate>():null;
                return tablet && tablet.sprite &&
                    tablet.sprite.name=="mission" &&
                    tablet.type==Image.Type.Sliced &&
                    !tablet.preserveAspect;
            }
        }
        public bool HasSinglePremiumIdentity =>
            identity && identity.GetComponent<BreachWatchPlate>() &&
            identity.GetComponent<BreachWatchPlate>().sprite &&
            identity.GetComponent<BreachWatchPlate>().sprite.name=="profile" &&
            identity.GetComponent<BreachWatchPlate>().type==Image.Type.Sliced &&
            // The original painted profile already contains shading.
            // Do not require a second uGUI Shadow after the approved
            // single-surface unification.
            !identity.GetComponent<Shadow>() &&
            identity.GetComponentsInChildren<Graphic>(true).Length==3;

        public bool HasPremiumResourceSurfaces
        {
            get
            {
                for(int i=0;i<resourceChips.Length;i++)
                {
                    if(!resourceChips[i])return false;
                    var surface=resourceChips[i].GetComponent<BreachWatchPlate>();
                    if(!surface || !surface.sprite ||
                       surface.sprite.name!="resource" ||
                       surface.type!=Image.Type.Sliced)return false;
                }
                return true;
            }
        }
        public bool HasTrueResourceIllustrations =>
            resourceIllustrations[0] && resourceIllustrations[0].sprite &&
            resourceIllustrations[0].sprite.name=="wood" &&
            resourceIllustrations[1] && resourceIllustrations[1].sprite &&
            resourceIllustrations[1].sprite.name=="stone" &&
            resourceIllustrations[2] && resourceIllustrations[2].sprite &&
            resourceIllustrations[2].sprite.name=="food";
        public bool UsesCompactRealmCrest =>
            identity &&
            identity.GetComponent<BreachWatchPlate>() &&
            identity.GetComponent<BreachWatchPlate>().sprite ==
                Resources.Load<Sprite>("VigiliaArt/CleanRoom/profile");
        // The historical checks certify the former Vigilia art only.
        public bool UsesOriginalPaintedMedallions => false;
        public bool UsesPremiumSculptedMedallions => false;
        public bool UsesApprovedReferenceMedallions => false;
        // One new painted card, no older decorative layers underneath it.
        public bool UsesPremiumForgedPortraitFrame =>
            portraitFrame && !portraitFrame.GetComponent<Graphic>() &&
            portraitView && portraitView.transform.IsChildOf(portraitFrame);
        public bool UsesExactOwnerApprovedGoldBorder =>
            !exactOwnerGoldBorder && panel && panel.GetComponent<Image>() &&
            panel.GetComponent<Image>().sprite ==
                Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/activity_panel_wide");
        public bool UsesSinglePremiumContext =>
            panel && panel.GetComponent<Image>() &&
            panel.GetComponent<Image>().sprite ==
                Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/activity_panel_wide") &&
            panel.GetComponent<Image>().type==Image.Type.Simple &&
            !panel.GetComponent<BreachWatchPanelInk>() &&
            !panel.GetComponent<BreachWatchPlate>() &&
            UsesExactOwnerApprovedGoldBorder;
        public bool UsesPremiumBurgundyAction =>
            actionPlate && actionPlate.sprite &&
            actionPlate.sprite==Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/action_arcane") &&
            actionPlate.type==Image.Type.Simple &&
            actionPlate.preserveAspect &&
            !actionPlate.raycastTarget &&
            actionPlate.transform.parent==actionButton.transform;
        public IReadOnlyList<Button> NavButtons => navButtons;
        // Native read-only proof: an unavailable third resource must be
        // physically absent, not an empty capsule with a fake dash.
        public int VisibleResourceCount
        {
            get
            {
                int count=0;
                foreach(var chip in resourceChips)
                    if(chip && chip.gameObject.activeInHierarchy)count++;
                return count;
            }
        }

        public static BreachWatchHud Install(ValoriaIntegratedWorld source)
        {
            if(!source || !source.Ready || !source.Hud)throw new InvalidOperationException("BreachWatch needs a ready canonical Valoria session");
            var existing=FindFirstObjectByType<BreachWatchHud>();
            if(existing) return existing;
            var obj=new GameObject(RootName,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            obj.layer=5; // Unity's UI layer, included in the real camera's capture mask.
            var hud=obj.AddComponent<BreachWatchHud>();
            hud.Initialize(source);
            if(BreachWatchProductionPresentation.Required)
                hud.EnableProductionPresentation();
            return hud;
        }

        public void EnableProductionPresentation()
        {
            if(productionPresentation)return;
            productionPresentation=true;
            var typography=GetComponent<BreachWatchTypography>();
            if(!typography)typography=gameObject.AddComponent<BreachWatchTypography>();
            typography.AllDestinations=true;
            if(!typography.SetCandidate(true))
                throw new InvalidOperationException("Production Vigilia font set missing");
            var expeditions=host.GetComponent<ValoriaMarchPresentation>();
            if(!expeditions)throw new InvalidOperationException("Canonical expedition presenter missing");
            expeditions.UseVisibleHud((RectTransform)transform,identity,coronaHeader.ResourceRow,
                objective,buttonRow,Resources.Load<Font>("VigiliaArt/Fonts/SourceSans3-Semibold"));
            gameObject.AddComponent<BreachWatchProductionPresentation>().Initialize(legacyCanvas);
        }

        void Initialize(ValoriaIntegratedWorld source)
        {
            host=source;
            cityComposition=gameObject.AddComponent<BreachWatchCityComposition>();
            cityComposition.Initialize(source);
            canvas=GetComponent<Canvas>();scaler=GetComponent<CanvasScaler>();raycaster=GetComponent<GraphicRaycaster>();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.planeDistance=1f;canvas.overrideSorting=true;canvas.sortingOrder=5000;
            SyncLiveCamera();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;scaler.scaleFactor=1f;
            // Stable 2K sprite-border conversion: Image divides sprite PPU
            // by the Canvas reference PPU when generating sliced geometry.
            scaler.referencePixelsPerUnit=100f;
            raycaster.enabled=true;
            // The old RoyalInputGate detects only descendants of RoyalHUD.
            // A new standalone Canvas must block world gestures itself.
            if(host.City && host.City.Presenter)
            {
                priorPointerBlocker=host.City.Presenter.ExternalPointerBlocked;
                host.City.Presenter.ExternalPointerBlocked=BlocksNativePointer;
            }
            // Old presentation is explicitly switched OFF. It is not a background
            // component or a graphics donor; its live bridge remains available
            // for world selection and gameplay while this proof is active.
            legacyCanvas=host.Hud.GetComponent<Canvas>();
            legacyRaycaster=host.Hud.GetComponent<GraphicRaycaster>();
            legacyGroup=host.Hud.GetComponent<CanvasGroup>();
            host.Hud.SelectionChanged+=OnCanonicalSelection;
            originalCanvas=legacyCanvas.enabled;
            originalRaycaster=legacyRaycaster && legacyRaycaster.enabled;
            originalAlpha=legacyGroup?legacyGroup.alpha:1;
            originalBlocks=legacyGroup && legacyGroup.blocksRaycasts;
            originalInteractable=legacyGroup && legacyGroup.interactable;
            legacyCanvas.enabled=false;
            if(legacyRaycaster)legacyRaycaster.enabled=false;
            if(legacyGroup){legacyGroup.alpha=0;legacyGroup.blocksRaycasts=false;legacyGroup.interactable=false;}
            // Original, redistributable OFL type belongs to Vigilia alone.
            // Avoid device-dependent Georgia/Arial substitutions on Android.
            font=Resources.Load<Font>("VigiliaArt/Fonts/CormorantGaramond-Regular");
            boldFont=Resources.Load<Font>("VigiliaArt/Fonts/CormorantGaramond-SemiBold");
            bodyFont=Resources.Load<Font>("VigiliaArt/Fonts/LibreBaskerville-Regular");
            bodyBoldFont=Resources.Load<Font>("VigiliaArt/Fonts/LibreBaskerville-Bold");
            if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(!bodyFont)bodyFont=font;
            if(!bodyBoldFont)bodyBoldFont=boldFont;
            if(!font)font=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Arial"},20);
            uiRoot=Rect("Safe composition",transform);
            Stretch(uiRoot);
            BuildIndependentComponents();
            destinationBridge=gameObject.AddComponent<BreachWatchDestinationBridge>();
            destinationBridge.Initialize(host,canvas);
            mailboxBridge=gameObject.AddComponent<BreachWatchMailboxBridge>();
            mailboxBridge.Initialize(host,canvas);
            heroesBridge=gameObject.AddComponent<BreachWatchHeroesBridge>();
            heroesBridge.Initialize(host,canvas,destinationBridge);
            retentionBridge=gameObject.AddComponent<BreachWatchRetentionBridge>();
            retentionBridge.Initialize(host,canvas);
            // The legacy Canvas is disabled, but actual story/confirmation
            // callbacks still live on its canonical ModalWindow. Move and
            // restyle that ONE modal so it cannot become invisible in Vigilia.
            modalBridge=gameObject.AddComponent<BreachWatchModalBridge>();
            if(!modalBridge.Initialize(host,canvas))
                throw new InvalidOperationException(
                    "Canonical narrative/modal bridge missing for independent HUD");
            resourceBagBridge=gameObject.AddComponent<BreachWatchResourceBagBridge>();
            resourceBagBridge.Initialize(host,canvas,resourceChips,mailUtilityButton);
            created=true;Reflow(Screen.width,Screen.height);RenderNow();
            // Explicit candidate only; the ordinary UI keeps its exact fonts.
            if(BreachWatchTypography.IsOptedIn(UnityEngine.Application.absoluteURL))
                canvas.gameObject.AddComponent<BreachWatchTypography>().SetCandidate(true);
        }

        static RectTransform Rect(string name,Transform parent)
        {
            // Native Unity GraphicRaycaster requires an actual CanvasRenderer for every Graphic.
            // Do not rely on the UI component being added after RectTransform.
            var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer));obj.layer=5;obj.transform.SetParent(parent,false);
            return (RectTransform)obj.transform;
        }
        static void Stretch(RectTransform rect)
        {
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,.5f);
            rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;
        }
        static void At(RectTransform rt,float x,float top,float width,float height)
        {
            rt.anchorMin=rt.anchorMax=new Vector2(0,1);
            rt.pivot=new Vector2(0,1);
            rt.anchoredPosition=new Vector2(x,-top);
            rt.sizeDelta=new Vector2(Mathf.Max(1,width),Mathf.Max(1,height));
        }
        static void Fill(RectTransform rt,float margin=0)
        {
            Stretch(rt);rt.offsetMin=new Vector2(margin,margin);rt.offsetMax=new Vector2(-margin,-margin);
        }
        BreachWatchPlate Plate(RectTransform rect,BreachWatchPlate.PlateType type)
        {
            var p=rect.gameObject.AddComponent<BreachWatchPlate>();p.Type=type;p.raycastTarget=false;return p;
        }
        void AddContactShadow(RectTransform surface,float depth,float opacity)
        {
            // The carved metal is a physical, raised tablet. Give the actual
            // UI surface a restrained contact shadow that follows its true
            // outline, never a huge opaque rectangle covering the city.
            var shadow=surface.gameObject.AddComponent<Shadow>();
            shadow.effectColor=new Color(.01f,.008f,.006f,
                Mathf.Clamp01(opacity));
            shadow.effectDistance=new Vector2(1f,-depth);
            shadow.useGraphicAlpha=true;
        }

        BreachWatchGlyph Glyph(Transform parent,string name,BreachWatchGlyph.Sigil symbol)
        {
            var rect=Rect(name,parent);var g=rect.gameObject.AddComponent<BreachWatchGlyph>();
            g.Type=symbol;g.Ink=TextIvory;g.raycastTarget=false;return g;
        }
        Text Label(Transform parent,string name,int size,TextAnchor align,Color tint,bool bold=false)
        {
            var rect=Rect(name,parent);
            var text=rect.gameObject.AddComponent<Text>();
            // Keep numerals and full gameplay requirements in legible
            // Baskerville. Use genuine, slightly narrower OFL Cormorant for
            // concise two-line inscriptions and the upgrade button: the
            // latter now fits without truncation at phone width.
            bool display=name=="Player name" || name=="Real building name" ||
                name=="Real building level" ||
                name=="Compact engraved cost heading" ||
                name=="Actual chapter" || name=="Actual objective" ||
                name=="Real effects" || name=="Real action title" ||
                name=="Real state and timer";
            Font regular=display?font:bodyFont;
            Font heavy=display?boldFont:bodyBoldFont;
            text.font=bold && heavy ? heavy : regular;
            text.fontSize=size;
            text.alignment=align;
            text.color=tint;
            text.fontStyle=bold && !heavy ? FontStyle.Bold : FontStyle.Normal;
            if(name=="Compact engraved cost heading" ||
               name=="Actual chapter" || name=="Real action title")
            {
                text.resizeTextForBestFit=true;
                text.resizeTextMinSize=12;
                text.resizeTextMaxSize=size;
            }
            text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;
            text.supportRichText=false;text.raycastTarget=false;
            var shadow=rect.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,.01f,.01f,.65f);
            shadow.effectDistance=new Vector2(0,-1);
            return text;
        }
        Button Button(RectTransform rect,Action click)
        {
            var graphic=rect.GetComponent<BreachWatchPlate>();
            if(graphic)graphic.raycastTarget=true; // actual graphic participates in EventSystem raycasting
            var b=rect.gameObject.AddComponent<Button>();
            UseSourceArtInteraction(b,graphic ? (Graphic)graphic : rect.GetComponent<Graphic>());
            b.onClick.AddListener(()=>click());return b;
        }
        // The painted sprite is also the visible input state. The invisible
        // full-size Image remains ONLY the 44px+ raycast surface; it never
        // displays a separate pressed plate, ring or hover graphic.
        static void UseSourceArtInteraction(Button button,Graphic paint)
        {
            if(!button)return;
            var colors=button.colors;
            colors.normalColor=Color.white;
            colors.highlightedColor=new Color32(250,239,213,255);
            colors.selectedColor=new Color(.90f,.96f,.93f);
            colors.pressedColor=new Color(.74f,.82f,.77f,1f);
            colors.disabledColor=new Color(.55f,.57f,.56f,.7f);
            colors.fadeDuration=.09f;
            button.colors=colors;
            if(paint)button.targetGraphic=paint;
            button.transition=Selectable.Transition.ColorTint;
        }
        RectTransform BuildButton(Transform parent,string name,BreachWatchGlyph.Sigil icon,Action action,
            BreachWatchPlate.PlateType kind=BreachWatchPlate.PlateType.Basalt)
        {
            var rt=Rect(name,parent);var hitSurface=Plate(rt,kind);
            // A visible Graphic must accept the pointer for Unity's GraphicRaycaster.
            // The parent Button then receives the normal pointerClick event.
            hitSurface.SetPointerInput(true);
            var b=Button(rt,action);
            b.targetGraphic=hitSurface;
            var glyph=Glyph(rt,"Carved sigil",icon);
            Fill((RectTransform)glyph.transform,10);
            return rt;
        }
        void BuildIndependentComponents()
        {
            coronaHeader=new ValoriaCoronaHudComposition(uiRoot,
                Resources.Load<Font>("VigiliaArt/Fonts/SourceSans3-Semibold"),
                Resources.Load<Sprite>("VigiliaArt/FreshArt/wood"),
                Resources.Load<Sprite>("VigiliaArt/FreshArt/stone"),
                Resources.Load<Sprite>("VigiliaArt/FreshArt/food"));
            identity=coronaHeader.Identity;
            ValoriaControllerArtwork.Mark(identity);
            ValoriaControllerArtwork.Mark(coronaHeader.ResourceRow);
            resourceChips=coronaHeader.ResourceChips;
            resourceIllustrations=coronaHeader.ResourceIllustrations;
            resourceAmounts=coronaHeader.ResourceAmounts;
            identityName=coronaHeader.IdentityName;
            identityPower=coronaHeader.IdentityPower;
            objective=Rect("Chapter side tablet",uiRoot);
            var chapterStone=Plate(objective,BreachWatchPlate.PlateType.Basalt);
            var angledPlate=Resources.Load<Sprite>(
                "ValoriaModular25D/UI/CoronaBrecha/activity_panel_wide");
            if(!angledPlate)throw new InvalidOperationException(
                "Missing Corona de la Brecha activity panel");
            // The actual tapered ornament is a single authored silhouette:
            // never silently fall back to a generic procedural dark panel.
            chapterStone.ApplyIndependentArt(angledPlate,true);
            chapterStone.color=Color.white;
            chapterStone.preserveAspect=false;

            // No extra shadow: the carved quest PNG already has a baked
            // shadow and finished outline. This is one plate, not two.
            // The approved stone already has an engraved ornamental
            // silhouette. Do not paste a bright vector tower ON TOP of it:
            // the live chapter title itself identifies the real quest.
            chapterName=Label(objective,"Actual chapter",15,TextAnchor.UpperLeft,Copper,true);
            chapterName.lineSpacing=.93f;
            chapterObjective=Label(objective,"Actual objective",17,TextAnchor.UpperLeft,TextIvory);
            chapterProgress=Label(objective,"Objective progress",14,TextAnchor.UpperLeft,Muted);
            // Genuine Unity 6000.3.23f1 run 42823264943 proved that the
            // new art's 12-unit objective row rendered ZERO glyphs with
            // default VerticalWrapMode.Truncate, despite source-only font
            // width checks passing. The fraction needed the same repair.
            // Overflow draws real glyphs without deleting or falsifying a
            // quest row; native GPU and line-count verification still enforce
            // one legible line and no overlap with the next real row.
            chapterObjective.verticalOverflow=VerticalWrapMode.Overflow;
            chapterProgress.verticalOverflow=VerticalWrapMode.Overflow;
            var questPlate=objective.GetComponent<BreachWatchPlate>();questPlate.raycastTarget=true;
            var questHit=Button(objective,OpenChapterObjective);
            questHit.targetGraphic=questPlate;
            questHit.interactable=true;
            utilityRail=Rect("Mailbox controls",uiRoot);
            utilityRail.gameObject.SetActive(false);
            var mail=Rect("CORREO / real introduced mailbox",utilityRail);
            var mailFace=mail.gameObject.AddComponent<Image>();
            mailFace.sprite=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/icon_supplies");
            if(!mailFace.sprite)throw new InvalidOperationException("Missing Corona mailbox medallion");
            mailFace.preserveAspect=true;
            mailFace.raycastTarget=true;
            mailUtilityButton=Button(mail,OpenActualMailbox);
            mailUtilityButton.targetGraphic=mailFace;
            mailUtilityButton.interactable=false;
            var mailCaption=Label(mail,"Caption",14,TextAnchor.MiddleCenter,TextIvory);
            mailCaption.text="CORREO";
            mailCaption.font=Resources.Load<Font>("VigiliaArt/Fonts/SourceSans3-Semibold");
            mailCaption.rectTransform.anchorMin=Vector2.zero;
            mailCaption.rectTransform.anchorMax=new Vector2(1f,0f);
            mailCaption.rectTransform.pivot=new Vector2(.5f,0f);
            mailCaption.rectTransform.sizeDelta=new Vector2(0f,14f);
            mailCaption.rectTransform.anchoredPosition=Vector2.zero;
            ValoriaControllerArtwork.Mark(mail);
            panel=Rect("Independent selected-building cartouche",uiRoot);
            var finishedPanel=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/activity_panel_wide");
            if(!finishedPanel)throw new InvalidOperationException("Missing Corona de la Brecha building panel");
            var singleSlate=panel.gameObject.AddComponent<Image>();
            singleSlate.sprite=finishedPanel;
            singleSlate.color=Color.white;
            singleSlate.type=Image.Type.Simple;
            singleSlate.preserveAspect=false;
            singleSlate.raycastTarget=true;
            exactOwnerGoldBorder=null;
            portraitFrame=Rect("One clean real building diorama viewport",panel);
            var liveView=Rect("Live 3D building portrait / no old HUD sprites",portraitFrame);
            Fill(liveView,5);
            portraitView=liveView.gameObject.AddComponent<RawImage>();
            portraitView.color=Color.white;
            portraitView.raycastTarget=false;
            buildingPortrait=gameObject.AddComponent<BreachWatchBuildingPortrait>();
            buildingPortrait.Initialize(portraitView);
            // The actual stone card has its own sculpted source contour.
            // A separate vector castle floated over the metal and the
            // live title redundantly said the same thing twice. Remove it;
            // reserve a single calm typographic header within the stone.
            buildingName=Label(panel,"Real building name",22,TextAnchor.MiddleLeft,TextIvory,true);
            buildingLevel=Label(panel,"Real building level",15,TextAnchor.MiddleLeft,Copper,true);
            buildingFunction=Label(panel,"Real effects",17,TextAnchor.UpperLeft,TextIvory);
            descriptionDivider=Rect("Original engraved narrative divider",panel);
            var divider=descriptionDivider.gameObject.AddComponent<BreachWatchSectionDivider>();
            divider.raycastTarget=false;
            costHeader=Label(panel,"Compact engraved cost heading",14,
                TextAnchor.MiddleCenter,Copper,true);
            costHeader.text="COSTE DE LA MEJORA";
            buildingCosts=Label(panel,"Real costs",15,TextAnchor.UpperLeft,TextIvory);
            for(int i=0;i<2;i++)
            {
                var icon=Rect(i==0?"Real wood icon":"Real stone icon",panel);
                var image=icon.gameObject.AddComponent<Image>();
                image.sprite=Resources.Load<Sprite>("VigiliaArt/FreshArt/"+(i==0?"wood":"stone"));
                image.type=Image.Type.Simple;
                image.preserveAspect=true;
                image.raycastTarget=false;
                costIcons[i]=image;
                costQuantities[i]=Label(panel,i==0?"Actual wood cost":"Actual stone cost",16,
                    TextAnchor.MiddleLeft,TextIvory,true);
            }
            buildingState=Label(panel,"Real state and timer",15,TextAnchor.UpperLeft,Muted);
            // Never make the actual timer disappear because a tighter source
            // plate has a line box smaller than Legacy Text line metrics.
            buildingState.verticalOverflow=VerticalWrapMode.Overflow;
            // Source-faithful one-piece owner circular close X. Remove the
            // old black octagon, its vector cross and decorative double rim.
            // As with navigation/CTA, the root is a full-height *invisible*
            // touch target and the child is the ONE painted graphic.
            var closeRect=Rect("Close selected building",panel);
            var closeHit=closeRect.gameObject.AddComponent<Image>();
            closeHit.color=new Color(0f,0f,0f,0f);
            closeHit.raycastTarget=true;
            closeButton=Button(closeRect,()=>SelectBuilding(""));
            closeButton.targetGraphic=closeHit;
            closeButton.transition=Selectable.Transition.None;
            var goldenClose=Resources.Load<Sprite>(
                "ValoriaModular25D/UI/CoronaBrecha/nav_medallion");
            if(!goldenClose)
                throw new InvalidOperationException(
                    "Missing Corona de la Brecha close medallion");
            closePainted=Rect("Single owner-approved circular gold X",closeRect);
            var closeIcon=closePainted.gameObject.AddComponent<Image>();
            closeIcon.sprite=goldenClose;
            closeIcon.preserveAspect=true;
            closeIcon.raycastTarget=false;
            closeGlyph=Label(closePainted,"Close building",24,TextAnchor.MiddleCenter,TextIvory,true);
            closeGlyph.text="×";
            closeGlyph.raycastTarget=false;
            Fill(closeGlyph.rectTransform);
            UseSourceArtInteraction(closeButton,closeIcon);
            var actionRect=Rect("Original gameplay action / new presentation",panel);
            var actionHit=actionRect.gameObject.AddComponent<Image>();
            actionHit.color=new Color(0f,0f,0f,0f);
            actionHit.raycastTarget=true;
            actionButton=Button(actionRect,SubmitSelectedBuilding);
            actionButton.targetGraphic=actionHit;
            actionButton.transition=Selectable.Transition.None;
            var originalArt=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/action_arcane");
            if(!originalArt)
                throw new InvalidOperationException(
                    "Missing Corona de la Brecha action plate");
            var actionVisual=Rect("One owner-approved real hammered burgundy image",actionRect);
            actionPlate=Plate(actionVisual,BreachWatchPlate.PlateType.Action);
            actionPlate.ApplyIndependentArt(originalArt);
            actionPlate.type=Image.Type.Simple;
            actionPlate.preserveAspect=true;
            actionPlate.raycastTarget=false;
            UseSourceArtInteraction(actionButton,actionPlate);
            // A blocked native button retains pointer click feedback but no
            // fake upgrade command. Dynamic label is the ONLY overlay allowed.
            var explanation=actionRect.gameObject.AddComponent<BreachWatchUnavailableActionHint>();
            explanation.Initialize(this,actionButton);
            actionLabel=Label(actionButton.transform,"Real action title",17,
                TextAnchor.MiddleCenter,TextIvory,true);
            Fill(actionLabel.rectTransform,6);
            buttonRow=Rect("Corona navigation",uiRoot);
            var dockFont=Resources.Load<Font>("VigiliaArt/Fonts/SourceSans3-Semibold");
            if(!dockFont)throw new InvalidOperationException("Missing Corona navigation font");
            for(int i=0;i<navButtons.Length;i++)
            {
                int index=i;
                var root=Rect(navLabels[i],buttonRow);
                var touch=root.gameObject.AddComponent<Image>();
                touch.color=Color.clear;
                touch.raycastTarget=true;
                var button=Button(root,()=>Navigate(index));
                var art=Rect("Medallion",root);
                Stretch(art);
                art.anchorMin=new Vector2(0f,.16f);
                var face=art.gameObject.AddComponent<Image>();
                face.sprite=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/"+NavigationArtwork[i]);
                if(!face.sprite)throw new InvalidOperationException("Missing Corona navigation art: "+NavigationArtwork[i]);
                face.preserveAspect=true;
                face.raycastTarget=false;
                UseSourceArtInteraction(button,face);

                var captionRect=Rect("Caption",root);
                Stretch(captionRect);
                captionRect.anchorMax=new Vector2(1f,.24f);
                var caption=captionRect.gameObject.AddComponent<Text>();
                caption.text=navLabels[i];
                caption.font=dockFont;
                caption.fontSize=14;
                caption.resizeTextForBestFit=true;
                caption.resizeTextMinSize=10;
                caption.resizeTextMaxSize=14;
                caption.alignment=TextAnchor.MiddleCenter;
                caption.color=new Color32(248,238,220,255);
                caption.raycastTarget=false;
                var outline=captionRect.gameObject.AddComponent<Outline>();
                outline.effectColor=new Color(.075f,.045f,.12f,.92f);
                outline.effectDistance=new Vector2(.65f,-.65f);
                ValoriaControllerArtwork.Mark(root);
                navButtons[i]=button;
                navFaces[i]=face;
            }
            feedbackPlate=Rect("Temporary real action requirement tablet",uiRoot);
            var feedbackStone=Plate(feedbackPlate,BreachWatchPlate.PlateType.Resource);
            var authoredStone=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/world_rune");
            if(authoredStone)feedbackStone.ApplyIndependentArt(authoredStone,true);
            feedbackStone.raycastTarget=false;
            feedback=Label(feedbackPlate,"Action feedback / live or disabled",
                15,TextAnchor.MiddleCenter,TextIvory);
            Fill(feedback.rectTransform,5);
            feedbackPlate.gameObject.SetActive(false);
            feedback.text="";
        }
        void SetFeedback(string value)
        {
            if(feedback)feedback.text=value??"";
            bool show=!string.IsNullOrWhiteSpace(value);
            if(feedbackPlate)feedbackPlate.gameObject.SetActive(show);
            feedbackUntil=show?Time.unscaledTime+4.0f:0f;
        }
        public void ExplainUnavailableAction()
        {
            var b=snapshot?.Building;
            if(b==null || actionButton.interactable)return;
            string reason=b.Action?.Reason??"";
            if(string.IsNullOrWhiteSpace(reason))
                reason=b.OperationActive
                    ? (host.English?"Operation in progress":"Operación en curso")
                    : (host.English?"Action unavailable":"Acción no disponible");
            // Remove formatting breaks only, never invent different
            // mechanics, costs or requirements.
            SetFeedback(reason.Replace("\r"," ").Replace("\n"," "));
        }
        void OnCanonicalSelection(string id)
        {
            selected=id??"";
            SetFeedback("");
            if(host && host.InWorld)selectedTab=3;
            else if(selected=="sawmill" || selected=="barracks" ||
                    selected=="upgrade-barracks" || selected=="granary" ||
                    selected=="stoneworks")selectedTab=1;
            else if(selected=="bastion")selectedTab=0;
            if(created)RenderNow();
        }

        // The actual scene mode changes which Unity camera is enabled.
        // Both cameras must render our NEW UI layer, including on real devices,
        // not only when a native capture temporarily modifies cullingMask.
        void SyncLiveCamera()
        {
            if(!host||!canvas)return;
            var active=host.PlayerCamera;
            if(!active)return;
            if(!originalCameraMasks.ContainsKey(active))
                originalCameraMasks.Add(active,active.cullingMask);
            active.cullingMask|=1<<5;
            if(canvas.worldCamera!=active)canvas.worldCamera=active;
        }

        public void SelectBuilding(string id)
        {
            if(!host)return;
            selected=id??"";
            SetFeedback("");
            // Reuse ONLY the existing real selection command and route, not UI.
            host.Hud.SelectBuilding(selected);
            RenderNow();
        }
        void SubmitSelectedBuilding()
        {
            if(!host||snapshot?.Building?.Action==null||!snapshot.Building.Action.Enabled)return;
            var action=snapshot.Building.Action;
            var result=host.Submit(action);SetFeedback(result.Message);
            RenderNow();
        }
        // The two original city buttons always exist. Each other gilded
        // medallion appears ONLY at its authoritative narrative unlock.
        // Routes open the ONE canonical destination reparented into this
        // Canvas, never the older blue screen and never a fake placeholder.
        int NavigationMask()
        {
            int mask=(1<<0)|(1<<1);
            if(!host)return mask;
            if(destinationBridge && host.CanOpen(RoyalSection.Army) &&
               Eldoria.Domain.NarrativeCoherenceRules.Seen(host.City.Gateway.Snapshot(),"march-preparation"))
                mask|=1<<2;
            if(host.CanOpen(RoyalSection.World))
                mask|=1<<3;
            var hero=host.Hud
                ?host.Hud.GetComponent<Eldoria.HeroesUI.HeroesApprovedDestination>()
                :null;
            if(heroesBridge && hero && hero.CanOpenDestination!=null &&
               hero.CanOpenDestination())
                mask|=1<<4;
            return mask;
        }
        bool CanShowCanonicalMailbox()
        {
            if(!host || !host.Ready || !host.Hud || !host.City ||
               host.InWorld || !mailboxBridge || mailboxBridge.IsShowing)
                return false;
            var saved=host.City.Gateway?.Snapshot();
            var mailbox=saved?.Mailbox;
            if(mailbox==null || (mailbox.ReceivedEventIds?.Count??0)==0 &&
               (mailbox.Messages?.Count??0)==0)
                return false;
            var canonical=host.Hud.GetComponent<
                Eldoria.UI.RoyalGold.V2.RoyalGoldV41MailboxScreen>();
            if(!canonical || canonical.IsOpen ||
               host.Hud.NarrativeOpen ||
               (host.Hud.Modal && host.Hud.Modal.gameObject.activeSelf) ||
               (canonical.CanShowEntry!=null && !canonical.CanShowEntry()))
                return false;
            return !(destinationBridge && destinationBridge.IsShowing) &&
                !(heroesBridge && heroesBridge.IsShowing) &&
                !(retentionBridge && retentionBridge.IsShowing);
        }

        void UpdateMailSeal()
        {
            if(!utilityRail || !mailUtilityButton)return;
            bool show=CanShowCanonicalMailbox();
            utilityRail.gameObject.SetActive(show);
            mailUtilityButton.gameObject.SetActive(show);
            mailUtilityButton.interactable=show;
        }

        void OpenChapterObjective()
        {
            if(host && !host.InWorld && host.Hud)
            {
                var council=host.Hud.GetComponent<Eldoria.UI.RoyalGold.V2.RoyalGoldV3BuildingScreens>();
                if(council && council.TryOpenObjectiveCouncil(uiRoot))return;
            }
            fullObjective=!fullObjective;
            Reflow(lastWidth,lastHeight);
        }

        void OpenActualMailbox()
        {
            if(!CanShowCanonicalMailbox())return;
            if(mailboxBridge.TryOpen())
            {
                SetFeedback("");
                UpdateMailSeal();
            }
        }

        void Navigate(int index)
        {
            if(!host)return;
            switch(index)
            {
                case 0:
                    // City/Realm is a destination, not a tab label on the world.
                    // Return the canonical city camera before selecting Bastion.
                    if(host.InWorld && !host.TrySetWorld(false))return;
                    selectedTab=0;
                    SelectBuilding("bastion");
                    SyncLiveCamera();
                    break;
                case 1:
                    // Provisions belongs to the REAL city's resource building.
                    // Never show an inaccessible city card above the world.
                    if(host.InWorld && !host.TrySetWorld(false))return;
                    selectedTab=1;
                    SelectBuilding("sawmill");
                    SyncLiveCamera();
                    break;
                case 2:
                    // Ejército is the REAL, source-bound march composition.
                    // It cannot appear before Bastion/Barracks narrative
                    // unlock, and has no independent army save or mock troops.
                    if((NavigationMask()&(1<<2))==0)return;
                    if(host.InWorld && !host.TrySetWorld(false))return;
                    string lastBuilding=selected;
                    SelectBuilding("");
                    if(destinationBridge && destinationBridge.TryOpen(
                        Eldoria.UI.RoyalGold.V2.RoyalGoldV3ManagementScreens.Destination.March))
                    {
                        selectedTab=2;
                        RenderNow();
                    }
                    else
                    {
                        if(!string.IsNullOrEmpty(lastBuilding))
                            SelectBuilding(lastBuilding);
                        SetFeedback("Todavía no está disponible la marcha.");
                    }
                    break;
                case 4:
                    // The canonical heroine recruitment gate is stronger than
                    // a static level check; no premature, hollow Heroes button.
                    if((NavigationMask()&(1<<4))==0)return;
                    if(host.InWorld && !host.TrySetWorld(false))return;
                    string returnBuilding=selected;
                    SelectBuilding("");
                    if(heroesBridge && heroesBridge.TryOpen())
                    {
                        selectedTab=4;
                        RenderNow();
                    }
                    else
                    {
                        if(!string.IsNullOrEmpty(returnBuilding))
                            SelectBuilding(returnBuilding);
                        SetFeedback("Recluta primero a Lyra.");
                    }
                    break;
                case 3:
                    // Explore is idempotent. A second tap cannot accidentally
                    // return the player to the city; Reino handles that.
                    if(host.CanOpen(RoyalSection.World) && host.TrySetWorld(true))
                    {
                        selectedTab=3;
                        SelectBuilding("");
                        SyncLiveCamera();
                    }
                    break;
            }
        }
        void LateUpdate()
        {
            if(!created||!host)return;
            // A canonical modal handles its own Back/Close. When the actual
            // destination closes, restore the city navigation highlight;
            // never leave a selected emblem pointing at a hidden panel.
            if(selectedTab==2 && destinationBridge &&
               !destinationBridge.IsShowing)selectedTab=0;
            if(selectedTab==4 && heroesBridge &&
               !heroesBridge.IsShowing)selectedTab=0;
            if(feedbackUntil>0f && Time.unscaledTime>=feedbackUntil)
                SetFeedback("");
            // When the canonical world map returns to city it resets the
            // city camera. Restore the approved playable Bastion/bridge
            // composition exactly once, without stealing pan/zoom afterward.
            bool returning=lastWorldMode && !host.InWorld && cityComposition;
            if(returning)
                cityComposition.OnCityReentered(Screen.width,Screen.height);
            lastWorldMode=host.InWorld;
            SyncLiveCamera();
            if(lastWidth!=Screen.width||lastHeight!=Screen.height||
               lastSafeArea!=Screen.safeArea)
                Reflow(Screen.width,Screen.height);
            if(returning)cityComposition.FitBarracksOnReturn();
            if(firstBuildGuide && firstBuildGuide.gameObject.activeInHierarchy)
            {
                bool parcel=firstBuildGuide.parent==firstBuildParcel;
                float pulse=3f*Mathf.Sin(Time.unscaledTime*3f);
                firstBuildGuide.anchoredPosition=new Vector2(firstBuildGuide.localScale.x<0f?-2f:2f,parcel?3f+pulse:-2f-pulse);
            }
            if(Time.unscaledTime<nextRefresh)return;
            nextRefresh=Time.unscaledTime+.25f;RenderNow();
        }
        // Exact owner-approved compact composition, designed independently
        // of RoyalHUD and optimised for preserving visible playable world.
        // All geometry is uGUI: never paste a generated full-screen bitmap.
        bool LongBastionDescription()
        {
            var building=snapshot?.Building;
            return !string.IsNullOrEmpty(selected) && building!=null && building.Id=="bastion" &&
                building.Level>=2 && building.Level<=4;
        }
        bool CompactFirstBastionCard()
        {
            var building=snapshot?.Building;
            return !string.IsNullOrEmpty(selected) && building!=null &&
                building.Id=="bastion" && building.Level==1;
        }
        public void Reflow(int pixelWidth,int pixelHeight)
        {
            if(!canvas || !uiRoot)return;
            pixelWidth=Mathf.Max(320,pixelWidth);
            pixelHeight=Mathf.Max(300,pixelHeight);
            lastWidth=pixelWidth;
            lastHeight=pixelHeight;
            // On real phones, notches, system gestures and immersive mode
            // can change the safe area without a size/orientation change.
            lastSafeArea=Screen.safeArea;

            bool physicalDevice=(Screen.width==pixelWidth && Screen.height==pixelHeight);
            if(physicalDevice)
            {
                Rect safe=Screen.safeArea;
                if(safe.width>0 && safe.height>0 &&
                   safe.width<=Screen.width && safe.height<=Screen.height)
                {
                    uiRoot.anchorMin=new Vector2(safe.xMin/Screen.width,safe.yMin/Screen.height);
                    uiRoot.anchorMax=new Vector2(safe.xMax/Screen.width,safe.yMax/Screen.height);
                    uiRoot.offsetMin=Vector2.zero;
                    uiRoot.offsetMax=Vector2.zero;
                    pixelWidth=Mathf.Max(320,Mathf.RoundToInt(safe.width));
                    pixelHeight=Mathf.Max(300,Mathf.RoundToInt(safe.height));
                }
            }
            else Stretch(uiRoot);

            bool portrait=pixelHeight>pixelWidth;
            bool longBastion=LongBastionDescription();
            bool firstBastion=CompactFirstBastionCard();
            int navigationMask=NavigationMask();
            int visibleNav=0;
            for(int i=0;i<navButtons.Length;i++)
                if((navigationMask & (1<<i))!=0)visibleNav++;
            int visibleResources=snapshot!=null && snapshot.ShowFood?3:2;
            // The owner's selected city view deliberately shows the WHOLE
            // road, bridge and Bastion instead of a giant castle closeup.
            // This belongs to the new UI only and never changes gameplay
            // presets, saves or the regional World camera.
            if(cityComposition)cityComposition.Layout(pixelWidth,pixelHeight);
            // The original 1.75 clamp made the entire interface tiny on
            // 1170/1440px Retina phone render targets, even though 900px
            // portrait screenshots looked right. Keep the approved 900px
            // design proportions across *physical* mobile resolutions.
            // The .91 floor preserves tappable 44px nav on 390px captures.
            float scale=portrait
                ?Mathf.Clamp(pixelWidth/514f,.91f,3.00f)
                :Mathf.Clamp(Mathf.Min(pixelWidth/1250f,pixelHeight/680f),.86f,1.30f);
            scaler.scaleFactor=scale;
            float w=pixelWidth/scale,h=pixelHeight/scale;
            float margin=portrait?13f:18f;

            // The owner specifically rejected the thick burgundy header and
            // the second huge title plate. A single small round realm crest,
            // compact counters and a free-standing Breach mark remain.
            if(portrait)
            {
                // The owner's reference is a lightweight TOP band, not
                // two tall rectangular headers. Compact at 900px, but
                // preserve comfortable actual phone lettering at 390px.
                bool smallPhone=pixelWidth<600;
                float identityHeight=smallPhone?58f:48f;
                float rightSpace=w-(margin+182+9+margin);
                // Three approved stone counters occupy predictable slots.
                // Right-align only on the narrow phone. Hiding unbuilt food
                // cannot push the two existing counters 100 pixels away from
                // their original positions on the owner's 864px reference.
                // Preserve the correctly centred badge; widen its capsule so
                // the amount has real space before the pointed right cap.
                float chip=smallPhone
                    ?(visibleResources==2
                        ?Mathf.Min(94f,Mathf.Max(72f,(rightSpace-4f)/2f))
                        :Mathf.Min(70f,Mathf.Max(58f,(rightSpace-8f)/3f)))
                    :82f;
                float chipGap=smallPhone?4f:12f;
                float resourcesWidth=visibleResources*chip+
                    chipGap*(visibleResources-1);
                float chipHeight=smallPhone?38f:28f;
                float symbolSize=smallPhone?23f:19f;
                float resourceLeft=smallPhone
                    ?w-margin-resourcesWidth
                    :Mathf.Min(w-margin-resourcesWidth,w*.52f);
                coronaHeader.Layout(
                    new UnityEngine.Rect(margin,smallPhone?11f:14f,182f,identityHeight),
                    new UnityEngine.Rect(resourceLeft,smallPhone?18f:17f,resourcesWidth,chipHeight),
                    chip,chipHeight,chipGap,visibleResources,smallPhone?14:12,
                    smallPhone?13:11,smallPhone?14:12,symbolSize);

                // Single carved plate taken from the owner's approved 864x1536
                // original: the castle insignia is PAINTED IN that one plate.
                // Keep live chapter, objective and progress editable on top.
                // The owner's carved quest plaque is wide and shallow. The
                // original 78u height made the illustration look like a poster.
                float missionWidth=Mathf.Min(smallPhone?225f:184f,
                    w*(smallPhone?.52f:.40f));
                float missionTop=smallPhone?80f:82f;
                float missionHeight=smallPhone?88f:68f;
                // The NEW independently illustrated mission asset has an
                // alpha-trimmed painted silhouette, unlike the older cropped
                // reference with 12u transparent padding. Align its true
                // pixels with the 13u profile inset; never clip the bevel.
                At(objective,margin,missionTop,missionWidth,
                    fullObjective?112f:missionHeight);
                // A genuine 390x844 phone showed 12*.91=10.92px, below
                // the minimum readable physical text. Use a 13u authored
                // serif chapter and reclaim a little space right of the
                // badge without overlaying the real emblem or metal contour.
                // On 900x1600 source art the live 12pt caption is 133.5u
                // across but the old 130u rect wrapped into TWO lines.
                // Shift ink 5u right of the same badge contour; 136u
                // now fits ONE true source-faithful line at both phone sizes.
                // Real Unity 900x1600 proves the old 14u row painted a
                // visible heading but failed the 15u native legibility guard.
                // Move the same live text 1u UP and make the row 1u taller,
                // preserving a full 2u gap to the actual objective at y21u.
                At(chapterName.rectTransform,smallPhone?54f:36f,
                    smallPhone?18f:13f,missionWidth-(smallPhone?64f:44f),
                    smallPhone?17f:15f);
                // Preserve three independent readable rows INSIDE the real
                // engraved plate. The former 15u progress row ended 1u
                // above the plate bottom on 900x1600, failing real GPU QA.
                // Genuine Unity screenshot 8a8bd8 (900x1600 and 390x844)
                // proved the live 0/1 fraction was below the painted lower
                // gold rim, while the preceding task row had extra line
                // spacing. Move ONLY live ink upward, with 2u minimum row
                // separation; keep the genuine 2K source and active button.
                At(chapterObjective.rectTransform,smallPhone?54f:36f,
                    smallPhone?37f:27f,missionWidth-(smallPhone?64f:44f),
                    fullObjective?51f:(smallPhone?12f:15f));
                At(chapterProgress.rectTransform,smallPhone?54f:36f,
                    fullObjective?87f:(smallPhone?51f:43f),
                    missionWidth-(smallPhone?64f:44f),smallPhone?18f:14f);
                chapterName.fontSize=smallPhone?13:10;
                chapterName.resizeTextForBestFit=true;
                chapterName.resizeTextMinSize=smallPhone?13:10;
                chapterName.resizeTextMaxSize=smallPhone?13:10;
                chapterObjective.fontSize=smallPhone?14:11;
                chapterObjective.resizeTextForBestFit=true;
                chapterObjective.resizeTextMinSize=smallPhone?12:11;
                chapterObjective.resizeTextMaxSize=smallPhone?14:11;
                chapterProgress.fontSize=smallPhone?14:11;

                // Secondary seals are disabled on this first screen:
                // keep their carved artwork discreet rather than occupying
                // three large touch footprints over the playable terrain.
                // One introduced-mail seal near the mission (not an extra
                // row of stacked lower buttons). Chapter-I remains untouched
                // until the real first delivery creates its event ledger.
                At(utilityRail,margin,missionTop+missionHeight+16f,44f,49f);
                for(int i=0;i<utilityRail.childCount;i++)
                {
                    var utility=(RectTransform)utilityRail.GetChild(i);
                    utility.gameObject.SetActive(false);
                    At(utility,0,i*45f,37,37);
                }

                // Full owner-reference medallions; retain a restrained bronze
                // link rather than a second dark bottom toolbar.
                // Small independent gold medallions, reference pitch 107px
                // and footer y1493 on 900x1600; keep full invisible hitbox.
                // The original approved sprites stay untouched. On a narrow
                // phone, the painted medal was ~31px despite a ~47px tap
                // area. Expand the actual visible artwork, not its style.
                // Native 42865155787 measured 35.29px painted REINO
                // at 844x390 despite 52 source geometry checks passing.
                // Preserve owner-approved artwork, increase its real mesh
                // footprint and keep the complete row within the safe area.
                // Owner review: footer must remain visibly present in a full-screen mobile capture.
                // Larger original medallions, safe-area clearance and all five slots still fit.
                float navSize=75f,navGap=6f;
                float navWidth=visibleNav*navSize+Mathf.Max(0,visibleNav-1)*navGap;
                float navTop=h-(smallPhone?130f:111f);
                At(buttonRow,(w-navWidth)*.5f,navTop,navWidth,
                    84f);
                int navColumn=0;
                for(int i=0;i<5;i++)
                {
                    bool visible=(navigationMask & (1<<i))!=0;
                    navButtons[i].gameObject.SetActive(visible);
                    if(visible)
                    {
                        At((RectTransform)navButtons[i].transform,
                            navColumn++*(navSize+navGap),3,navSize,navSize);
                    }
                }

                // Approved portrait reference places the card across
                // roughly one third of the screen rather than nearly half.
                // Separate, fully readable live text fits in the compact
                // vertical stack; it is never flattened into one bitmap.
                // Match the approved 864×1536 premium reference: the card
                // occupies roughly one third of width and leaves more
                // unblocked river and city. Internal live text is rearranged
                // instead of baking it into an image.
                // Source-faithful owner cartouche: less dead header height,
                // more world visible and one sculpted material, not stacked cards.
                // At 900x1600 Unity the old card was 299px wide and
                // anchored 23px from the right edge; owner's approved card
                // is ~276px wide and set ~69px in. Shift the WHOLE real
                // panel once, do not build a second decorative panel.
                // Phones retain their 44px targets and own safe-area inset.
                float pw=smallPhone?Mathf.Min(171f,w*.42f):158f;
                // Exact real Unity 5b57bb0 390x844 failed: 65u photo forced
                // y=0.13..0.84 but genuine masonry occupied y=0.12..0.85.
                // In the original one-panel composition add 17u ONLY to the
                // portrait well up to the real painted rule, and overall card; move later live rows
                // with it. This gives the native 512x320 mesh an aspect-safe
                // 82u aperture instead of silently cropping turrets/stairs.
                // Later Bastions carry a full bilingual progression description. Reserve
                // its measured line height inside the SAME Corona panel; the original
                // image and portrait well stay unchanged, as do the live commands.
                float descriptionExtra=longBastion?(smallPhone?54f:26f):0f;
                float ph=297f+descriptionExtra;
                float cardRightInset=smallPhone?margin:39f;
                float left=w-cardRightInset-pw;
                // Genuine 900x1600 reference comparison at SHA 138416cf:
                // approved 864x1536 card sits about 65-75 physical pixels
                // LOWER than the Unity panel. Shift the ONE already live
                // context panel +40 authored units (~70px at 900-wide);
                // do not change its material or overlay a second card.
                // Small phones retain their separately verified safe layout.
                float top=navTop-ph-(smallPhone?34f:32f);
                At(panel,left,top,pw,ph);
                // Unity 6000.3 GPU proof 42824817856: the original
                // 49u second line wrapped NIVEL I into 29.7u of glyphs
                // while its 17u masked rect hid the actual level numeral.
                // The approved crest ends at x45; the 50u close button
                // starts x103. Both true text rows can safely occupy the
                // intervening 57u, with a 1u hard separation from close.
                // Keep both captions fully live, no painted placeholder.
                At(buildingName.rectTransform,45,21,pw-104,21);
                At(buildingLevel.rectTransform,45,43,pw-104,17);
                At(((RectTransform)closeButton.transform),pw-55,14,50,50);
                // Source-measured new card: illustration well ends at 129.7u,
                // description below it; one painted divider at 160.8u.
                // Never include live description inside the portrait frame.
                // The real source-painted border is at ~137u in this 297u
                // panel: finish the live portrait at y=135, BEFORE its gold rim.
                // Increasing the photo well would cover actual artwork.
                At(portraitFrame,15,61,pw-30,74);
                // The full live description remains below the portrait and well
                // above the existing gilded cost divider.
                At(buildingFunction.rectTransform,13,146,pw-26,22+descriptionExtra);
                descriptionDivider.gameObject.SetActive(false);
                At(costHeader.rectTransform,13,174+descriptionExtra,pw-26,17);
                At(buildingCosts.rectTransform,13,194+descriptionExtra,pw-26,20);
                At(costIcons[0].rectTransform,14,194+descriptionExtra,19,19);
                At(costQuantities[0].rectTransform,39,194+descriptionExtra,42,20);
                At(costIcons[1].rectTransform,89,194+descriptionExtra,19,19);
                // Unity native 42835121287 proved that the canonical 300
                // stone cost wrapped to 40u in its 33u-wide slot; the
                // screenshot falsely appeared to cost only 30. Never hide
                // or truncate a real price. Use the remaining true 43u
                // before the card's bronze rim, not a painted overlay.
                At(costQuantities[1].rectTransform,114,194+descriptionExtra,pw-119,20);
                costQuantities[0].fontSize=14;
                costQuantities[1].fontSize=14;
                At(buildingState.rectTransform,16,220+descriptionExtra,pw-32,17);
                // The full live Spanish action is 95px wide at 12pt: retain a
                // 32.5% hammer well AND widen the actual painted action, rather
                // than shrinking the gameplay text below legibility.
                At(((RectTransform)actionButton.transform),6,ph-53,pw-12,50);
                // Readable physical text survives the .91 scale of 390px
                // devices while the larger 900px design stays lightweight.
                buildingNameMaxFont=15;
                buildingNameMinFont=smallPhone?14:12;
                buildingName.fontSize=buildingNameMaxFont;
                buildingLevel.fontSize=smallPhone?13:11;
                buildingFunction.fontSize=smallPhone?14:11;
                buildingCosts.fontSize=smallPhone?14:12;
                buildingState.fontSize=smallPhone?14:12;
                costHeader.fontSize=smallPhone?13:10;
                actionLabel.fontSize=smallPhone?16:13;

                At(feedbackPlate,margin,h-160,Mathf.Max(120,left-margin-15),36);
                Fill(feedback.rectTransform,6);
                feedback.fontSize=13;
            }
            else
            {
                float chip=visibleResources==2
                    ?Mathf.Min(124f,Mathf.Max(94f,(w*.28f-7f)/2f))
                    :Mathf.Min(100f,Mathf.Max(82f,(w*.28f-12f)/3f));
                float resourcesWidth=visibleResources*chip+7f*(visibleResources-1);
                bool tallLandscape=h>=530f;
                coronaHeader.Layout(new UnityEngine.Rect(margin,11f,234f,66f),
                    new UnityEngine.Rect(w-margin-resourcesWidth,16f,resourcesWidth,43f),
                    chip,41f,7f,visibleResources,tallLandscape?15:14,tallLandscape?12:14,16,23f,
                    true);
                // On the real 844x390 Unity capture, the previous 61+19
                // progress position left only 2.6 physical pixels above
                // the bottom bevel. Keep true text visibly inside the stone.
                // The actual 1600x900 Unity first native screenshot showed
                // title and objective fraction too near the source-metal rim.
                // Shift live ink INSIDE the same authentic complete illustration.
                At(objective,margin,100,256,fullObjective?122:106);
                At(chapterName.rectTransform,66,20,180,18);
                // Native 844x390 measured only 2.6px between the real
                // progress ink and the lower gold contour. Reserve at least
                // 9px; no second panel, no hidden fake fraction or font shrink.
                // Native 844x390 (run 42865155787) shows 0/1 visibly
                // touching the bottom carved rim. Move BOTH live rows up
                // in the SAME approved plate; preserve title and text data.
                At(chapterObjective.rectTransform,66,42,176,fullObjective?50:19);
                At(chapterProgress.rectTransform,66,fullObjective?93:65,176,18);
                // The collapsed first objective fits the shallow original tablet.
                // Keep its entire live text and the world-label projection clear.
                if(!tallLandscape && !fullObjective && (snapshot==null || snapshot.BastionLevel==1))
                {
                    At(objective,margin,82f,200f,80f);
                    // Native 844x390: 152u wraps the unchanged 14u title
                    // into 32.6u of ink. Give it the full safe inner row,
                    // without changing the plate, raycast or neighbouring rows.
                    At(chapterName.rectTransform,16f,8f,168f,20f);
                    At(chapterObjective.rectTransform,24f,30f,152f,20f);
                    At(chapterProgress.rectTransform,24f,53f,152f,18f);
                }
                // 844x390 actual native pixels: 13 at scale .86 gives only
                // 11.18px. Enlarge the live caption rather than weaken QA.
                chapterName.fontSize=14;
                // Portrait Reflow leaves BestFit max 13 in the same Canvas.
                // Force the ACTUAL painted 14pt on short landscape, not only
                // its misleading public fontSize property.
                chapterName.resizeTextMinSize=14;
                chapterName.resizeTextMaxSize=14;
                chapterObjective.fontSize=15;
                // Reset the portrait best-fit limits when rotating the same Canvas.
                chapterObjective.resizeTextMinSize=14;
                chapterObjective.resizeTextMaxSize=15;
                chapterProgress.fontSize=14;

                // Landscape quest ends at y~206; the separate small mail
                // seal sits below, clear of the centered bottom medallions.
                At(utilityRail,margin,219f,44f,49f);
                for(int i=0;i<utilityRail.childCount;i++)
                {
                    var utility=(RectTransform)utilityRail.GetChild(i);
                    utility.gameObject.SetActive(false);
                    At(utility,0,i*44f,37,37);
                }

                // The landscape phone also needs visible medals, while 1600x900
                // keeps the approved desktop pitch and silhouettes.
                bool compactLandscape=h<530f;
                float navSize=compactLandscape?75f:55f,
                    navGap=compactLandscape?10f:15f;
                float navWidth=visibleNav*navSize+Mathf.Max(0,visibleNav-1)*navGap;
                float navTop=h-(compactLandscape?88f:78f);
                At(buttonRow,(w-navWidth)*.5f,navTop,navWidth,
                    compactLandscape?85f:69f);
                int navColumn=0;
                for(int i=0;i<5;i++)
                {
                    bool visible=(navigationMask & (1<<i))!=0;
                    navButtons[i].gameObject.SetActive(visible);
                    if(visible)
                    {
                        At((RectTransform)navButtons[i].transform,
                            navColumn++*(navSize+navGap),3,navSize,navSize);
                    }
                }

                // Short landscape currently compresses the genuine 3-line
                // Bastion description into an 86u column beside the 3D
                // miniature. Add only 24u on short screens: this preserves
                // over 75% of the actual playable city while giving the
                // narrative, full authentic action and resources room.
                // Compact landscape has no vertical space below the panel.
                // Only the three long Bastion cards gain 24u of text-column width.
                bool compactFirst=compactLandscape && firstBastion;
                float pw=compactFirst?208f:h<530f?(longBastion?258f:234f):220f;
                float ph=compactFirst?232f:Mathf.Min(330,h-174f);
                float top=h<530f?75f:118f;
                At(panel,w-margin-pw,top,pw,ph);
                At(buildingName.rectTransform,60,h<530f?12f:22f,pw-121,h<530f?27f:22f);
                At(buildingLevel.rectTransform,60,h<530f?40f:45f,pw-121,21);
                At(((RectTransform)closeButton.transform),pw-57,3,52,52);
                buildingNameMaxFont=18;
                buildingNameMinFont=16;
                buildingName.fontSize=buildingNameMaxFont;
                buildingLevel.fontSize=15;
                if(compactFirst)
                {
                    // Measured on the real 844x390 capture: remove unused
                    // vertical space in the first Bastion's short description,
                    // retaining the same live image, costs, state and controls.
                    At(buildingName.rectTransform,24f,8f,pw-85f,22f);
                    At(buildingLevel.rectTransform,24f,31f,pw-85f,19f);
                    At(portraitFrame,12f,53f,84f,62f);
                    At(buildingFunction.rectTransform,102f,54f,pw-114f,60f);
                    descriptionDivider.gameObject.SetActive(false);
                    At(costHeader.rectTransform,12f,116f,pw-24f,18f);
                    At(buildingCosts.rectTransform,12f,135f,pw-24f,23f);
                    At(costIcons[0].rectTransform,14f,135f,24f,24f);
                    At(costQuantities[0].rectTransform,42f,135f,46f,24f);
                    At(costIcons[1].rectTransform,99f,135f,24f,24f);
                    At(costQuantities[1].rectTransform,127f,135f,pw-139f,24f);
                    At(buildingState.rectTransform,12f,160f,pw-24f,18f);
                    At(((RectTransform)actionButton.transform),12f,ph-53f,pw-24f,53f);
                    buildingFunction.fontSize=14;
                    buildingCosts.fontSize=14;
                    buildingState.fontSize=14;
                    costHeader.fontSize=14;
                    actionLabel.fontSize=15;
                }
                else if(ph<305)
                {
                    // Tight landscape phones: separate image and text columns
                    // followed by an independent full-width action row.
                    At(portraitFrame,12,60,95,83);
                    At(buildingFunction.rectTransform,114,62,pw-124,76);
                    descriptionDivider.gameObject.SetActive(false);
                    At(costHeader.rectTransform,12,141,pw-24,20);
                    At(buildingCosts.rectTransform,12,166,pw-24,24);
                    At(costIcons[0].rectTransform,14,165,26,26);
                    At(costQuantities[0].rectTransform,43,165,52,26);
                    At(costIcons[1].rectTransform,112,165,26,26);
                    At(costQuantities[1].rectTransform,140,165,pw-151,26);
                    At(buildingState.rectTransform,12,197,pw-24,20);
                    At(((RectTransform)actionButton.transform),12,ph-56,pw-24,53);
                    buildingFunction.fontSize=14;
                    buildingCosts.fontSize=14;
                    buildingState.fontSize=14;
                    // Native 844x390 screenshot exposed an 11.18px
                    // COSTE DE LA MEJORA caption at 13*.86. Keep readable
                    // type in the *real* small-landscape viewport.
                    costHeader.fontSize=14;
                    actionLabel.fontSize=15;
                }
                else
                {
                    // Real 1600x900 screenshot had an oversized dark void
                    // between the portrait and resource costs. Compact this
                    // as an intentional illustrated information hierarchy.
                    At(portraitFrame,12,61,pw-24,93);
                    At(buildingFunction.rectTransform,13,157,pw-26,longBastion?44f:40f);
                    // The complete source card already paints its gold rule.
                    descriptionDivider.gameObject.SetActive(false);
                    At(descriptionDivider,14,197,pw-28,9);
                    At(costHeader.rectTransform,13,204,pw-26,19);
                    costHeader.fontSize=14;
                    At(buildingCosts.rectTransform,13,227,pw-26,30);
                    At(costIcons[0].rectTransform,17,227,30,30);
                    At(costQuantities[0].rectTransform,52,227,53,30);
                    At(costIcons[1].rectTransform,121,227,30,30);
                    At(costQuantities[1].rectTransform,153,227,pw-162,30);
                    At(buildingState.rectTransform,13,261,pw-26,19);
                    At(((RectTransform)actionButton.transform),12,ph-48,pw-24,45);
                    // Keep the entire canonical description inside its existing desktop
                    // card without increasing the selected-panel coverage.
                    buildingFunction.fontSize=longBastion?12:15;
                    buildingCosts.fontSize=15;
                    buildingState.fontSize=14;
                    actionLabel.fontSize=16;
                }
                At(feedbackPlate,margin,h-124,
                    Mathf.Max(120,w-pw-3*margin),35);
                Fill(feedback.rectTransform,6);
                feedback.fontSize=14;
            }

            // Later objectives such as the Bastion V stone reserve wrap onto
            // two lines on a phone. Keep their live progress in a separate row
            // within the existing painted tablet and its existing hit rectangle.
            lastLaterChapter=snapshot!=null && snapshot.BastionLevel>1;
            laterLandscapeChapterInk=lastLaterChapter&&!portrait;
            if(lastLaterChapter && chapterObjective && chapterProgress)
            {
                bool narrowPortrait=portrait && pixelWidth<600;
                float inset=portrait?(narrowPortrait?20f:15f):25f;
                float width=objective.rect.width-2f*inset;
                float headingTop=portrait?(narrowPortrait?11f:7f):15f;
                float bodyTop=portrait?(narrowPortrait?28f:21f):37f;
                float progressTop=objective.rect.height-(portrait?(narrowPortrait?24f:18f):31f);
                At(chapterName.rectTransform,inset,headingTop,width,portrait?(narrowPortrait?17f:15f):18f);
                At(chapterObjective.rectTransform,inset,bodyTop,width,progressTop-bodyTop-2f);
                At(chapterProgress.rectTransform,inset,progressTop,width,portrait?(narrowPortrait?18f:14f):18f);
                if(laterLandscapeChapterInk) LayoutLaterLandscapeChapterInk();
            }

            // BestFit limits set during construction otherwise override each
            // layout's fontSize, and survive orientation changes. Use the
            // measured fixed size for this short inscription in every layout.
            costHeader.resizeTextForBestFit=false;
            FitBuildingName();

            // Fit the live caption inside the original Corona action plate.
            if(actionLabel && actionButton)
            {
                var plate=(RectTransform)actionButton.transform;
                var illustration=(RectTransform)actionPlate.transform;
                float artAspect=actionPlate.sprite
                    ?actionPlate.sprite.rect.width/
                        Mathf.Max(1f,actionPlate.sprite.rect.height)
                    :246f/60f;
                float paintedHeight=Mathf.Min(plate.rect.height-4f,
                    plate.rect.width/Mathf.Max(1f,artAspect));
                float paintedWidth=paintedHeight*artAspect;
                float paintedLeft=(plate.rect.width-paintedWidth)*.5f;
                float paintedTop=(plate.rect.height-paintedHeight)*.5f;
                At(illustration,paintedLeft,paintedTop,paintedWidth,paintedHeight);
                float captionLeft=paintedLeft+paintedWidth*.10f;
                float captionRight=paintedLeft+paintedWidth*.90f;
                // The exact donor face is very wide and shallow. Keep the
                // entire live caption inside that face, with usable vertical
                // room instead of an artificial minimum that crosses its rim.
                At(actionLabel.rectTransform,captionLeft,
                    paintedTop+1.5f,
                    Mathf.Max(1f,captionRight-captionLeft),
                    Mathf.Max(1f,paintedHeight-3f));
            }

            if(closePainted && closeButton)
            {
                var full=(RectTransform)closeButton.transform;
                float disk=Mathf.Min(30f,full.rect.width-16f);
                At(closePainted,(full.rect.width-disk)*.5f,
                    (full.rect.height-disk)*.5f,disk,disk);
                if(closeGlyph)
                {
                    closeGlyph.rectTransform.ForceUpdateRectTransforms();
                    FitLiveCaption(closeGlyph,24,14);
                }
            }

            // The viewport matches the single illustration well painted into
            // the new panel. Do not letterbox it into a second smaller box.
            // CropPortraitToTrueGeometry preserves the model's proportions.
            if(portraitView && portraitFrame)
                Fill(portraitView.rectTransform,2f);
            lastPortrait=portrait;
            lastLongBastionDescription=longBastion;
            lastCompactFirstBastion=firstBastion;
            lastNavigationMask=navigationMask;
            lastResourceCount=visibleResources;
            UpdateMailSeal();
            Canvas.ForceUpdateCanvases();
            CropPortraitToTrueGeometry();
        }

        // The real 3D building occupies only a portion of its isolated
        // RenderTexture. Fit its documented model silhouette into the
        // available viewport instead of photographing a tiny building
        // surrounded by vast empty stage. A padded equal-aspect UV crop
        // preserves authentic stone proportions and NEVER changes the
        // playable city's meshes or main camera.
        void CropPortraitToTrueGeometry()
        {
            if(!portraitView || !portraitView.texture || !buildingPortrait)return;
            if(destinationPainting)
            {
                var aperture=portraitFrame.rect;
                float scale=Mathf.Min((aperture.width-4f)/destinationPainting.width,
                    (aperture.height-4f)/destinationPainting.height);
                if(scale<=0f)return;
                float w=destinationPainting.width*scale, h=destinationPainting.height*scale;
                At(portraitView.rectTransform,(aperture.width-w)*.5f,(aperture.height-h)*.5f,w,h);
                portraitView.uvRect=new Rect(0f,0f,1f,1f);
                return;
            }
            var bounds=buildingPortrait.LastGeometryUvBounds;
            if(bounds.width<.02f || bounds.height<.02f)return;
            var shown=portraitView.rectTransform.rect;
            if(shown.width<5f || shown.height<5f)return;
            float textureRatio=portraitView.texture.width/
                (float)portraitView.texture.height;
            float uvRatio=(shown.width/shown.height)/textureRatio;
            uvRatio=Mathf.Clamp(uvRatio,.45f,2.8f);
            // A tighter but strictly positive transparent gutter preserves the
            // entire renderer silhouette while enlarging the actual Bastion
            // within the painted gold rim. No texture stretching or masking.
            float wantedWidth=bounds.width+.045f;
            float wantedHeight=bounds.height+.045f;
            float cropHeight=Mathf.Max(wantedHeight,wantedWidth/uvRatio);
            float cropWidth=cropHeight*uvRatio;
            if(cropWidth>1f)
            {
                cropWidth=1f;
                cropHeight=cropWidth/uvRatio;
            }
            if(cropHeight>1f)
            {
                cropHeight=1f;
                cropWidth=Mathf.Min(1f,cropHeight*uvRatio);
            }
            var center=bounds.center;
            float x=Mathf.Clamp(center.x-cropWidth*.5f,0f,1f-cropWidth);
            float y=Mathf.Clamp(center.y-cropHeight*.5f,0f,1f-cropHeight);
            portraitView.uvRect=new Rect(x,y,cropWidth,cropHeight);
        }

        // Measure the actual uGUI font in both dimensions. Preferred width
        // alone can fit while the glyph line is vertically truncated to zero.
        static bool FitLiveCaption(Text label,int maxSize,int minSize)
        {
            label.resizeTextForBestFit=false;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
            label.verticalOverflow=VerticalWrapMode.Truncate;
            var bounds=label.rectTransform.rect;
            float legalWidth=Mathf.Max(1f,bounds.width-2.5f);
            float legalHeight=Mathf.Max(1f,bounds.height-2f);
            for(int size=maxSize;size>=minSize;size--)
            {
                label.fontSize=size;
                if(label.preferredWidth<=legalWidth &&
                   label.preferredHeight<=legalHeight)return true;
            }
            return false;
        }

        // Keep the existing objective plate/hit area. The variable later-chapter
        // title can occupy two lines at the already approved 14u landscape size.
        // Measure the real font and only borrow spare interior height from the
        // three rows; do not lower the font floor or change the narrative string.
        void LayoutLaterLandscapeChapterInk()
        {
            if(!laterLandscapeChapterInk || !chapterName || !chapterObjective || !chapterProgress) return;
            float width=objective.rect.width-50f;
            if(width<=0f)return;
            chapterName.resizeTextForBestFit=false;
            chapterName.fontSize=14;
            chapterName.rectTransform.ForceUpdateRectTransforms();
            chapterObjective.rectTransform.ForceUpdateRectTransforms();
            float titleH=Mathf.Max(18f,Mathf.Ceil(chapterName.preferredHeight+2f));
            float titleTop=15f,bodyTop=37f,progressTop=objective.rect.height-31f;
            if(titleH>18f)
            {
                titleTop=8f;
                bodyTop=titleTop+titleH+2f;
                float bodyNeed=Mathf.Max(19f,Mathf.Ceil(chapterObjective.preferredHeight+2f));
                float latestProgress=objective.rect.height-24f;
                // Keep all three existing rows and leave the lower bevel clear.
                // If actual text still exceeds the available plate, the native
                // readability gate must reject it; do not conceal it by shrinking.
                progressTop=Mathf.Min(latestProgress,Mathf.Max(progressTop,bodyTop+bodyNeed+2f));
                if(bodyTop+2f>progressTop)
                {
                    titleTop=15f;titleH=18f;bodyTop=37f;
                    progressTop=objective.rect.height-31f;
                }
            }
            At(chapterName.rectTransform,25f,titleTop,width,titleH);
            At(chapterObjective.rectTransform,25f,bodyTop,width,progressTop-bodyTop-2f);
            At(chapterProgress.rectTransform,25f,progressTop,width,18f);
        }

        public void RenderNow()
        {
            if(!created||!host)return;
            try
            {
                snapshot=host.Read(selected,host.English);
                // Re-layout only at a genuine unlock boundary. Do not leave a
                // grey ghost medallion or empty food capsule on the first screen.
                if(lastNavigationMask!=NavigationMask() || lastLaterChapter!=(snapshot.BastionLevel>1) ||
                   lastResourceCount!=(snapshot.ShowFood?3:2) ||
                   lastLongBastionDescription!=LongBastionDescription() ||
                   lastCompactFirstBastion!=CompactFirstBastionCard())
                    Reflow(lastWidth>0?lastWidth:Screen.width,
                           lastHeight>0?lastHeight:Screen.height);
                var playerState=host.City.Gateway.Snapshot();
                var realName=playerState.PlayerName;
                identityName.text=string.IsNullOrWhiteSpace(realName)?"VALORIA":realName;
                identityPower.text="PODER  "+RoyalFormatting.Amount(snapshot.Power);
                // The ornate objective tablet already bears the Breach seal.
                // A 20-character subtitle broke into two lines on real
                // 390px phones with Libre Baskerville; use true chapter only.
                // Chapter I's story identity is the Breach. Display its
                // compact subtitle without falsely altering the real chapter
                // number, objective or progress supplied by the game gateway.
                // Later bastions retain their real chapter string unchanged.
                var realChapter=snapshot.Chapter??"";
                bool chapterOne=host.City.Gateway.Snapshot().BastionLevel==1;
                string chapterInk=chapterOne && realChapter.Length>0
                    ? realChapter.ToUpperInvariant()+" / "+(host.English?"THE BREACH":"LA BRECHA")
                    : realChapter;
                bool chapterInkChanged=chapterName.text!=chapterInk ||
                    chapterObjective.text!=snapshot.Objective ||
                    chapterProgress.text!=snapshot.ObjectiveProgress;
                chapterName.text=chapterInk;
                // The approved first-chapter lettering fits the authored
                // bronze well at its fixed source-measured size. Unity 6000.3
                // BestFit silently painted font 12 in 844x390 despite nominal
                // size 14 and min/max 14. Do not use BestFit on Chapter I;
                // later variable chapter names may still fit dynamically.
                chapterName.resizeTextForBestFit=!chapterOne&&!laterLandscapeChapterInk;
                chapterObjective.text=snapshot.Objective;
                chapterProgress.text=snapshot.ObjectiveProgress;
                if(chapterInkChanged && laterLandscapeChapterInk) LayoutLaterLandscapeChapterInk();
                resourceAmounts[0].text=RoyalFormatting.Amount(snapshot.Wood);
                resourceAmounts[1].text=RoyalFormatting.Amount(snapshot.Stone);
                resourceAmounts[2].text=snapshot.ShowFood?RoyalFormatting.Amount(snapshot.Food):"—";
                if(resourceIllustrations[2])
                    resourceIllustrations[2].color=snapshot.ShowFood
                        ?Color.white:new Color(.5f,.48f,.45f,.70f);
                var b=snapshot.Building;
                bool show=b!=null&&!string.IsNullOrEmpty(selected);
                panel.gameObject.SetActive(show);
                if(show)
                {
                    buildingName.text=b.Name;
                    FitBuildingName();
                    buildingLevel.text=(host.English?"LEVEL ":"NIVEL ")+b.Level;
                    if(buildingPortrait)
                    {
                        if(host.InWorld && !worldPortraits)
                            worldPortraits=Resources.Load<ValoriaWorldPortraits>("World4X/ValoriaWorldPortraits");
                        var painting=host.InWorld && worldPortraits
                            ? worldPortraits.ForDestination(b.Id,playerState) : null;
                        if(destinationPainting && !painting)Fill(portraitView.rectTransform,2f);
                        destinationPainting=painting;
                        if(painting)
                        {
                            portraitView.texture=painting;
                            portraitView.enabled=true;
                        }
                        else buildingPortrait.Show(ActualBuildingModel(b.Id),host.PlayerCamera,
                            b.Id+"/"+b.Level);
                        CropPortraitToTrueGeometry();
                    }
                    buildingFunction.text=(b.Id=="bastion" && b.Level==1)
                        ? (host.English?"Valoria's government."
                            :"Gobierno de Valoria.")
                        : b.Function??"";
                    buildingCosts.text=string.IsNullOrWhiteSpace(b.Costs)
                        ?(host.English?"No cost":"Sin coste")
                        :CompactRealCosts(b.Costs);
                    // Real numbers from the canonical offer, with new isolated
                    // illustrated resource icons. No mock costs are embedded.
                    costHeader.gameObject.SetActive(!string.IsNullOrWhiteSpace(b.Costs));
                    var wood=Regex.Match(b.Costs??"",
                        @"(?:Madera|Wood)\s+([\d.,]+)",RegexOptions.IgnoreCase);
                    var stone=Regex.Match(b.Costs??"",
                        @"(?:Piedra|Stone)\s+([\d.,]+)",RegexOptions.IgnoreCase);
                    bool realPair=wood.Success && stone.Success &&
                        !Regex.IsMatch(b.Costs??"",
                            @"(?:Comida|Food)\s+[\d.,]+",RegexOptions.IgnoreCase);
                    buildingCosts.gameObject.SetActive(!realPair);
                    for(int i=0;i<2;i++)
                    {
                        costIcons[i].gameObject.SetActive(realPair);
                        costQuantities[i].gameObject.SetActive(realPair);
                    }
                    if(realPair)
                    {
                        costQuantities[0].text=wood.Groups[1].Value;
                        costQuantities[1].text=stone.Groups[1].Value;
                    }
                    buildingState.text=CompactRealState(b.State,b.Time);
                    bool can=b.Action!=null && b.Action.Enabled && !b.OperationActive;
                    actionButton.interactable=can;
                    // Preserve the premium copper CTA even when gameplay
                    // legitimately blocks it; state/action binder stays honest.
                    actionPlate.Type=BreachWatchPlate.PlateType.Action;
                    actionPlate.SetVerticesDirty();
                    // At real 390px widths a 21-character command runs into
                    // the gilded corners. Display a truthful short action
                    // name in this ONE compact context; the actual command,
                    // target, affordability and confirmation are unchanged.
                    // Real Unity review: the full long-action label ran beyond
                    // the carved CTA on a 1600x900 capture. The command and
                    // confirmation remain IDENTICAL; only its compact visual
                    // caption is compact enough for an honest single line at every viewport.
                    string actionCaption=b.Action==null
                        ?(host.English?"NO ACTION":"Sin acción")
                        :b.Action.Label;
                    if(b.Action!=null && b.Id=="bastion" && b.Level==1 &&
                       b.Action.Kind=="AdvanceBastion")
                    {
                        // Full title only where the ORIGINAL 246x60 picture
                        // has enough real horizontal room. Narrow landscape
                        // retains the authentic destination but avoids tiny
                        // text beyond the painted gilded edge.
                        // The true 2K forged-iron art has a shorter text well on landscape;
                        // use the exact same real Bastion II action with concise text.
                        bool fullUpgradeCaption=lastPortrait && lastWidth>=800;
                        actionCaption=host.English
                            ?(fullUpgradeCaption?"Upgrade to Bastion II":"Upgrade II")
                            :(fullUpgradeCaption?"Mejorar a Bastión II":"Mejorar a II");
                    }
                    actionLabel.text=actionCaption;
                    // Use the same live caption and command; if the full
                    // initial upgrade wording cannot fit, use its existing
                    // truthful compact equivalent, never a blank button.
                    if(!FitLiveCaption(actionLabel,lastPortrait?14:15,11) &&
                       b.Action!=null && b.Id=="bastion" && b.Level==1 &&
                       b.Action.Kind=="AdvanceBastion")
                    {
                        actionLabel.text=host.English?"Upgrade II":"Mejorar a II";
                        FitLiveCaption(actionLabel,lastPortrait?14:15,11);
                    }
                    actionLabel.color=can?TextIvory:new Color(.91f,.85f,.72f,1f);
                }
                int activeTab=host.InWorld?3:selectedTab;
                int visibleTabs=NavigationMask();
                for(int i=0;i<navButtons.Length;i++)
                {
                    navButtons[i].interactable=(visibleTabs & (1<<i))!=0;
                    navFaces[i].color=i==activeTab?new Color(1f,.97f,.87f):Color.white;
                }
                UpdateFirstBuildGuide(playerState);
                UpdateMailSeal();
                if(resourceBagBridge)resourceBagBridge.Synchronize();
            }
            catch(Exception e)
            {
                SetFeedback("Error en datos reales: "+e.GetType().Name);
                Debug.LogException(e);throw;
            }
        }
        void UpdateFirstBuildGuide(Eldoria.Domain.PlayerState state)
        {
            RectTransform target=null;
            if(productionPresentation && state.BastionLevel==1 && state.SawmillLevel==0 &&
               !string.IsNullOrEmpty(state.PlayerName) && string.IsNullOrEmpty(state.BuildingTaskId) &&
               !host.InWorld && !host.Hud.NarrativeOpen &&
               !(host.Hud.Modal && host.Hud.Modal.gameObject.activeSelf))
            {
                if(selected=="sawmill" && actionButton.interactable) target=(RectTransform)actionButton.transform;
                else if(string.IsNullOrEmpty(selected))
                {
                    if(!firstBuildParcel) firstBuildParcel=transform.Find("World and construction labels/Guidance sawmill") as RectTransform;
                    if(firstBuildParcel && firstBuildParcel.gameObject.activeInHierarchy) target=firstBuildParcel;
                }
            }
            if(!target)
            {
                if(firstBuildGuide) firstBuildGuide.gameObject.SetActive(false);
                return;
            }
            if(!firstBuildGuide)
            {
                firstBuildGuide=Rect("Guía de la primera obra",target);
                var hand=firstBuildGuide.gameObject.AddComponent<Image>();
                hand.sprite=Resources.Load<Sprite>("ValoriaModular25D/UI/CoronaBrecha/guante_guia");
                if(!hand.sprite)throw new InvalidOperationException("Missing first construction guide artwork");
                hand.preserveAspect=true;
                hand.raycastTarget=false;
                firstBuildGuide.pivot=new Vector2(.21f,.86f);
                firstBuildGuide.sizeDelta=new Vector2(74f,74f);
                var edge=hand.gameObject.AddComponent<Shadow>();
                edge.effectColor=new Color(.085f,.06f,.055f,.9f);
                edge.effectDistance=new Vector2(1.7f,-2.1f);
            }
            if(firstBuildGuide.parent!=target) firstBuildGuide.SetParent(target,false);
            bool parcel=target==firstBuildParcel;
            Vector2 westTip=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                target.TransformPoint(new Vector2(target.rect.xMin+target.rect.width*.24f,target.rect.yMax)));
            bool fromWest=parcel && westTip.x-Screen.safeArea.xMin>=firstBuildGuide.rect.width*canvas.scaleFactor;
            firstBuildGuide.anchorMin=firstBuildGuide.anchorMax=parcel?new Vector2(fromWest?.24f:.76f,.86f):new Vector2(.68f,.18f);
            firstBuildGuide.localScale=new Vector3(fromWest?-1f:1f,1f,1f);
            firstBuildGuide.localRotation=parcel?Quaternion.Euler(0f,0f,fromWest?-85f:85f):Quaternion.identity;
            firstBuildGuide.gameObject.SetActive(true);
        }
        void FitBuildingName()
        {
            // The first-screen Bastion fits at 15pt, but Aserradero measures
            // 65.9u in the same font against a 54u portrait well. Measure the
            // actual live title; retain the full name and readable lower bound.
            // Reset from the layout maximum on every selection so a long name
            // cannot leave subsequent short names permanently undersized.
            buildingName.resizeTextForBestFit=false;
            float available=Mathf.Max(1f,buildingName.rectTransform.rect.width);
            for(int size=buildingNameMaxFont;size>=buildingNameMinFont;size--)
            {
                buildingName.fontSize=size;
                if(buildingName.preferredWidth<=available)break;
            }
        }

        static string CompactRealState(string state,string time)
        {
            // Preserve the real operation and timer; strip only duplicated
            // prose, not amounts or progress. This is essential on phone HUDs.
            state=state??"";
            time=time??"";
            foreach(var prefix in new[]{"Duración · ","Duration · ","Tiempo restante · ",
                "Time remaining · ","Duración: ","Duration: "})
                if(time.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                {time=time.Substring(prefix.Length);break;}
            return time.Length==0?state:state+" · "+time;
        }
        static string CompactRealCosts(string source)
        {
            // Keep exact authoritative amounts and names. Remove only the
            // redundant newline header so a phone panel cannot silently crop
            // a second row of real costs.
            if(string.IsNullOrEmpty(source))return source;
            if(source.StartsWith("Coste de la acción\n",StringComparison.Ordinal))
                return source.Substring("Coste de la acción\n".Length);
            if(source.StartsWith("Action cost\n",StringComparison.Ordinal))
                return source.Substring("Action cost\n".Length);
            if(source.StartsWith("Coste pagado\n",StringComparison.Ordinal))
                return "Pagado · "+source.Substring("Coste pagado\n".Length);
            if(source.StartsWith("Cost paid\n",StringComparison.Ordinal))
                return "Paid · "+source.Substring("Cost paid\n".Length);
            return source;
        }

        // Models from the real playable city, never a mocked building artwork
        // or a reused RoyalGold miniature/prefab.
        bool BlocksNativePointer(Vector2 position)
        {
            var eventSystem=EventSystem.current;
            if(eventSystem && raycaster && raycaster.enabled && canvas && canvas.enabled)
            {
                pointerHits.Clear();
                raycaster.Raycast(new PointerEventData(eventSystem) { position=position },pointerHits);
                bool blocked=pointerHits.Count>0;
                pointerHits.Clear();
                if(blocked)return true;
            }
            return priorPointerBlocker!=null && priorPointerBlocker(position);
        }

        GameObject ActualBuildingModel(string id)
        {
            if(!host || !host.Hud) return null;
            var cityHud=host.Hud.GetComponent<Eldoria.UI.RoyalGold.V2.RoyalGoldV2Hud>();
            var model=cityHud ? cityHud.BuildingModelFor?.Invoke(id) : null;
            if(model && model.activeInHierarchy) return model;
            // Earlier granary and quarry tiers expose a prefab through the preview binding.
            // The cartouche renders the active painted instance at the selected site.
            if(id!="granary" && id!="stoneworks") return null;
            var site=host.FindTarget(id);
            var painted=site ? site.GetComponentInChildren<ValoriaPaintedBuilding>() : null;
            return painted ? painted.gameObject : null;
        }

        void OnDestroy()
        {
            if(resourceBagBridge)resourceBagBridge.Restore();
            if(host && host.Hud)host.Hud.SelectionChanged-=OnCanonicalSelection;
            foreach(var entry in originalCameraMasks)
                if(entry.Key && (entry.Value & (1<<5))==0)
                    entry.Key.cullingMask &= ~(1<<5);
            if(host && host.City && host.City.Presenter)
                host.City.Presenter.ExternalPointerBlocked=priorPointerBlocker;
            if(legacyCanvas)legacyCanvas.enabled=!productionPresentation && originalCanvas;
            if(legacyRaycaster)legacyRaycaster.enabled=!productionPresentation && originalRaycaster;
            if(legacyGroup){legacyGroup.alpha=productionPresentation?0:originalAlpha;legacyGroup.blocksRaycasts=!productionPresentation && originalBlocks;legacyGroup.interactable=!productionPresentation && originalInteractable;}
        }
    }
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
        public void Layout(Rect identityBounds, Rect rowBounds, float chipWidth, float chipHeight, float chipGap, int count,
            int nameSize, int powerSize, int amountSize, float symbolSize, bool compactRibbon=false)
        {
            if ((count!=2 && count!=3))
                throw new ArgumentException("Exact Main wallet contract required");
            if(identityBounds.width<=0 || identityBounds.height<=0 ||
                rowBounds.width<=0 || rowBounds.height<=0)
                throw new ArgumentException("Invalid Main bounds");
            float left=Mathf.Min(identityBounds.xMin,rowBounds.xMin);
            float top=Mathf.Min(identityBounds.yMin,rowBounds.yMin);
            float right=Mathf.Max(identityBounds.xMax,rowBounds.xMax);
            float bottom=Mathf.Max(identityBounds.yMax,rowBounds.yMax);
            // The Experimental velvet strip is 46 points high. Keep the existing
            // identity and wallet hit rectangles when its painted strip is compact.
            float ribbonTop=compactRibbon?rowBounds.yMin:top;
            float ribbonHeight=compactRibbon?46f:bottom-top;
            Put(ribbon,new Rect(left,ribbonTop,right-left,ribbonHeight));
            float identityCenter=compactRibbon?ribbonTop-identityBounds.yMin+ribbonHeight*.5f:
                identityBounds.height*.5f;
            Put(identity,identityBounds);
            Put(resourceRow,rowBounds);
            float diameter=Mathf.Min(35f,identityBounds.height-4f);
            float cy=identityCenter-diameter*.5f;
            Put(ring,new Rect(2f,cy,diameter,diameter));
            float avatarSize=diameter*.8f;
            float offset=(diameter-avatarSize)*.5f;
            Put(face,new Rect(offset,offset,avatarSize,avatarSize));
            float textX=diameter+6f;
            float textWidth=Mathf.Max(1f,identityBounds.width-textX-4f);
            // Keep both lines together inside the donor ribbon's gilded trim.
            // These are text boxes only; the original identity hit area retains its bounds.
            float nameHeight=Mathf.Ceil(nameSize*1.25f);
            float powerHeight=Mathf.Ceil(powerSize*1.25f);
            const float lineGap=1f;
            float textTop=identityCenter-(nameHeight+lineGap+powerHeight)*.5f;
            Put(title.rectTransform,new Rect(textX,textTop,textWidth,nameHeight));
            Put(power.rectTransform,new Rect(textX,textTop+nameHeight+lineGap,textWidth,powerHeight));
            Fit(title,nameSize,10); Fit(power,powerSize,10);
            for(int i=0;i<3;i++)
            {
                chips[i].gameObject.SetActive(i<count);
                if(i>=count)continue;
                Put(chips[i],new Rect(i*(chipWidth+chipGap),0f,chipWidth,chipHeight));
                float w=chipWidth,h=chipHeight;
                float d=Mathf.Min(symbolSize,Mathf.Min(w*.30f,h-4f));
                Put(resourceIcons[i].rectTransform,new Rect(5f,(h-d)*.5f,d,d));
                float amountX=5f+d+4f;
                Put(values[i].rectTransform,new Rect(amountX,0f,
                    Mathf.Max(1f,w-amountX-5f),h));
                Fit(values[i],amountSize,10);
            }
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
            g.layer=parent.gameObject.layer;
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
