using System;
using System.Collections.Generic;
using Eldoria.Application;
using Eldoria.Domain;
using Eldoria.UI.RoyalGold;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Eldoria.UI.RoyalGold.V2
{
    /// <summary>
    /// V3 management destinations on the existing Royal HUD canvas. Owns no save,
    /// clock, camera, gameplay scene or resource balance. All purchases use LocalGateway.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoyalGoldV3ManagementScreens : MonoBehaviour
    {
        public enum Destination { Training, March }
        public RoyalHUD Hud { get; private set; }
        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public Destination CurrentDestination { get; private set; }
        // Read-only observations of the real destination for native/browser QA.
        public RectTransform VisibleRoot => IsOpen ? root : null;
        public Button VisibleAction => IsOpen ? action : null;
        public Button VisibleBack => IsOpen ? back : null;
        public Button VisibleSupportHero => IsOpen && CurrentDestination == Destination.March ? heroSlotButtons[1] : null;
        public int SelectedQuantity => selectedCount;
        public int SelectedTrainingSeconds => SliceRules.RecruitSecondsFor(selectedCount);
        public int SelectedTier => selectedTier;
        ICommandGateway gateway;
        RoyalGoldV41MailboxScreen mailbox;
        Image approvedArcher,approvedTroopRow,trainingEnvironment,marchEnvironment;
        RectTransform marchHeadingSurface,marchTroopSurface,marchSummaryBacking,marchStatusBacking;
        RectTransform marchReferencePreview;
        Image marchReferenceScene,marchReferenceSummaryPaper;
        RoyalText marchTroopChapter,marchReferenceCaption;
        // Live, reusable stat cards. Never cached gameplay values or text baked into art.
        readonly RectTransform[] marchMetricCards=new RectTransform[6];
        readonly RoyalText[] marchMetricValues=new RoyalText[6];
        readonly RectTransform[] heroPortraitViewports=new RectTransform[3];
        readonly Dictionary<RectTransform,Image> paneSurfaces=new Dictionary<RectTransform,Image>();
        readonly Image[] approvedHeroes=new Image[3];
        Func<long> utcTicks;
        Action onCommand;
        // Optional host navigation; same scene, preserving the city camera state.
        public Action ReturnToCity { get; set; }
        public Action HeroesRequested { get; set; }
        public Func<bool> CanOpenHeroes { get; set; }
        RoyalButton heroesButton;
        Sprite trainingCardPortrait, veteranCardPortrait, recruitArcher, veteranArcher;
        RectTransform trainingContact, trainingSceneryWindow;
        readonly RoyalButton[] trainingTierChoices=new RoyalButton[2];
        readonly RoyalText[] trainingTierLabels=new RoyalText[2];
        readonly Image[] trainingTierPortraits=new Image[2];
        RectTransform root, layoutRoot, header, left, right, footer, quantityRow;
        RectTransform trainingIdentityCard, trainingOrderBoard;
        RoyalText trainingOrderChapter;
        readonly Image[] trainingTierMaterials=new Image[2];
        bool compactLandscape;
        struct TextDensity { public int Font; public Vector2 Size; public Vector3 Scale; }
        readonly Dictionary<RoyalText,TextDensity> textDensity=new Dictionary<RoyalText,TextDensity>();
        RectTransform trainingProgress;
        RectTransform trainingProgressFill;
        RoyalText heading, subheading, unitTitle, unitDetail, selectedText, summary, status, feedback;
        RoyalButton minus, plus, action, back, switchDestination, chapterAction, tierButton;
        RoyalText chapterActionLabel;
        string selectedHero="aldric";
        readonly string[] heroSlots={"aldric",null,null};
        readonly RoyalButton[] heroSlotButtons=new RoyalButton[3];
        readonly RoyalText[] heroSlotLabels=new RoyalText[3];
        RoyalButton percentModeButton;RoyalText percentModeLabel;
        bool percentMode;
        int selectedT1,selectedT2;
        RoyalText actionLabel, switchLabel, tierLabel;
        Slider slider;
        int selectedCount = 10;
        int selectedTier = 1, speedMinutes = 1;
        int maxCount;
        float nextRefresh, lastWidth = -1, lastHeight = -1, submitAfter;
        bool marchInkLayoutDirty=true;
        string notice = "";
        string observedTask = "";
        int observedCount;
        bool deferredForModal;
        Destination deferredDestination;
        static readonly Color Ivory = new Color(.95f,.925f,.865f);
        static readonly Color Gold = new Color(.89f,.73f,.46f);
        static readonly Color Muted = new Color(.78f,.82f,.84f);

        public void Initialize(RoyalHUD hud, ICommandGateway authoritativeGateway,
            Func<long> authoritativeUtcTicks, Action refreshed)
        {
            if(Hud != hud && Hud != null)
            {
                Hud.SelectionChanged -= OnSelection;
                Hud.NarrativeOpening -= SuspendForNarrative;
            }
            if(Hud != hud && hud != null)
            {
                hud.SelectionChanged += OnSelection;
                hud.NarrativeOpening += SuspendForNarrative;
            }
            Hud = hud;
            gateway = authoritativeGateway;
            utcTicks = authoritativeUtcTicks;
            onCommand = refreshed;
            // One existing Royal HUD/Canvas, no parallel gameplay scene or save.
            if(hud!=null)
            {
                if(mailbox==null)mailbox=GetComponent<RoyalGoldV41MailboxScreen>();
                if(mailbox==null)mailbox=gameObject.AddComponent<RoyalGoldV41MailboxScreen>();
                mailbox.Initialize(hud,authoritativeGateway);
            }
        }

        void SuspendForNarrative()
        {
            // Invoked before the RoyalHUD narrative draws: the actual dialogue
            // Continue button must outrank every management destination.
            if(!IsOpen)return;
            deferredDestination=CurrentDestination;
            deferredForModal=true;
            root.gameObject.SetActive(false);
        }

        void OnSelection(string id)
        {
            if(gateway == null) return;
            if(string.IsNullOrEmpty(id))
            {
                deferredForModal=false;
                if(IsOpen){root.gameObject.SetActive(false);notice="";}
                return;
            }
            if(Hud != null && (Hud.NarrativeOpen ||
                (Hud.Modal != null && Hud.Modal.gameObject.activeSelf)))
            {
                if(id=="barracks" || id=="march-main")
                {
                    deferredDestination=id=="barracks"?Destination.Training:Destination.March;
                    deferredForModal=true;
                    if(IsOpen)root.gameObject.SetActive(false);
                }
                return;
            }
            // Canonical navigation clears selection before switching world/city.
            // Never leave a full-screen management destination over the world.
            if(IsOpen)
            {
                if(string.IsNullOrEmpty(id))
                {
                    root.gameObject.SetActive(false);
                    notice="";
                    return;
                }
                if(id=="march-main" && CurrentDestination!=Destination.March)
                    Open(Destination.March);
                else if(id=="barracks" && CurrentDestination!=Destination.Training)
                    Open(Destination.Training);
                return;
            }
            var s = gateway.Snapshot();
            if(s.BastionLevel < 2 || s.BarracksLevel < 1) return;
            if(id == "barracks") Open(Destination.Training);
            else if(id == "march-main") Open(Destination.March);
        }
        void OnDestroy()
        {
            if(trainingCardPortrait)Destroy(trainingCardPortrait);
            if(veteranCardPortrait)Destroy(veteranCardPortrait);
            if(Hud != null)
            {
                Hud.SelectionChanged -= OnSelection;
                Hud.NarrativeOpening -= SuspendForNarrative;
            }
        }

        // Invoked from the canonical IRoyalSession, not by a duplicate HUD or modal.
        public bool TryOpen(RoyalAction offer)
        {
            if (gateway == null || offer == null) return false;
            var s = gateway.Snapshot();
            if (offer.Kind == "Recruit" && offer.Target == "archer:t1" &&
                s.BarracksLevel > 0 && s.BastionLevel >= 2)
            {
                Open(Destination.Training);
                return true;
            }
            if (offer.Kind == "ConfigureMarch" && offer.Target == "march-main" &&
                s.BarracksLevel > 0 && s.BastionLevel >= 2)
            {
                Open(Destination.March);
                return true;
            }
            return false;
        }

        public void Open(Destination destination)
        {
            if (gateway == null || Hud == null) return;
            var s = gateway.Snapshot();
            if (s.BastionLevel < 2 || s.BarracksLevel < 1) return;
            if(destination==Destination.March&&!NarrativeCoherenceRules.Seen(s,"march-preparation"))return;
            if(Hud.NarrativeOpen || (Hud.Modal != null && Hud.Modal.gameObject.activeSelf))
            {
                deferredDestination=destination;
                deferredForModal=true;
                if(IsOpen)root.gameObject.SetActive(false);
                return;
            }
            deferredForModal=false;
            if(mailbox!=null)mailbox.Close();
            EnsureView();
            CurrentDestination = destination;
            submitAfter = 0f;
            selectedHero=s.MarchConfigured?s.PreparedHeroId:"aldric";
            for(int i=0;i<3;i++)
            {
                string savedSlot=s.PreparedHeroIds!=null&&s.PreparedHeroIds.Count==3?
                    s.PreparedHeroIds[i]:i==0?(selectedHero=="lyra"?"lyra":"aldric"):
                    i==1&&selectedHero=="aldric+lyra"?"lyra":null;
                // JsonUtility-backed saves/fixtures can represent an empty slot as "".
                // Keep one empty representation in this uncommitted UI draft, just
                // as CycleHeroSlot does. Do not normalize the authoritative save.
                heroSlots[i]=string.IsNullOrEmpty(savedSlot)?null:savedSlot;
            }
            percentMode=false;
            int cap=MarchCapacityRules.Capacity(s,selectedHero);
            selectedT1=destination==Destination.March?
                (s.MarchConfigured?s.PreparedTroops.ArcherT1:Mathf.Min(s.Available.ArcherT1,cap)):0;
            selectedT2=destination==Destination.March?
                (s.MarchConfigured?s.PreparedTroops.ArcherT2:0):0;
            selectedTier=destination==Destination.Training&&s.RecruitmentCompletesUtcTicks>0&&s.PendingRecruitTier==2?2:
                destination==Destination.March&&s.MarchConfigured&&s.PreparedTroops.ArcherT2>0&&s.PreparedTroops.ArcherT1==0?2:1;
            int available=selectedTier==2?s.Available.ArcherT2:s.Available.ArcherT1;
            int prepared=selectedTier==2?s.PreparedTroops.ArcherT2:s.PreparedTroops.ArcherT1;
            selectedCount=destination==Destination.Training
                ?Mathf.Min(SliceRules.RecruitArchers,Math.Max(1,SliceRules.MaxAffordableArchers(s)))
                :Mathf.Min(Math.Max(1,available),s.MarchConfigured?Mathf.Max(1,prepared):Math.Max(1,available));
            notice = "";
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            lastWidth = -1;
            Reflow();
            Refresh();
        }

        public void Close()
        {
            deferredForModal=false;
            if (root != null) root.gameObject.SetActive(false);
            notice = "";
            // World -> city is a canonical navigation request, never a scene reload.
            ReturnToCity?.Invoke();
            if (Hud != null) Hud.SelectBuilding("");
        }

        // Called by the native acceptance capture after switching the existing
        // canvas between real landscape/portrait render targets in one frame.
        // No scene/camera/gameplay mutation; runtime Update still handles resizing.
        public void SynchronizeLayout()
        {
            if(!IsOpen) return;
            Canvas.ForceUpdateCanvases();
            Reflow();
            Refresh();
            // The adopted canvas can resolve a different text PPU/rect after
            // the room reflow. Recheck the live ink, not the pre-layout estimate.
            Canvas.ForceUpdateCanvases();
            SynchronizeMarchModeCaption();
        }

        void Update()
        {
            if(gateway == null || Hud == null)return;
            if(Hud.NarrativeOpen || (Hud.Modal != null && Hud.Modal.gameObject.activeSelf))
            {
                SuspendForNarrative();
                return;
            }
            if(deferredForModal && !IsOpen)
            {
                deferredForModal=false;
                string selected=Hud.SelectedBuildingId;
                if(selected=="barracks" || selected=="march-main")
                    Open(deferredDestination);
            }
            if(!IsOpen)return;
            root.SetAsLastSibling(); // Ensure the city and every other HUD layer stay behind.
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (Mathf.Abs(lastWidth-root.rect.width) > .5f ||
                Mathf.Abs(lastHeight-root.rect.height) > .5f) Reflow();
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + .22f;
                Refresh();
            }
        }

        void EnsureView()
        {
            if (root != null) return;
            // Fail before allocating the destination if a required donor source is missing.
            foreach(var key in new[]{"patio_de_instruccion","wallet_inset","top_velvet_ribbon","panel_obsidian","action_arcane","arquera","arquera_veterana","icon_heroes"})
                if(!RoyalGoldV41SourceArt.Get("ValoriaModular25D/UI/CoronaBrecha/"+key))
                    throw new InvalidOperationException("Missing exact military donor: "+key);
            MilitaryFont(true);MilitaryFont(false);
            var go = new GameObject("V3 / Management destination", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            root = (RectTransform)go.transform;
            root.SetParent(Hud.transform, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            // Opaque, raycast-blocking royal midnight: the city is NOT visible through it.
            var bg = go.GetComponent<Image>();
            bg.color = new Color(.026f,.045f,.075f,1f);
            bg.raycastTarget = true;
            trainingEnvironment=MilitarySurface(root,"patio_de_instruccion");
            trainingEnvironment.color=Color.white;
            trainingSceneryWindow=Rect("Bounds of the training yard",root);
            trainingSceneryWindow.gameObject.AddComponent<RectMask2D>();
            trainingSceneryWindow.gameObject.SetActive(false);
            trainingEnvironment.rectTransform.SetAsLastSibling();
            var courtyardFit=trainingEnvironment.gameObject.AddComponent<AspectRatioFitter>();
            courtyardFit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            courtyardFit.aspectRatio=trainingEnvironment.sprite.rect.width/trainingEnvironment.sprite.rect.height;
            marchEnvironment=MilitarySurface(root,"wallet_inset");
            marchEnvironment.rectTransform.SetAsLastSibling();
            var marchFit=marchEnvironment.gameObject.AddComponent<AspectRatioFitter>();
            marchFit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            marchFit.aspectRatio=1.5f;
            marchEnvironment.gameObject.SetActive(false);
            layoutRoot=Rect("V3 / Responsive military layout",root);
            header = Rect("V3 / Destination header",layoutRoot);
            left = Rect("V3 / Featured military unit",layoutRoot);
            right = Rect("V3 / Authoritative status and cost",layoutRoot);
            footer = Rect("V3 / Destination actions",layoutRoot);
            heroesButton=Button("Open canonical heroes",header,"HÉROES",()=>{if(CanOpenHeroes!=null&&!CanOpenHeroes())return;Close();HeroesRequested?.Invoke();},false,out _);
            heading = Text("Destination title",header,27,Gold,true);
            subheading = Text("Royal gold description",header,15,Muted);
            unitTitle = Text("Unit or hero title",left,26,Ivory,true);
            tierButton=Button("Select archer tier",left,"ARQUEROS T1",()=>{if(CurrentDestination==Destination.Training&&gateway.Snapshot().RecruitmentCompletesUtcTicks>0)speedMinutes=speedMinutes==1?5:1;else selectedTier=selectedTier==1?2:1;Refresh();},false,out tierLabel);
            unitDetail = Text("Unit profile and composition",left,18,Muted);
            // The troop thumbnails must come from genuine isolated alpha art,
            // not the old archer-row screenshot with baked courtyard pixels.
            recruitArcher=RoyalGoldV41SourceArt.Get("ValoriaModular25D/UI/CoronaBrecha/arquera");
            trainingCardPortrait=CropTrainingPortrait(recruitArcher);
            for(int i=0;i<2;i++)
            {
                int tier=i+1;
                trainingTierChoices[i]=Button("Training unit card T"+tier,left,"T"+tier,()=>{
                    var state=gateway.Snapshot();
                    if(CurrentDestination!=Destination.Training||state.RecruitmentCompletesUtcTicks>0||
                        (tier==2&&state.BarracksLevel<4))return;
                    selectedTier=tier;Refresh();
                },false,out trainingTierLabels[i]);
                trainingTierPortraits[i]=MilitarySurface((RectTransform)trainingTierChoices[i].transform,"arquera");
                trainingTierPortraits[i].sprite=trainingCardPortrait;
                trainingTierPortraits[i].preserveAspect=true;
                trainingTierChoices[i].GetComponent<MilitaryFrameImage>().color=new Color(1f,1f,1f,.07f);
                trainingTierMaterials[i]=TrainingPaper(
                    (RectTransform)trainingTierChoices[i].transform,
                    "Training / framed transparent bust T"+tier,.88f).GetComponent<Image>();
                // The source contains real isolated alpha. Mask the enlarged
                // bust to the physical engraved card; no background crop.
                trainingTierChoices[i].gameObject.AddComponent<RectMask2D>();
            }
            quantityRow = Rect("Quantity controls",left);
            minus = Button("Reduce quantity",quantityRow,"−",()=>SetQuantity(CurrentDestination==Destination.March&&percentMode?CurrentDisplayedPercent-1:selectedCount-1),false,out _);
            plus = Button("Increase quantity",quantityRow,"+",()=>SetQuantity(CurrentDestination==Destination.March&&percentMode?CurrentDisplayedPercent+1:selectedCount+1),false,out _);
            selectedText = Text("Authoritative quantity",quantityRow,26,Gold,true);
            selectedText.alignment = TextAnchor.MiddleCenter;
            var sliderGo = Rect("Quantity slider",left);
            sliderGo.gameObject.AddComponent<CanvasRenderer>();
            sliderGo.gameObject.AddComponent<Image>().color = new Color(.11f,.16f,.20f,1f);
            slider = sliderGo.gameObject.AddComponent<Slider>();
            slider.wholeNumbers = true;
            slider.minValue = 1f; slider.maxValue = 30f;
            var fillArea = Rect("Fill Area",sliderGo);
            fillArea.anchorMin = new Vector2(0,.28f);fillArea.anchorMax = new Vector2(1,.72f);
            fillArea.offsetMin = new Vector2(6,0);fillArea.offsetMax = new Vector2(-6,0);
            var fill = Rect("Fill",fillArea);
            fill.anchorMin = Vector2.zero;fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<CanvasRenderer>();
            var fillImage=fill.gameObject.AddComponent<Image>();
            fillImage.color=Gold;slider.fillRect=fill;
            var handle = Rect("Handle",sliderGo);
            handle.anchorMin = new Vector2(.5f,0);handle.anchorMax = new Vector2(.5f,1);
            handle.sizeDelta = new Vector2(20,0);
            handle.gameObject.AddComponent<CanvasRenderer>();
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color=Ivory;slider.handleRect=handle;
            slider.targetGraphic=handleImage;
            slider.onValueChanged.AddListener(v=>SetQuantity(Mathf.RoundToInt(v)));
            // All animation and progress derive from the persisted UTC
            // deadline; closing the screen does not reset the training.
            trainingProgress=Rect("V3 / Training countdown progress",right);
            trainingProgress.gameObject.AddComponent<CanvasRenderer>();
            var progressBack=trainingProgress.gameObject.AddComponent<Image>();
            progressBack.color=new Color(.13f,.20f,.26f,.93f);
            progressBack.raycastTarget=false;
            trainingProgressFill=Rect("V3 / Real elapsed training progress",trainingProgress);
            trainingProgressFill.anchorMin=new Vector2(0,0);
            trainingProgressFill.anchorMax=new Vector2(0,1);
            trainingProgressFill.pivot=new Vector2(0,.5f);
            trainingProgressFill.anchoredPosition=Vector2.zero;
            trainingProgressFill.sizeDelta=Vector2.zero;
            trainingProgressFill.gameObject.AddComponent<CanvasRenderer>();
            var progressInk=trainingProgressFill.gameObject.AddComponent<Image>();
            progressInk.color=Gold; progressInk.raycastTarget=false;
            summary=Text("Training or expedition breakdown",right,20,Ivory);
            status=Text("Available and pending troops",right,16,Muted);
            trainingIdentityCard=TrainingPaper(left,"Training / unit manuscript",.77f);
            trainingOrderBoard=TrainingPaper(right,"Training / one continuous military order",.95f);
            trainingOrderChapter=Text("Training / ordered command heading",right,19,Gold,true);
            trainingOrderChapter.Put("ORDEN DE ENTRENAMIENTO");
            trainingOrderChapter.alignment=TextAnchor.MiddleCenter;
            feedback=Text("Command feedback",footer,15,Gold);
            back=Button("Return to Valoria",footer,"VOLVER A LA CIUDAD",Close,false,out _);
            action=Button("Confirm military command",footer,"CONFIRMAR",Confirm,true,out actionLabel,true);
            chapterAction=Button("Chapter III management",header,"MEJORAR CUARTEL",ChapterAction,false,out chapterActionLabel);
            switchDestination=Button("Switch destination",header,"MARCHAS",Switch,true,out switchLabel);
            for(int i=0;i<3;i++)
            {
                int slot=i;
                heroSlotButtons[i]=Button("Hero slot "+i,left,"",()=>CycleHeroSlot(slot),
                    false,out heroSlotLabels[i]);
            }
            percentModeButton=Button("Edit march by percent",left,"CANTIDAD / %",TogglePercentMode,
                false,out percentModeLabel);
            foreach(var pane in new[]{header,left,right,footer})
            {
                // One donor paint on a structural pane, no procedural frame.
                var paper=MilitarySurface(pane,pane==header?"top_velvet_ribbon":"panel_obsidian");
                paper.color=new Color(1f,1f,1f,.86f);
                paneSurfaces[pane]=paper;
            }
            marchHeadingSurface=Rect("March / hero section cartouche",left);
            MilitarySurface(marchHeadingSurface,"wallet_inset");
            marchHeadingSurface.SetAsFirstSibling();
            marchTroopSurface=Rect("March / live troop order cartouche",left);
            MilitarySurface(marchTroopSurface,"wallet_inset");
            marchTroopSurface.SetAsFirstSibling();
            marchTroopChapter=Text("March / reference troop chapter",left,22,Gold,true);
            marchTroopChapter.Put("TROPAS");
            // Small opaque cartouches, not a second full-height blue pane:
            // live military text must remain legible against the stone courtyard.
            marchSummaryBacking=Rect("March / statistics title cartouche",right);
            var summaryPaper=MilitarySurface(marchSummaryBacking,"wallet_inset");
            summaryPaper.color=new Color(.95f,.94f,.88f,.87f);
            summaryPaper.raycastTarget=false;
            summaryPaper.rectTransform.SetAsFirstSibling();
            marchSummaryBacking.SetAsFirstSibling();
            // This is environment illustration, not a simulated composition,
            // victory prediction, or newly actionable army preview.
            marchReferenceSummaryPaper=MilitarySurface(right,"wallet_inset");
            marchReferenceSummaryPaper.color=new Color(.85f,.90f,.92f,.88f);
            marchReferenceSummaryPaper.raycastTarget=false;
            marchReferenceSummaryPaper.gameObject.SetActive(false);
            marchReferencePreview=Rect("March / reference scene inset",right);
            marchReferenceScene=MilitarySurface(marchReferencePreview,"wallet_inset");
            marchReferenceScene.preserveAspect=true;
            marchReferenceScene.raycastTarget=false;
            marchReferenceCaption=Text("March / scene illustration disclosure",
                marchReferencePreview,15,Ivory,true);
            marchReferenceCaption.Put("VISTA DEL ENTORNO");
            marchReferenceCaption.alignment=TextAnchor.MiddleCenter;
            marchReferencePreview.gameObject.SetActive(false);
            marchStatusBacking=Rect("March / status parchment cartouche",right);
            var statusPaper=MilitarySurface(marchStatusBacking,"wallet_inset");
            statusPaper.color=new Color(.95f,.94f,.88f,.86f);
            statusPaper.raycastTarget=false;
            statusPaper.rectTransform.SetAsFirstSibling();
            marchStatusBacking.SetAsFirstSibling();
            // The reference separates real army numbers into small individual
            // ornamental cards, not one oversized text-filled blue rectangle.
            for(int i=0;i<marchMetricCards.Length;i++)
            {
                var tile=Rect("March / real metric card "+i,right);
                var surface=MilitarySurface(tile,"wallet_inset");
                // Small independent metric badges, rather than opaque slabs.
                surface.color=new Color(.94f,.91f,.82f,.57f);
                surface.raycastTarget=false;
                surface.rectTransform.anchorMin=Vector2.zero;
                surface.rectTransform.anchorMax=Vector2.one;
                surface.rectTransform.offsetMin=Vector2.zero;
                surface.rectTransform.offsetMax=Vector2.zero;
                surface.rectTransform.SetAsFirstSibling();
                marchMetricCards[i]=tile;
                var label=Text("March / live metric "+i,tile,19,Ivory,true);
                label.alignment=TextAnchor.MiddleCenter;
                marchMetricValues[i]=label;
            }
            trainingContact=Rect("Courtyard contact at the archer's boots",left);
            trainingContact.gameObject.AddComponent<CanvasRenderer>();
            trainingContact.gameObject.AddComponent<TrainingGroundContact>().raycastTarget=false;
            approvedArcher=MilitarySurface(left,"arquera");
            approvedArcher.preserveAspect=true;approvedArcher.rectTransform.SetAsLastSibling();
            approvedTroopRow=RoyalGoldV41SourceArt.Surface(left,"archer-row");
            approvedTroopRow.preserveAspect=true;approvedTroopRow.rectTransform.SetAsLastSibling();
            for(int i=0;i<3;i++)
            {
                heroPortraitViewports[i]=Rect("Hero portrait viewport",heroSlotButtons[i].transform);
                heroPortraitViewports[i].gameObject.AddComponent<RectMask2D>();
                // The live Refresh binds the actual hero or locked slot. Do not load an obsolete Aldric placeholder for every slot.
                var picture=Rect("Actual hero portrait",heroPortraitViewports[i]);
                picture.anchorMin=Vector2.zero;picture.anchorMax=Vector2.one;
                picture.offsetMin=picture.offsetMax=Vector2.zero;
                picture.SetAsFirstSibling();
                picture.gameObject.AddComponent<CanvasRenderer>();
                approvedHeroes[i]=picture.gameObject.AddComponent<Image>();
                approvedHeroes[i].raycastTarget=false;
                approvedHeroes[i].preserveAspect=true;
                var captionSurface=MilitarySurface((RectTransform)heroSlotButtons[i].transform,"wallet_inset");
                captionSurface.sprite=RoyalGoldV41SourceArt.CoronaPocket();
                captionSurface.type=Image.Type.Sliced;
                var band=captionSurface.rectTransform;
                band.anchorMin=new Vector2(.035f,.02f);
                band.anchorMax=new Vector2(.965f,.245f);
                band.offsetMin=band.offsetMax=Vector2.zero;
                var outline=heroSlotLabels[i].GetComponent<Outline>();
                if(!outline)outline=heroSlotLabels[i].gameObject.AddComponent<Outline>();
                outline.effectColor=new Color(.012f,.019f,.029f,.94f);
                outline.effectDistance=new Vector2(1.4f,-1.4f);
            }
            actionLabel.color=Ivory;
            root.gameObject.SetActive(false);
        }

        void Switch()
        {
            Open(CurrentDestination == Destination.Training ? Destination.March : Destination.Training);
        }
        void CycleHeroSlot(int slot)
        {
            if(CurrentDestination!=Destination.March || gateway==null)return;
            var s=gateway.Snapshot();
            bool hasLyra=s.ChapterThree!=null&&s.ChapterThree.LyraRecruited;
            if(slot==2)return; // A third combat hero has not been unlocked in the current story.
            if(slot==0)
            {
                string candidate=hasLyra&&heroSlots[0]=="aldric"?"lyra":"aldric";
                if(!MarchCapacityRules.HeroAvailable(s,candidate)){notice="El héroe está en otra marcha.";Refresh();return;}
                heroSlots[0]=candidate;
                if(heroSlots[1]==heroSlots[0])heroSlots[1]=null;
            }
            else if(hasLyra)
            {
                string candidate=string.IsNullOrEmpty(heroSlots[1])?(heroSlots[0]=="aldric"?"lyra":"aldric"):null;
                if(!MarchCapacityRules.HeroAvailable(s,candidate)){notice="El héroe está en otra marcha.";Refresh();return;}
                heroSlots[1]=candidate;
            }
            selectedHero=!string.IsNullOrEmpty(heroSlots[1])?"aldric+lyra":heroSlots[0];
            Reflow();Refresh();
        }
        void TogglePercentMode()
        {
            if(CurrentDestination!=Destination.March)return;
            percentMode=!percentMode;Refresh();
        }
        int SelectedFamilyCount=>selectedTier==2?selectedT2:selectedT1;
        int CurrentDisplayedPercent=>selectedT1+selectedT2>0?
            Mathf.RoundToInt(100f*SelectedFamilyCount/(selectedT1+selectedT2)):0;
        void SetFamilyCount(int value)
        {
            if(selectedTier==2)selectedT2=value;
            else selectedT1=value;
            selectedCount=value;
        }
        void SetQuantity(int requested)
        {
            if(CurrentDestination==Destination.Training)
            {
                selectedCount=Mathf.Clamp(requested,1,Mathf.Max(1,maxCount));
                slider.SetValueWithoutNotify(selectedCount);Refresh();return;
            }
            var s=gateway.Snapshot();
            int total=Mathf.Max(1,selectedT1+selectedT2);
            int availableHere=selectedTier==2?s.Available.ArcherT2:s.Available.ArcherT1;
            int availableOther=selectedTier==2?s.Available.ArcherT1:s.Available.ArcherT2;
            if(percentMode)
            {
                int desired=Mathf.RoundToInt(total*Mathf.Clamp(requested,0,100)/100f);
                int focus=Mathf.Clamp(desired,Mathf.Max(0,total-availableOther),
                    Mathf.Min(availableHere,total));
                SetFamilyCount(focus);
                if(selectedTier==2)selectedT1=total-focus;
                else selectedT2=total-focus;
            }
            else SetFamilyCount(Mathf.Clamp(requested,0,maxCount));
            Refresh();
        }
        void PlaceArcher(float x,float y,float w,float h)
        {
            Place(approvedArcher.rectTransform,x,y,w,h);
            var sprite=approvedArcher.sprite;
            float pixelRatio=sprite?sprite.rect.width/sprite.rect.height:w/h;
            float width=Mathf.Min(w,h*pixelRatio);
            float height=width/pixelRatio;
            float px=x+(w-width)*.5f,py=y+(h-height)*.5f;
            Place(trainingContact,px+width*.24f,py+height*.96f,width*.79f,height*.038f);
        }
        static Sprite CropTrainingPortrait(Sprite source)
        {
            if(!source)return null;
            var area=source.rect;
            return Sprite.Create(source.texture,new Rect(area.x+area.width*.12f,area.y+area.height*.61f,
                area.width*.76f,area.height*.37f),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        }
        void Refresh()
        {
            if (!IsOpen || gateway == null) return;
            var s=gateway.Snapshot();
            if(s.BastionLevel<2 || s.BarracksLevel<1){Close();return;}
            bool training=CurrentDestination==Destination.Training;
            approvedArcher.gameObject.SetActive(training);
            trainingContact.gameObject.SetActive(training);
            if(!training)trainingSceneryWindow.gameObject.SetActive(false);
            bool trainingActive=training && s.RecruitmentCompletesUtcTicks>0;
            bool tier2Unlocked=s.BarracksLevel>=4 && (training || s.Available.ArcherT2>0);
            for(int i=0;i<2;i++)
            {
                trainingTierChoices[i].gameObject.SetActive(training&&(i==0||s.BarracksLevel>=4));
                bool unlocked=i==0||s.BarracksLevel>=4;
                trainingTierLabels[i].Put(i==0?"ARQUEROS T1":
                    unlocked?"ARQUEROS T2":"T2\nREQUIERE\nCUARTEL IV");
                trainingTierChoices[i].interactable=training&&!trainingActive&&unlocked;
                trainingTierPortraits[i].color=!unlocked?
                    new Color(.36f,.39f,.43f,.57f):
                    (i==0?Color.white:new Color(.63f,.76f,.83f,.92f));
                trainingTierLabels[i].color=unlocked?
                    (selectedTier==i+1?Gold:Ivory):Muted;
                if(trainingTierMaterials[i])
                    trainingTierMaterials[i].color=selectedTier==i+1&&unlocked?
                        new Color(.09f,.135f,.15f,.95f):
                        new Color(.038f,.06f,.078f,.82f);
            }
            if(!tier2Unlocked && selectedTier==2)selectedTier=1;
            if(trainingActive)selectedTier=s.PendingRecruitTier==2?2:1;
            if(training)
            {
                if(tier2Unlocked && !veteranArcher)
                {
                    veteranArcher=RoyalGoldV41SourceArt.Get("ValoriaModular25D/UI/CoronaBrecha/arquera_veterana");
                    veteranCardPortrait=CropTrainingPortrait(veteranArcher);
                    trainingTierPortraits[1].sprite=veteranCardPortrait;
                }
                approvedArcher.sprite=selectedTier==2?veteranArcher:recruitArcher;
            }
            int minutes=SpeedMinutes(s);
            tierButton.gameObject.SetActive(trainingActive?s.SpeedupOneMinute>0&&s.SpeedupFiveMinutes>0:tier2Unlocked);
            tierLabel.Put(trainingActive?minutes+" MIN · CAMBIAR":"ARQUEROS T"+selectedTier+" · CAMBIAR");
            int selectedAvailable=selectedTier==2?s.Available.ArcherT2:s.Available.ArcherT1;
            int capacity=MarchCapacityRules.Capacity(s,selectedHero);
            if(!training)
            {
                selectedT1=Mathf.Clamp(selectedT1,0,s.Available.ArcherT1);
                selectedT2=Mathf.Clamp(selectedT2,0,s.Available.ArcherT2);
                if(selectedT1+selectedT2>capacity)
                {
                    int overflow=selectedT1+selectedT2-capacity;
                    int reduceT2=Mathf.Min(overflow,selectedT2);
                    selectedT2-=reduceT2;
                    selectedT1=Mathf.Max(0,selectedT1-(overflow-reduceT2));
                }
                selectedCount=SelectedFamilyCount;
            }
            maxCount=training?Mathf.Min(500,SliceRules.MaxAffordableArchers(s)):
                Mathf.Min(selectedAvailable,Mathf.Max(0,capacity-
                    (selectedTier==2?selectedT1:selectedT2)));
            // A pending operation has already spent its resources. Show the
            // real saved quantity rather than a newly affordable quantity.
            if(trainingActive)
            {
                selectedCount=Mathf.Clamp(s.PendingRecruitArchers,1,500);
                maxCount=Mathf.Max(maxCount,selectedCount);
            }
            else if(training && maxCount>0)selectedCount=Mathf.Clamp(selectedCount,1,maxCount);
            else if(training)selectedCount=1;
            slider.minValue=training?1:0;
            slider.maxValue=!training&&percentMode?100:Mathf.Max(1,maxCount);
            slider.SetValueWithoutNotify(!training&&percentMode?CurrentDisplayedPercent:selectedCount);
            slider.interactable=training?maxCount>1&&s.RecruitmentCompletesUtcTicks==0:
                (maxCount>0 || percentMode)&&!s.MarchConfigured; // Existing config remains amendable through reopen.
            if(!training)slider.interactable=maxCount>0 || (percentMode&&selectedT1+selectedT2>0);
            minus.interactable=(training?selectedCount>1:
                percentMode?CurrentDisplayedPercent>0:selectedCount>0)&&slider.interactable;
            plus.interactable=(training?selectedCount<maxCount:
                percentMode?CurrentDisplayedPercent<100:selectedCount<maxCount)&&slider.interactable;
            selectedText.Put(!training&&percentMode?CurrentDisplayedPercent+" %":
                maxCount>0?selectedCount.ToString():"—");
            heading.Put(training?"ENTRENAMIENTO":"PREPARACIÓN DE MARCHA");
            subheading.Put(training?"VALORIA · RECLUTAMIENTO DE TROPAS":"VALORIA · EXPEDICIONES");
            unitTitle.Put(training?"ARQUERO · T"+selectedTier:"HÉROES DE LA MARCHA");
            chapterAction.gameObject.SetActive(training&&s.BastionLevel>=2);
            chapterActionLabel.Put("MEJORAR CUARTEL");
            for(int i=0;i<3;i++)
            {
                heroSlotButtons[i].gameObject.SetActive(!training);
                heroSlotLabels[i].Put(string.IsNullOrEmpty(heroSlots[i])?
                    (i==2?"No disponible\nen esta versión":
                    i==1&&!s.ChapterThree.LyraRecruited?"APOYO\nRecluta a Lyra":"HÉROE "+(i+1)+" · +"):
                    (i==0?"LÍDER · ":"APOYO · ")+HeroName(heroSlots[i]));
                heroSlotButtons[i].interactable=i<2 &&
                    (i==0||s.ChapterThree.LyraRecruited);
                approvedHeroes[i].sprite=string.IsNullOrEmpty(heroSlots[i])?
                    RoyalGoldV41SourceArt.Get("ValoriaModular25D/UI/CoronaBrecha/icon_heroes"):
                    RoyalGoldV41SourceArt.HeroPortrait(heroSlots[i]);
                if(!approvedHeroes[i].sprite)
                {
                    // Honest transient loading state: never show a white Image or another hero.
                    approvedHeroes[i].sprite=RoyalGoldV41SourceArt.Get("ValoriaModular25D/UI/CoronaBrecha/icon_heroes");
                    heroSlotLabels[i].Put((i==0?"LÍDER · ":"APOYO · ")+HeroName(heroSlots[i])+" · CARGANDO RETRATO");
                }
                approvedHeroes[i].gameObject.SetActive(!training);
            }
            approvedTroopRow.gameObject.SetActive(!training);
            percentModeButton.gameObject.SetActive(!training);
            string modeCaption=percentMode?"EDITAR POR %":"EDITAR CANTIDAD";
            bool modeInkChanged=percentModeLabel.text!=modeCaption;
            percentModeLabel.Put(modeCaption);
            if(!training && root.rect.width>root.rect.height && !compactLandscape &&
               (marchInkLayoutDirty || modeInkChanged)) FitDesktopMarchModeCaption(true);
            unitDetail.Put(training?(selectedTier==2?"Desbloqueados por Cuartel IV":"Unidad inicial del reino"):
                "ARQUEROS T"+selectedTier+" · DISPONIBLES "+selectedAvailable);
            switchLabel.Put(training?"PREPARAR MARCHA":"ENTRENAR TROPAS");
            switchDestination.gameObject.SetActive(!training||NarrativeCoherenceRules.Seen(s,"march-preparation"));
            switchDestination.interactable=true;
            bool busy=s.RecruitmentCompletesUtcTicks>0;
            if(training)
            {
                if(busy)
                {
                    string task=s.RecruitmentTaskId??"";
                    if(task!=observedTask){observedTask=task;observedCount=s.PendingRecruitArchers;}
                }
                else if(observedTask.Length>0)
                {
                    if(s.CompletedTaskIds.Contains(observedTask))notice="+"+observedCount+" arqueros incorporados a Valoria.";
                    observedTask="";
                }
                int wood=SliceRules.RecruitWoodCostFor(selectedCount);
                int stone=SliceRules.RecruitStoneCostFor(selectedCount);
                int seconds=SliceRules.RecruitSecondsFor(selectedCount);
                long leftSeconds=busy?Math.Max(0,(long)Math.Ceiling(
                    (s.RecruitmentCompletesUtcTicks-utcTicks())/(double)TimeSpan.TicksPerSecond)):0;
                summary.Put(
                    "Madera "+wood+" · Piedra "+stone+"\nTiempo total  "+Clock(seconds));
                if(root.rect.height>root.rect.width)
                {
                    summary.fontSize=30;
                    while(summary.fontSize>26 &&
                        summary.preferredHeight>summary.rectTransform.rect.height-2f)
                        summary.fontSize--;
                }
                trainingProgress.gameObject.SetActive(busy);
                if(busy)
                {
                    var elapsed=Mathf.Clamp01(1f-leftSeconds/(float)Math.Max(1,
                        SliceRules.RecruitSecondsFor(s.PendingRecruitArchers)));
                    trainingProgressFill.sizeDelta=new Vector2(
                        trainingProgress.rect.width*elapsed,0f);
                }
                status.Put("Disponibles T"+selectedTier+"  "+selectedAvailable+" · Entrenando "+s.PendingRecruitArchers+
                    (busy?"\nCUENTA ATRÁS  "+Clock(leftSeconds):"\nSin entrenamiento activo"));
                actionLabel.Put(busy?((s.SpeedupFiveMinutes>0||s.SpeedupOneMinute>0)?"ACELERAR · "+minutes+" MIN ("+(minutes==5?s.SpeedupFiveMinutes:s.SpeedupOneMinute)+")":
                    "ENTRENANDO T"+s.PendingRecruitTier+" · "+Clock(leftSeconds)):
                    "ENTRENAR "+selectedCount+" ARQUEROS T"+selectedTier);
                action.interactable=(busy?(s.SpeedupFiveMinutes>0||s.SpeedupOneMinute>0):maxCount>0)&&Time.unscaledTime>=submitAfter;
            }
            else
            {
                trainingProgress.gameObject.SetActive(false);
                var troops=new ArmyRoster{ArcherT1=selectedT1,ArcherT2=selectedT2};
                var power=SliceRules.Expedition(troops,selectedHero);
                int total=troops.Total;
                int pctT1=total>0?Mathf.RoundToInt(100f*selectedT1/total):0;
                summary.Put("RESUMEN · COMPOSICIÓN");
                string[] liveMetric={
                    "ARQUEROS T1\n"+selectedT1+" · "+pctT1+" %",
                    "ARQUEROS T2\n"+selectedT2+" · "+(total>0?100-pctT1:0)+" %",
                    "PODER TOTAL\n"+power.Power,
                    "ATAQUE\n"+power.Attack,
                    "DEFENSA\n"+power.Defense,
                    "VIDA\n"+power.Health
                };
                for(int i=0;i<marchMetricValues.Length;i++)
                {
                    var metric=marchMetricValues[i];
                    bool inkChanged=marchInkLayoutDirty || metric.text!=liveMetric[i];
                    metric.Put(liveMetric[i]);
                    if(inkChanged && root.rect.height>root.rect.width) FitPortraitMarchMetric(metric);
                }
                marchInkLayoutDirty=false;
                int occupied=MarchCapacityRules.ActiveCount(s,utcTicks());
                // Keep every authoritative value in compact landscape but
                // condense the labels into three legible lines. The former
                // four long sentences wrapped into five lines and were cut
                // off despite using the full reserved physical phone width.
                if(!compactLandscape && root.rect.height>root.rect.width)
                    status.Put("RUPTURA "+power.Break+" · T1 DISP. "+s.Available.ArcherT1+
                        " · T2 "+s.Available.ArcherT2+
                        "\nCAPACIDAD "+MarchCapacityRules.Capacity(s,selectedHero)+
                        " · NIVEL "+MarchCapacityRules.HeroLevel(s,selectedHero)+
                        "\nMARCHAS ACTIVAS "+occupied+"/"+MarchCapacityRules.MaxConcurrentMarches+
                        " · PREPARADOS "+(s.MarchConfigured?s.PreparedTroops.Total:0));
                else if(compactLandscape)
                    status.Put("RUPTURA "+power.Break+" · DISP. T1 "+s.Available.ArcherT1+" · T2 "+s.Available.ArcherT2+
                        "\nCAP. "+HeroName(selectedHero)+" "+MarchCapacityRules.Capacity(s,selectedHero)+
                        " · NIVEL "+MarchCapacityRules.HeroLevel(s,selectedHero)+
                        "\nMARCHAS "+occupied+"/"+MarchCapacityRules.MaxConcurrentMarches+
                        " · PREPARADOS "+(s.MarchConfigured?s.PreparedTroops.Total:0));
                else
                    status.Put("RUPTURA  "+power.Break+"   ·   DISPONIBLES T1  "+s.Available.ArcherT1+" · T2  "+s.Available.ArcherT2+
                        "\nCAPACIDAD DE "+HeroName(selectedHero)+"  "+MarchCapacityRules.Capacity(s,selectedHero)+
                        "\nNIVEL HÉROE  "+MarchCapacityRules.HeroLevel(s,selectedHero)+
                        " · MARCHAS ACTIVAS  "+occupied+"/"+MarchCapacityRules.MaxConcurrentMarches+
                        "\nYA PREPARADOS  "+(s.MarchConfigured?s.PreparedTroops.Total:0));
                bool allowed=MarchCapacityRules.CanStart(s,utcTicks()) && troops.Total>0 &&
                    MarchCapacityRules.Fits(troops,s.Available,capacity);
                foreach(var hero in heroSlots)if(!MarchCapacityRules.HeroAvailable(s,hero))allowed=false;
                actionLabel.Put(allowed?"CONFIRMAR COMPOSICIÓN":"MARCHA NO DISPONIBLE");
                action.interactable=allowed && Time.unscaledTime>=submitAfter;
            }
            feedback.Put(notice);
        }
        // Use the real uGUI metrics after assigning the live two-line value.
        // Preserve the established 26u portrait readability floor.
        static void FitPortraitMarchMetric(RoyalText label)
        {
            if(!label)return;
            label.resizeTextForBestFit=false;
            var bounds=label.rectTransform.rect;
            for(int size=31;size>=26;size--)
            {
                label.fontSize=size;
                if(label.preferredWidth<=bounds.width-2f &&
                   label.preferredHeight<=bounds.height-2f)return;
            }
        }
        // The donor-only bridge never invokes the historical scorecard fitter.
        // Fit the real controller's current caption AFTER assigning its live text.
        // Native 1600x900: 24u ink needs 210.94x57.03 in a 194.32x39.84 box.
        // Retain the donor font, complete caption, and all existing hit rectangles.
        // The real destination bridge calls this after its live visual sync,
        // including editor captures (which do not execute the normal LateUpdate).
        // Do not resize a control or modify its action, text or interaction.
        public void SynchronizeMarchModeCaption()
        {
            if(!IsOpen || CurrentDestination!=Destination.March ||
                root.rect.width<=root.rect.height || !percentModeLabel ||
                !percentModeLabel.isActiveAndEnabled)return;
            FitDesktopMarchModeCaption(false);
        }
        void FitDesktopMarchModeCaption(bool resetAuthoredSize)
        {
            var label=percentModeLabel;
            if(!label)return;
            label.rectTransform.ForceUpdateRectTransforms();
            var bounds=label.rectTransform.rect;
            if(bounds.width<=0f || bounds.height<=0f)return;
            // Keep the existing compact-phone density calculation: do not
            // raise its already scaled caption to the desktop minimum.
            if(!resetAuthoredSize && label.fontSize<20)return;
            if(!resetAuthoredSize && label.preferredWidth<=bounds.width-2f &&
                label.preferredHeight<=bounds.height-2f)return;
            label.resizeTextForBestFit=false;
            int start=resetAuthoredSize?24:Mathf.Min(24,label.fontSize);
            for(int size=start;size>=20;size--)
            {
                label.fontSize=size;
                // Font and pixelsPerUnit may have changed on canvas adoption.
                // Discard the old layout measurement before evaluating this size.
                label.cachedTextGeneratorForLayout.Invalidate();
                if(label.preferredWidth<=bounds.width-2f &&
                   label.preferredHeight<=bounds.height-2f)return;
            }
            // No hiding, ellipsis, smaller font or geometry change to manufacture a pass.
            // The existing native gate still rejects insufficient room at the floor.
        }
        static string HeroName(string id)=>id=="lyra"?"LYRA":id=="aldric+lyra"?"SIR ALDRIC · LYRA":"SIR ALDRIC";
        void ChapterAction()
        {
            if(CurrentDestination==Destination.Training){root.gameObject.SetActive(false);Hud.SelectBuilding("upgrade-barracks");}
            else CycleHeroSlot(0);
        }
        int SpeedMinutes(PlayerState s){if(speedMinutes==5&&s.SpeedupFiveMinutes==0)speedMinutes=1;if(speedMinutes==1&&s.SpeedupOneMinute==0)speedMinutes=5;return speedMinutes;}
        void Confirm()
        {
            if(!IsOpen||Time.unscaledTime<submitAfter)return;
            var s=gateway.Snapshot();
            bool training=CurrentDestination==Destination.Training;
            if(training&&s.RecruitmentCompletesUtcTicks>0){
                if(s.SpeedupFiveMinutes<=0&&s.SpeedupOneMinute<=0)return;
                submitAfter=Time.unscaledTime+.45f;
                var accelerated=gateway.Execute(new GameCommand(Guid.NewGuid().ToString("N"),
                    s.PlayerId,"UseSpeedup",SpeedMinutes(s)==5?"training:5m":"training:1m",s.Revision));
                notice=accelerated.Message;onCommand?.Invoke();Hud.Refresh();Refresh();return;
            }
            if(training&&selectedCount>SliceRules.MaxAffordableArchers(s))return;
            var selectedTroops=new ArmyRoster{ArcherT1=selectedT1,ArcherT2=selectedT2};
            if(!training&&(!MarchCapacityRules.CanStart(s,utcTicks()) ||
                !MarchCapacityRules.Fits(selectedTroops,s.Available,
                    MarchCapacityRules.Capacity(s,selectedHero))))return;
            // The gateway independently validates all three slots and every reserved unit.
            // This interface reveals only narratively unlocked heroes and troop tiers.
            string target=training?"archer:t"+selectedTier+":"+selectedCount:
                "march-main:"+selectedT1+":"+selectedT2+":0:"+
                (heroSlots[0]??"")+":"+(heroSlots[1]??"")+":"+(heroSlots[2]??"");
            string kind=training?"Recruit":"ConfigureMarch";
            submitAfter=Time.unscaledTime+.45f;
            var result=gateway.Execute(new GameCommand(Guid.NewGuid().ToString("N"),
                s.PlayerId,kind,target,s.Revision));
            notice=result.Ok?(training?"Entrenamiento iniciado. Puedes regresar a la ciudad.":
                "Marcha preparada y guardada."):result.Message;
            onCommand?.Invoke();
            Hud.Refresh();
            Refresh();
        }
        static string Clock(long seconds)
        {
            long h=seconds/3600,m=(seconds/60)%60,s=seconds%60;
            return h>0?h+":"+m.ToString("00")+":"+s.ToString("00"):
                m.ToString("00")+":"+s.ToString("00");
        }

        void Reflow()
        {
            if(root==null)return;
            foreach(var item in textDensity)
            {
                if(!item.Key)continue;
                item.Key.fontSize=item.Value.Font;
                item.Key.rectTransform.sizeDelta=item.Value.Size;
                item.Key.rectTransform.localScale=item.Value.Scale;
            }
            textDensity.Clear();
            lastWidth=root.rect.width;lastHeight=root.rect.height;
            float w=lastWidth,h=lastHeight;
            if(w<1||h<1)return;
            // The real HÉROES destination returns to the canonical top
            // navigation whenever training follows a preparation screen.
            if(CurrentDestination==Destination.Training)
            {
                if(heroesButton.transform.parent!=header)
                    heroesButton.transform.SetParent(header,false);
                if(back.transform.parent!=footer)
                    back.transform.SetParent(footer,false);
                var backText=back.GetComponentInChildren<RoyalText>(true);
                if(backText)backText.Put("VOLVER A LA CIUDAD");
            }
            bool landscape=w>h;
            // Production RoyalScaler matches height; native portrait probes
            // historically matched width. Normalize only this room so both
            // use the same 800-unit design and real physical text sizes.
            compactLandscape=landscape&&w/h>=1.5f&&
                h*(Hud.GetComponentInParent<Canvas>()?.scaleFactor??1f)<650f;
            // Near-square windows still use the authored 900-unit landscape
            // room. The global 600-unit phone scale otherwise narrows its
            // heading to two clipped lines at 554x542. Compact wide phones
            // retain their dedicated 600-unit layout.
            float roomScale=landscape?(compactLandscape?h/600f:h/900f):Mathf.Min(1f,w/800f);
            w/=roomScale;h/=roomScale;
            layoutRoot.anchorMin=layoutRoot.anchorMax=layoutRoot.pivot=new Vector2(.5f,.5f);
            layoutRoot.anchoredPosition=Vector2.zero;
            layoutRoot.sizeDelta=new Vector2(w,h);
            layoutRoot.localScale=Vector3.one*roomScale;
            foreach(var button in root.GetComponentsInChildren<Button>(true))
                foreach(var label in button.GetComponentsInChildren<RoyalText>(true))label.fontSize=17;
            float canvasScale=(Hud.GetComponentInParent<Canvas>()?.scaleFactor??1f)*roomScale;
            Rect area=Screen.safeArea;
            float insetLeft=Screen.width>0?area.xMin/Mathf.Max(.01f,canvasScale):0;
            float insetRight=Screen.width>0?(Screen.width-area.xMax)/Mathf.Max(.01f,canvasScale):0;
            float side=Mathf.Max(18,w*.027f);
            float leftSide=Mathf.Max(side,insetLeft+12),rightSide=Mathf.Max(side,insetRight+12);
            float usable=w-leftSide-rightSide;
            float safeTop=Screen.height>0?(Screen.height-area.yMax)/Mathf.Max(.01f,canvasScale):0;
            float safeBottom=Screen.height>0?area.yMin/Mathf.Max(.01f,canvasScale):0;
            float top=Mathf.Max(Mathf.Max(10,h*.024f),safeTop+8);
            float bottom=Mathf.Max(Mathf.Max(10,h*.024f),safeBottom+8);
            float headerH=landscape?Mathf.Clamp(h*.205f,88,95):196;
            float footH=landscape?Mathf.Clamp(h*.21f,70,92):Mathf.Clamp(h*.155f,102,132);
            float bodyY=top+headerH+8;
            float bodyH=Mathf.Max(120,h-bodyY-footH-bottom-8);
            float gap=landscape?Mathf.Clamp(w*.018f,12,25):10;
            Place(header,leftSide,top,usable,headerH);
            if(landscape)
            {
                float lw=(usable-gap)*.49f;
                Place(left,leftSide,bodyY,lw,bodyH);
                Place(right,leftSide+lw+gap,bodyY,usable-lw-gap,bodyH);
            }
            else
            {
                // The old 48/52 split starved the six source-bound metrics
                // in narrow portrait and clipped their two-line labels.
                float lh=(bodyH-gap)*(CurrentDestination==Destination.March?.40f:.48f);
                Place(left,leftSide,bodyY,usable,lh);
                Place(right,leftSide,bodyY+lh+gap,usable,bodyH-lh-gap);
            }
            Place(footer,leftSide,h-bottom-footH,usable,footH);
            float hw=header.rect.width;
            // Keep the destination discoverable while its narrative prerequisite is locked.
            // Interactability and both destination guards still enforce Lyra recruitment.
            heroesButton.gameObject.SetActive(HeroesRequested!=null&&CanOpenHeroes!=null&&CanOpenHeroes());
            heroesButton.interactable=HeroesRequested!=null&&(CanOpenHeroes==null||CanOpenHeroes());
            var heroesCaption=heroesButton.GetComponentInChildren<RoyalText>();
            if(heroesCaption){heroesCaption.Put(heroesButton.interactable?"HÉROES":"HÉROES\nRecluta a Lyra");heroesCaption.fontSize=heroesButton.interactable?18:14;}
            Place(heroesButton.transform as RectTransform,hw*.50f,landscape?7:9,hw*.19f,landscape?52:60);
            Place(heading.rectTransform,landscape?14:15,7,hw*.47f,landscape?40:37);
            Place(subheading.rectTransform,landscape?14:15,landscape?49:47,hw*.47f,26);
            Place(switchDestination.transform as RectTransform,hw*.71f,landscape?4:7,hw*.27f,landscape?30:34);
            Place(chapterAction.transform as RectTransform,hw*.71f,landscape?36:43,hw*.27f,landscape?27:31);
            float uw=left.rect.width,uh=left.rect.height;
            Place(unitTitle.rectTransform,landscape?15:18,landscape?7:18,uw*.61f,landscape?32:40);
            Place(tierButton.transform as RectTransform,uw*.64f,landscape?7:18,uw*.33f,landscape?32:40);
            Place(unitDetail.rectTransform,landscape?15:18,landscape?46:69,uw-35,landscape?42:60);
            // New controls stay entirely in existing left pane; never allocate a second
            // canvas. These are functional placements, NOT final visual approval.
            float heroY=landscape?Mathf.Min(100,uh*.31f):
                Mathf.Min(CurrentDestination==Destination.March?68f:90f,uh*.31f);
            float slotW=(uw-30-12)/3f;
            for(int i=0;i<3;i++)
                Place(heroSlotButtons[i].transform as RectTransform,
                    15+i*(slotW+6),heroY,slotW,landscape?37:32);
            float percentY=Mathf.Min(heroY+42,Mathf.Max(48,uh-110));
            Place(percentModeButton.transform as RectTransform,
                15,percentY,uw-30,landscape?29:42);
            float qy=landscape?Mathf.Max(90,uh-95):
                uh-(CurrentDestination==Destination.March?112:129);
            Place(quantityRow,landscape?14:20,qy,uw-(landscape?28:40),landscape?39:48);
            float qw=quantityRow.rect.width;
            float ctrl=landscape?43:50;
            Place(minus.transform as RectTransform,0,0,ctrl,landscape?39:48);
            Place(plus.transform as RectTransform,qw-ctrl,0,ctrl,landscape?39:48);
            Place(selectedText.rectTransform,ctrl+8,0,qw-2*(ctrl+8),landscape?39:48);
            Place(slider.transform as RectTransform,landscape?19:25,uh-(landscape?21:45),uw-(landscape?38:50),landscape?14:19);
            float rw=right.rect.width,rh=right.rect.height;
            // March capacity/hero/global slots add five live lines. Allocate their
            // actual text height rather than clipping them into the old three-line box.
            float statusH=landscape?Mathf.Min(CurrentDestination==Destination.March?118f:90f,rh*.44f):
                Mathf.Min(CurrentDestination==Destination.March?132f:108f,rh*.40f);
            Place(summary.rectTransform,landscape?14:19,landscape?10:18,rw-(landscape?28:38),
                rh-statusH-(landscape?18:22));
            Place(status.rectTransform,landscape?14:19,rh-statusH-4,rw-(landscape?28:38),statusH);
            Place(trainingProgress,landscape?21:23,rh-statusH-(landscape?44:49),
                rw-(landscape?42:46),13);
            float fw=footer.rect.width;
            Place(feedback.rectTransform,14,4,fw-28,landscape?20:25);
            float bw=Mathf.Max(90,(fw-42)*.48f);
            float by=landscape?25:footH-82;
            Place(back.transform as RectTransform,12,by,bw,landscape?42:76);
            Place(action.transform as RectTransform,fw-12-bw,by,bw,landscape?42:76);
            // Crónica Real: a military manuscript must be read without zoom,
            // including genuine counts, costs and countdowns on landscape.
            // The earlier 12-13pt landscape type was effectively illegible.
            heading.fontSize=landscape?Mathf.RoundToInt(Mathf.Clamp(h*.064f,23,29)):24;
            subheading.fontSize=landscape?15:16;
            unitTitle.fontSize=landscape?23:25;
            unitDetail.fontSize=landscape?16:18;
            selectedText.fontSize=landscape?24:25;
            summary.fontSize=landscape?Mathf.RoundToInt(Mathf.Clamp(h*.046f,17,23)):19;
            status.fontSize=landscape?15:16;
            actionLabel.fontSize=landscape?16:17;
            switchLabel.fontSize=landscape?15:16;
            feedback.fontSize=landscape?14:15;
            if(!landscape)
            {
                // Two independent header rows: long Spanish titles must never
                // wrap into the subtitle or underneath navigation controls.
                Place(heading.rectTransform,15,8,hw-30,44);
                Place(subheading.rectTransform,15,58,hw-30,38);
                float navWidth=(hw-42)/3f;
                Place(heroesButton.transform as RectTransform,12,110,navWidth,72);
                Place(switchDestination.transform as RectTransform,21+navWidth,110,navWidth,72);
                Place(chapterAction.transform as RectTransform,30+2*navWidth,110,navWidth,72);
                heading.fontSize=32;
                switchLabel.fontSize=14;
                chapterActionLabel.fontSize=14;
            }
            if(compactLandscape)
            {
                Place(switchDestination.transform as RectTransform,hw*.71f,4,hw*.27f,34);
                Place(chapterAction.transform as RectTransform,hw*.71f,42,hw*.27f,34);
            }
            ReflowApprovedSurfaces(leftSide,top,usable,bodyY,bodyH,gap,landscape);
            ApplyMilitaryComposition(w,h,leftSide,rightSide,top,bottom,landscape);
            if(CurrentDestination==Destination.March)
                ApplyStrictMarchReference(w,h,leftSide,rightSide,top,bottom,landscape);
            if(!landscape)
            {
                // Portrait captures use 800 canvas units: 26 units remain
                // readable at 390 px. Keep the same live controls and art.
                foreach(var label in root.GetComponentsInChildren<RoyalText>(true))
                    label.fontSize=Mathf.Max(26,label.fontSize);
                if(CurrentDestination!=Destination.Training)
                    Place(feedback.rectTransform,14,4,fw-28,44);
            }
            if(compactLandscape)
            {
                foreach(var label in layoutRoot.GetComponentsInChildren<RoyalText>(true))
                {
                    label.fontSize=Mathf.Max(20,label.fontSize);
                    var r=label.rectTransform;
                    textDensity[label]=new TextDensity{Font=label.fontSize,Size=r.sizeDelta,Scale=r.localScale};
                    var size=r.rect.size;
                    label.fontSize=Mathf.CeilToInt(label.fontSize*roomScale);
                    r.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,size.x*roomScale);
                    r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,size.y*roomScale);
                    r.localScale/=roomScale;
                }
            }
            marchInkLayoutDirty=true;

        }
        // Reference-led composition: the character occupies the courtyard, while
        // only the actual order controls receive a compact material surface.
        // No domain command, price, clock, save or troop availability is replaced.
        void ApplyMilitaryComposition(float w,float h,float x,float insetRight,float top,float bottom,bool wide)
        {
            bool training=CurrentDestination==Destination.Training;
            trainingEnvironment.gameObject.SetActive(training);
            marchEnvironment.gameObject.SetActive(!training);
            marchHeadingSurface.gameObject.SetActive(!training);
            marchTroopSurface.gameObject.SetActive(!training);
            if(marchTroopChapter)marchTroopChapter.gameObject.SetActive(!training);
            if(marchReferencePreview)marchReferencePreview.gameObject.SetActive(false);
            if(marchReferenceSummaryPaper)
                marchReferenceSummaryPaper.gameObject.SetActive(!training);
            // The approved March header has no Training toggle. Retain that
            // existing destination in its canonical Training/UNIDADES route.
            switchDestination.gameObject.SetActive(training);
            foreach(var pane in new[]{header,left,right,footer})
            {
                paneSurfaces[pane].enabled=pane==header||pane==right;
            }
            // Structural finish: one integrated order rather than three
            // independently floating cards, all data remains live.
            trainingOrderBoard.gameObject.SetActive(training);
            trainingOrderChapter.gameObject.SetActive(training);
            trainingIdentityCard.gameObject.SetActive(training);
            var identityPaper=trainingIdentityCard.GetComponent<Image>();
            bool fieldCaption = training && true;
            if(identityPaper)identityPaper.color=fieldCaption
                ? new Color(.22f,.26f,.26f,.91f) : new Color(.91f,.84f,.70f,.86f);
            if(training)
            {
                paneSurfaces[right].enabled=false;
            }
            summary.color=Ivory;
            status.color=Muted;
            unitTitle.color=training && !fieldCaption?new Color(.12f,.10f,.075f):Ivory;
            unitDetail.color=training && !fieldCaption?new Color(.22f,.18f,.13f):Muted;
            action.transform.SetParent(training?right:footer,false);
            for(int i=0;i<marchMetricCards.Length;i++)
                marchMetricCards[i].gameObject.SetActive(!training);
            marchSummaryBacking.gameObject.SetActive(!training);
            marchStatusBacking.gameObject.SetActive(!training);
            if(!training)
            {
                // Two-column heraldic information cards anchor the approved
                // military order composition. Real summary remains as a compact
                // header, real capacity/availability as a separate footer.
                var rw=right.rect.width;
                var rh=right.rect.height;
                float metricPad=wide?17f:20f;
                float cardGap=8f;
                float topCard=wide?52f:58f;
                // Portrait uses three columns and two rows: the source-approved
                // army overview is a compact band rather than three tiny rows.
                // Preserve a genuine readable status footer at both ratios.
                int cols=wide?2:3;
                int rows=wide?3:2;
                float statusReserve=wide?Mathf.Max(78f,rh*.24f):120f;
                float cardH=Mathf.Max(64,(rh-topCard-statusReserve-22f-cardGap*(rows-1))/rows);
                float cardW=(rw-metricPad*2-cardGap*(cols-1))/cols;
                Place(marchSummaryBacking,metricPad-4,6,rw-2*metricPad+8,wide?45:49);
                Place(summary.rectTransform,metricPad,10,rw-2*metricPad,wide?36:42);
                summary.fontSize=wide?23:25;
                for(int i=0;i<marchMetricCards.Length;i++)
                {
                    float xx=metricPad+(i%cols)*(cardW+cardGap);
                    float yy=topCard+(i/cols)*(cardH+cardGap);
                    Place(marchMetricCards[i],xx,yy,cardW,cardH);
                    Place(marchMetricValues[i].rectTransform,7,4,cardW-14,cardH-8);
                    marchMetricValues[i].fontSize=wide?18:21;
                }
                float statusY=topCard+rows*cardH+(rows-1)*cardGap+8;
                Place(marchStatusBacking,metricPad-4,statusY-5,
                    rw-2*metricPad+8,Mathf.Max(30,rh-statusY+1));
                Place(status.rectTransform,metricPad,statusY,rw-2*metricPad,
                    Mathf.Max(24,rh-statusY-10));
                status.fontSize=wide?16:18;
                paneSurfaces[right].enabled=false; // no huge opaque blue backdrop
                return;
            }
            tierButton.transform.SetParent(right,false);
            float width=w-x-insetRight;
            float hh=wide?86:188;
            float foot=wide?54:90;
            float bodyY=top+hh+12, bodyH=h-bodyY-bottom-foot;
            Place(header,x,top,width,hh);
            Place(heading.rectTransform,16,8,width*.48f,40);
            Place(subheading.rectTransform,16,56,width*.48f,26);
            if(!wide)
            {
                float inset=28f;
                float titleTop=20f;
                Place(heading.rectTransform,inset,titleTop,width-2*inset,40);
                Place(subheading.rectTransform,inset,59,width-2*inset,32);
                float n=(width-48)/3;
                if(!heroesButton.gameObject.activeSelf)
                {
                    float pair=(width-3*inset)*.5f;
                    Place(switchDestination.transform as RectTransform,inset,100f,pair,70f);
                    Place(chapterAction.transform as RectTransform,2*inset+pair,100f,pair,70f);
                }
                else
                {
                    Place(heroesButton.transform as RectTransform,12,99,n,76);
                    Place(switchDestination.transform as RectTransform,24+n,99,n,76);
                    Place(chapterAction.transform as RectTransform,36+2*n,99,n,76);
                }
            }
            // The approved composition places a full-height archer on the
            // courtyard floor and the order below the unit identity at right.
            // Narrow portrait keeps those same layers, stacking only the order.
            float portraitOrderH=Mathf.Min(485f,bodyH*.47f);
            float artH=wide?bodyH:bodyH-portraitOrderH-12;
            Place(left,x,bodyY,wide?width*.54f:width,artH);
            float floorMargin=!wide ? artH*.095f : 0f;
            float archerH=Mathf.Min(artH-floorMargin, (wide?width*.51f:width*.65f)*1.5f);
            float archerW=archerH/1.5f;
            PlaceArcher(width*(wide?.10f:.09f),artH-archerH-floorMargin,archerW,archerH);
            float rosterW=wide?Mathf.Clamp(width*.15f,156f,180f):184f;
            float rosterH=wide?Mathf.Min(155f,artH*.30f):164f;
            bool sideRoster=!wide;
            if(sideRoster){rosterW=width*.32f;rosterH=Mathf.Min(86f,artH*.17f);}
            float rosterTop=sideRoster?artH*.37f:artH*.15f;
            for(int i=0;i<2;i++)
            {
                Place((RectTransform)trainingTierChoices[i].transform,
                    sideRoster?width*.64f:8f,rosterTop+i*(rosterH+11f),rosterW,rosterH);
                // Oversized, transparently clipped upper bust: no old
                // screenshot pixels or dark box inside the aperture.
                Place(trainingTierPortraits[i].rectTransform,
                    -7f,-9f,sideRoster?Mathf.Min(rosterW*.29f,rosterH):rosterW+14f,rosterH-24f);
                Place(trainingTierLabels[i].rectTransform,
                    5f,sideRoster?0f:rosterH-(wide?68f:100f),rosterW-10f,sideRoster?rosterH:wide?64f:96f);
                trainingTierLabels[i].fontSize=sideRoster?24:wide?17:18;
            }
            // The label is a physically bounded parchment nameplate, not
            // dark letters placed on an unpredictable bright sky.
            var identityParent=wide?layoutRoot:left;
            unitTitle.rectTransform.SetParent(identityParent,false);
            unitDetail.rectTransform.SetParent(identityParent,false);
            trainingIdentityCard.SetParent(identityParent,false);
            float titleX=wide?
                x+width*(compactLandscape?.36f:.57f):width*.59f;
            float titleW=wide?width*(compactLandscape?.185f:.385f):
                width*.38f;
            float titleY=wide?bodyY+11f:artH*.045f;
            // Put the field note against the bottom of the yard. Keep the
            // archery targets and the face unobstructed in portrait.
            if (sideRoster) titleY=artH-143f;
            float titleHeight=wide?45f:52f;
            float detailY=titleY+titleHeight+5f;
            float detailHeight=wide?91f:64f;
            Place(unitTitle.rectTransform,titleX,titleY,titleW,titleHeight);
            Place(unitDetail.rectTransform,titleX,detailY,titleW,detailHeight);
            Place(trainingIdentityCard,titleX-11f,titleY-10f,
                titleW+22f,titleHeight+detailHeight+26f);
            trainingIdentityCard.SetAsFirstSibling();
            unitTitle.fontSize=wide?26:29;
            unitDetail.fontSize=wide?19:24;
            float orderW=wide?width*.44f:width;
            float orderH=wide?(compactLandscape?bodyH:Mathf.Min(bodyH,Mathf.Max(390,bodyH*.60f))):portraitOrderH;
            Place(right,wide?x+width-orderW:x,wide?bodyY+bodyH-orderH:bodyY+artH+12,orderW,orderH);
            float pad=wide?20f:26f;
            float qh=wide?Mathf.Min(43f,orderH*.13f):68f;
            float qy=wide?Mathf.Max(37f,orderH*.105f):43f;
            float sliderY=qy+qh+(wide?8f:10f);
            float summaryY=sliderY+(wide?21f:31f);
            float summaryH=wide?Mathf.Clamp(orderH*.15f,43f,65f):72f;
            float tierY=summaryY+summaryH+7f;
            float tierH=wide?34f:49f;
            float trainingStatusY=tierY+tierH+6f;
            float actionY=orderH-(wide?63f:86f);
            float statusH=Mathf.Max(35f,actionY-trainingStatusY-8f);
            Place(trainingOrderBoard,2f,0f,orderW-4f,orderH);
            trainingOrderBoard.SetAsFirstSibling();
            Place(trainingOrderChapter.rectTransform,
                pad,5f,orderW-pad*2f,wide?29f:40f);
            trainingOrderChapter.fontSize=wide?20:27;
            Place(quantityRow,pad,qy,orderW-pad*2f,qh);
            Place(slider.transform as RectTransform,
                pad+7f,sliderY,orderW-pad*2f-14f,wide?16f:22f);
            Place(summary.rectTransform,pad,summaryY,
                orderW-pad*2f,summaryH);
            Place(tierButton.transform as RectTransform,
                pad,tierY,orderW-pad*2f,tierH);
            Place(status.rectTransform,pad,trainingStatusY,orderW-pad*2f,statusH);
            Place(trainingProgress,pad,trainingStatusY-11f,orderW-pad*2f,7f);
            Place(action.transform as RectTransform,pad,
                actionY,orderW-pad*2f,wide?52f:78f);
            summary.fontSize=wide?21:30;
            status.fontSize=wide?16:23;
            actionLabel.fontSize=wide?18:25;
            float qw=quantityRow.rect.width;
            Place(minus.transform as RectTransform,0,0,qh,qh);
            Place(plus.transform as RectTransform,qw-qh,0,qh,qh);
            Place(selectedText.rectTransform,qh+4,0,qw-2*qh-8,qh);
            Place(footer,x,h-bottom-foot,width,foot);
            Place(back.transform as RectTransform,0,8,wide?width*.30f:width*.40f,foot-12);
            Place(feedback.rectTransform,wide?width*.32f:width*.43f,8,wide?width*.68f:width*.57f,foot-12);
            if(!wide)
            {
                // The courtyard must share the character's viewport. Fitting it
                // to the entire tall phone put its floor underneath the order,
                // leaving the otherwise bottom-aligned character in the sky.
                trainingSceneryWindow.SetParent(left,false);
                trainingSceneryWindow.anchorMin=Vector2.zero;
                trainingSceneryWindow.anchorMax=Vector2.one;
                trainingSceneryWindow.offsetMin=trainingSceneryWindow.offsetMax=Vector2.zero;
                trainingSceneryWindow.gameObject.SetActive(true);
                trainingEnvironment.rectTransform.SetParent(trainingSceneryWindow,false);
            }
            else
            {
                trainingEnvironment.rectTransform.SetParent(root,false);
                trainingSceneryWindow.gameObject.SetActive(false);
                trainingEnvironment.rectTransform.SetSiblingIndex(Mathf.Max(0,layoutRoot.GetSiblingIndex()-1));
            }
            // Legacy floating boxes deliberately remain disabled. All
            // material is owned by the one continuous order board.
            // Explicit stacking retains live controls above source surfaces.
            approvedArcher.rectTransform.SetAsFirstSibling();
            trainingContact.SetAsFirstSibling();
            if(!wide)trainingSceneryWindow.SetAsFirstSibling();
        }


        // Reference-first *macroscopic* composition, not an additional
        // full-screen backdrop. Portrait matches the owner's approved bands:
        // top navigation / three heroes / actual troop order / summary and
        // scenic inset / confirm. Landscape preserves their reading order
        // without losing the true count, percent or three-march controls.
        void ApplyStrictMarchReference(float w,float h,float x,float insetRight,
            float top,float bottom,bool wide)
        {
            float width=w-x-insetRight;
            bool compact=compactLandscape;
            float headingH=wide?(compact?86f:91f):110f;
            float footerH=wide?(compact?65f:70f):100f;
            float bodyY=top+headingH+8f;
            float bodyH=Mathf.Max(240f,h-bodyY-footerH-bottom-10f);
            float gap=wide?Mathf.Clamp(width*.015f,10f,22f):12f;
            Place(header,x,top,width,headingH);
            Place(footer,x,h-footerH-bottom,width,footerH);

            // One continuous Crónica Real header as the approved sheet.
            // Reference back arrow belongs in the upper-left corner; the
            // confirm command is the sole primary action on the lower edge.
            if(back.transform.parent!=header)
                back.transform.SetParent(header,false);
            var returnLabel=back.GetComponentInChildren<RoyalText>(true);
            if(returnLabel)returnLabel.Put("‹");
            Place((RectTransform)back.transform,8f,9f,64f,headingH-18f);
            if(returnLabel)returnLabel.fontSize=38;
            float headerTextW=width-105f;
            Place(heading.rectTransform,87f,6f,
                headerTextW,wide?40f:48f);
            Place(subheading.rectTransform,87f,wide?51f:56f,
                headerTextW,wide?24f:32f);
            heading.fontSize=wide?(compact?25:29):32;
            subheading.fontSize=wide?16:19;
            // No extra action is allowed to collide with the full, real
            // "PREPARACIÓN DE MARCHA" heading or its contextual subtitle.
            switchDestination.gameObject.SetActive(false);
            chapterAction.gameObject.SetActive(false);

            float leftW=wide?(width-gap)*.58f:width;
            float rightW=wide?width-leftW-gap:width;
            float heroH=wide?bodyH*.53f:bodyH*.36f;
            float troopH=wide?bodyH-heroH:bodyH*.30f;
            float summaryH=wide?bodyH:bodyH-heroH-troopH-gap;
            Place(left,x,bodyY,leftW,heroH+troopH);
            Place(right,wide?x+leftW+gap:x,
                wide?bodyY:bodyY+heroH+troopH+gap,rightW,summaryH);
            float lw=left.rect.width;
            float lh=left.rect.height;

            // The owner's three vertical character cards own the top third;
            // they remain exactly three. The third stays narratively locked.
            float heroTitleH=wide?56f:54f;
            Place(marchHeadingSurface,7f,2f,lw-14f,heroTitleH);
            Place(unitTitle.rectTransform,17f,5f,lw*.61f,heroTitleH-8f);
            unitTitle.fontSize=wide?23:30;
            unitTitle.alignment=TextAnchor.MiddleLeft;
            heroesButton.transform.SetParent(left,false);
            Place((RectTransform)heroesButton.transform,
                lw*.67f,5f,lw*.30f,heroTitleH-8f);
            heroSlotLabels[0].alignment=TextAnchor.MiddleCenter;
            float cardTop=heroTitleH+7f;
            float cardHeight=Mathf.Max(83f,heroH-cardTop-6f);
            float cardGap=Mathf.Clamp(lw*.010f,5f,11f);
            float cardW=(lw-24f-cardGap*2f)/3f;
            bool commandRoster=!wide;
            for(int i=0;i<3;i++)
            {
                var card=(RectTransform)heroSlotButtons[i].transform;
                Place(card,12f+i*(cardW+cardGap),cardTop,cardW,cardHeight);
                var source=approvedHeroes[i].sprite;
                if(commandRoster)
                {
                    // The commander occupies the main card. Support and the locked
                    // slot retain independent buttons on a two-row duty roster.
                    float commandWidth=(lw-24f-cardGap)*.53f;
                    bool leader=i==0;
                    float supportHeight=(cardHeight-cardGap)*.5f;
                    float slotWidth=leader?commandWidth:lw-24f-cardGap-commandWidth;
                    float slotHeight=leader?cardHeight:supportHeight;
                    Place(card,leader?12f:12f+commandWidth+cardGap,
                        cardTop+(i==2?supportHeight+cardGap:0f),slotWidth,slotHeight);
                    float labelH=leader?Mathf.Clamp(slotHeight*.18f,46f,65f):slotHeight-12f;
                    float artW=leader?slotWidth-12f:Mathf.Min(slotHeight-14f,slotWidth*.41f);
                    float artH=leader?slotHeight-labelH-8f:slotHeight-14f;
                    Place(heroPortraitViewports[i],6f,6f,artW,artH);
                    float aspect=source?source.rect.width/Mathf.Max(1f,source.rect.height):1f;
                    float portraitWidth=leader?Mathf.Max(artW,artH*aspect):Mathf.Min(artW,artH*aspect);
                    float portraitHeight=portraitWidth/aspect;
                    // The leader fills the card. Crop the lower armour first so the brow
                    // and crown remain visible, including on short portrait viewports.
                    float portraitTop=leader?0f:(artH-portraitHeight)*.5f;
                    Place(approvedHeroes[i].rectTransform,(artW-portraitWidth)*.5f,
                        portraitTop,portraitWidth,portraitHeight);
                    Place(heroSlotLabels[i].rectTransform,leader?6f:artW+12f,
                        leader?slotHeight-labelH:6f,leader?slotWidth-12f:slotWidth-artW-18f,labelH);
                    heroSlotLabels[i].fontSize=leader?30:24;
                    heroSlotLabels[i].alignment=leader?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
                    continue;
                }
                float ratio=source?source.rect.width/Mathf.Max(1f,source.rect.height):.82f;
                if(compact)
                {
                    // Compact landscape: keep complete portrait at left, text
                    // at right. The name band cannot cover the model's face.
                    float apW=cardW*.44f-9f,apH=cardHeight-12f;
                    Place(heroPortraitViewports[i],5f,6f,apW,apH);
                    float imgW=Mathf.Min(apW-5f,apH*ratio);
                    float imgH=imgW/Mathf.Max(.1f,ratio);
                    Place(approvedHeroes[i].rectTransform,(apW-imgW)*.5f,
                        (apH-imgH)*.5f,imgW,imgH);
                    Place(heroSlotLabels[i].rectTransform,cardW*.46f,7f,
                        cardW*.51f,cardHeight-14f);
                    heroSlotLabels[i].fontSize=20;
                }
                else
                {
                    float nameH=wide?Mathf.Clamp(cardHeight*.23f,54f,68f):
                        Mathf.Clamp(cardHeight*.24f,55f,78f);
                    float apH=cardHeight-nameH-12f,apW=cardW-12f;
                    Place(heroPortraitViewports[i],6f,5f,apW,apH);
                    float imgW=!wide ? Mathf.Min(apW*1.17f,apH*ratio) : Mathf.Min(apW-8f,apH*ratio);
                    float imgH=imgW/Mathf.Max(.1f,ratio);
                    Place(approvedHeroes[i].rectTransform,(apW-imgW)*.5f,
                        (apH-imgH)*(wide?.5f:.25f),imgW,imgH);
                    Place(heroSlotLabels[i].rectTransform,6f,apH+7f,
                        cardW-12f,nameH);
                    heroSlotLabels[i].fontSize=wide?20:27;
                }
                heroSlotLabels[i].alignment=TextAnchor.MiddleCenter;
                heroSlotLabels[i].verticalOverflow=VerticalWrapMode.Truncate;
            }

            // T1/T2 only. One active roster portrait and the existing real
            // T1/T2 selector, quantities and slider. No fictitious reference
            // paladins, mages, third troop family or victory percentages.
            float troopTop=heroH+4f;
            Place(marchTroopSurface,7f,troopTop,lw-14f,troopH-9f);
            Place(marchTroopChapter.rectTransform,19f,troopTop+5f,
                lw-38f,wide?34f:43f);
            marchTroopChapter.fontSize=wide?22:29;
            marchTroopChapter.gameObject.SetActive(true);
            float troopPicW=wide?lw*.25f:lw*.30f;
            float picY=troopTop+(wide?46f:53f);
            float picH=Mathf.Max(55f,troopH-(wide?54f:62f));
            Place(approvedTroopRow.rectTransform,13f,picY,troopPicW,picH);
            float orderX=troopPicW+23f;
            float orderW=Mathf.Max(120f,lw-orderX-14f);
            float orderY=troopTop+(wide?43f:52f);
            float orderH=Mathf.Max(95f,troopH-(wide?49f:58f));
            float descH=Mathf.Clamp(orderH*.20f,30f,wide?46f:65f);
            Place(unitDetail.rectTransform,orderX,orderY,orderW,descH);
            unitDetail.fontSize=wide?(compact?17:18):24;
            Place(tierButton.transform as RectTransform,orderX,
                orderY+descH+4f,orderW,wide?36f:Mathf.Min(60f,orderH*.20f));
            float selectorsY=orderY+descH+4f+(wide?40f:Mathf.Min(64f,orderH*.20f))+5f;
            float selectorsH=Mathf.Clamp(orderH*.26f,wide?40f:56f,wide?54f:83f);
            // The live quantity owns more width than the mode switch in Corona portrait.
            // Preserve the two existing actions and their relative order.
            float quantityW=orderW*(wide?.53f:.58f);
            float percentW=orderW-quantityW-8f;
            Place(percentModeButton.transform as RectTransform,
                orderX,selectorsY,percentW,selectorsH);
            Place(quantityRow,orderX+percentW+8f,selectorsY,quantityW,selectorsH);
            float buttonW=Mathf.Min(selectorsH*.85f,quantityW*.29f);
            if(!wide)
                buttonW=Mathf.Min(buttonW,Mathf.Max(1f,(quantityW-48f-6f)*.5f));
            Place(minus.transform as RectTransform,0f,0f,buttonW,selectorsH);
            Place(plus.transform as RectTransform,quantityW-buttonW,0f,buttonW,selectorsH);
            Place(selectedText.rectTransform,buttonW+3f,0f,
                !wide?
                    Mathf.Max(1f,quantityW-2f*buttonW-6f):
                    Mathf.Max(36f,quantityW-2f*buttonW-6f),selectorsH);
            selectedText.fontSize=wide?21:27;
            percentModeLabel.fontSize=wide?16:25;
            // Preserve the original interactive rectangles. Give the caption
            // (which never receives raycasts) the available interior on roomy
            // landscape only; restore the standard inset in all other rooms.
            var modeInk=percentModeLabel.rectTransform;
            modeInk.offsetMin=wide&&!compact?new Vector2(4f,0f):new Vector2(6f,3f);
            modeInk.offsetMax=wide&&!compact?new Vector2(-4f,0f):new Vector2(-6f,-3f);
            float sliderY=selectorsY+selectorsH+(wide?8f:11f);
            Place(slider.transform as RectTransform,orderX+8f,sliderY,
                orderW-16f,wide?16f:22f);

            // Summary is a manuscript, not six giant independent blue tiles.
            // Keep all six authoritative values, compress them into a real
            // typographic scorecard with no duplicate information surfaces.
            float rw=right.rect.width,rh=right.rect.height;
            bool showInset=!wide && rw>=360f && rh>=165f;
            // On a portrait handset leave the full manuscript width for six
            // attribute values. The vignette repeats the selected formation.
            if(!wide) showInset=false;
            float insetW=showInset?rw*.30f:0f;
            float statsW=showInset?rw-insetW-12f:rw;
            Place(marchSummaryBacking,5f,3f,statsW-10f,wide?43f:49f);
            Place(summary.rectTransform,14f,9f,statsW-28f,wide?34f:40f);
            summary.fontSize=wide?(compact?19:22):25;
            if(marchReferenceSummaryPaper)
            {
                marchReferenceSummaryPaper.gameObject.SetActive(true);
                Place(marchReferenceSummaryPaper.rectTransform,
                    5f,2f,statsW-10f,rh-4f);
                marchReferenceSummaryPaper.transform.SetAsFirstSibling();
            }
            summary.alignment=TextAnchor.MiddleLeft;
            float tilesTop=wide?53f:59f;
            // Keep the six live values in the existing manuscript. On portrait,
            // three columns give each two-line metric more vertical room.
            int cols=!wide && statsW>=600f?3:2;
            int rows=6/cols;
            float tileGap=wide?4f:6f;
            float tileW=(statsW-22f-(cols-1)*tileGap)/cols;
            // Preserve a separate bottom area for the canonical status (or its
            // existing information action). Never let forced minimum tile
            // heights run through that area's top edge.
            float requestedStatusH=wide?Mathf.Max(78f,rh*.27f):Mathf.Max(135f,rh*.32f);
            float minMetricRow=wide?34f:60f;
            float availableStatusH=rh-tilesTop-11f-(rows-1)*tileGap-rows*minMetricRow;
            float statusH=Mathf.Clamp(requestedStatusH,43f,Mathf.Max(43f,availableStatusH));
            // Do not pretend a zero/negative label is a readable cell. The
            // native viewport gate must still reject any geometry too short for
            // the 26u portrait or existing landscape font floors.
            float tileH=Mathf.Max(5f,
                (rh-tilesTop-statusH-11f-(rows-1)*tileGap)/rows);
            for(int i=0;i<marchMetricCards.Length;i++)
            {
                var card=marchMetricCards[i];
                Place(card,10f+(i%cols)*(tileW+tileGap),
                    tilesTop+(i/cols)*(tileH+tileGap),tileW,tileH);
                // Remove giant decorative dark boxes; retain the real texts.
                var art=card.GetComponentsInChildren<Image>(true);
                foreach(var img in art)if(img.name.StartsWith("Approved source /"))
                    img.enabled=false;
                Place(marchMetricValues[i].rectTransform,5f,2f,tileW-10f,tileH-4f);
                marchMetricValues[i].fontSize=wide?(compact?15:18):31;
                marchMetricValues[i].alignment=TextAnchor.MiddleLeft;
            }
            float statusY=rh-statusH;
            Place(marchStatusBacking,6f,statusY,statsW-12f,statusH-4f);
            Place(status.rectTransform,14f,statusY+4f,
                statsW-28f,statusH-12f);
            status.fontSize=wide?(compact?15:17):29;
            status.alignment=TextAnchor.UpperLeft;
            if(marchReferencePreview)
            {
                marchReferencePreview.gameObject.SetActive(showInset);
                if(showInset)
                {
                    Place(marchReferencePreview,statsW+4f,6f,
                        insetW-8f,rh-12f);
                    Place(marchReferenceScene.rectTransform,6f,6f,
                        insetW-20f,rh-82f);
                    Place(marchReferenceCaption.rectTransform,6f,rh-75f,
                        insetW-20f,65f);
                    marchReferenceCaption.fontSize=18;
                }
            }

            // Reference: one large decisive gold confirmation below the army.
            Place(action.transform as RectTransform,width*.16f,
                footerH*.15f,width*.68f,footerH*.75f);
            actionLabel.fontSize=wide?(compact?17:19):25;
            // Use the ten-unit gutter above the footer so the receipt
            // clears the top edge of the confirmation button in both ratios.
            Place(feedback.rectTransform,12f,footerH*.15f-19f,width-24f,17f);
            feedback.fontSize=wide?14:15;
        }

        void ReflowApprovedSurfaces(float x,float top,float width,float y,float height,float gap,bool wide)
        {
            bool training=CurrentDestination==Destination.Training;
            unitTitle.rectTransform.SetParent(training?right:left,false);
            unitDetail.rectTransform.SetParent(training?right:left,false);
            quantityRow.SetParent(training?right:left,false);
            slider.transform.SetParent(training?right:left,false);
            tierButton.transform.SetParent(training?right:left,false);
            if(training)
            {
                if(!wide)
                {
                    // A portrait phone needs a compact illustration and unit
                    // identity above a full-width order, not two very tall columns.
                    float artH=Mathf.Min(height*.40f,360f);
                    Place(left,x,y,width,artH);
                    Place(right,x,y+artH+gap,width,height-artH-gap);
                    float artW=Mathf.Min(width*.40f,artH*184f/476f);
                    PlaceArcher(18,0,artW,artH);
                    unitTitle.rectTransform.SetParent(left,false);
                    unitDetail.rectTransform.SetParent(left,false);
                    tierButton.transform.SetParent(left,false);
                    float textX=Mathf.Max(width*.43f,artW+36),textW=width-textX-18;
                    Place(unitTitle.rectTransform,textX,24,textW,50);
                    Place(unitDetail.rectTransform,textX,90,textW,116);
                    Place(tierButton.transform as RectTransform,textX,artH-86,textW,72);
                    float rh=right.rect.height;
                    Place(summary.rectTransform,20,20,width-40,260);
                    Place(quantityRow,20,rh*.46f,width-40,88);
                    Place(slider.transform as RectTransform,24,rh*.46f+104,width-48,24);
                    Place(status.rectTransform,20,rh*.70f,width-40,rh*.30f-14);
                    Place(trainingProgress,20,rh*.70f-22,width-40,10);
                    summary.fontSize=18;status.fontSize=16;unitDetail.fontSize=17;
                }
                else
                {
                float artWidth=width*.43f;
                Place(left,x,y,artWidth,height);
                Place(right,x+artWidth+gap,y,width-artWidth-gap,height);
                float portraitWidth=Mathf.Min(artWidth,height*184f/476f);
                PlaceArcher((artWidth-portraitWidth)*.5f,0,portraitWidth,height);
                float rw=right.rect.width;
                Place(unitTitle.rectTransform,14,12,rw-28,34);
                Place(unitDetail.rectTransform,14,50,rw-28,height*.18f);
                Place(tierButton.transform as RectTransform,14,height*.23f,rw-28,34);
                Place(summary.rectTransform,14,height*.33f,rw-28,height*.29f);
                Place(quantityRow,14,height*.64f,rw-28,42);
                Place(slider.transform as RectTransform,20,height*.64f+50,rw-40,18);
                Place(status.rectTransform,14,height*.82f,rw-28,height*.18f-5);
                Place(trainingProgress,14,height*.79f,rw-28,8);
                summary.fontSize=wide?18:16;status.fontSize=wide?14:13;
                unitDetail.fontSize=wide?17:15;
                if(compactLandscape)
                {
                    Place(unitDetail.rectTransform,14,50,rw-28,30);
                    Place(summary.rectTransform,14,height*.33f,rw-28,height*.23f);
                    Place(quantityRow,14,height*.60f,rw-28,68);
                    Place(slider.transform as RectTransform,20,height*.60f+74,rw-40,12);
                    Place(status.rectTransform,14,height*.84f,rw-28,height*.16f-4);
                    Place(trainingProgress,14,height-9,rw-28,5);
                }
                }
            }
            else
            {
                float lw=wide?(width-gap)*.60f:width;
                float lh=wide?height:height*.62f;
                Place(left,x,y,lw,lh);
                Place(right,wide?x+lw+gap:x,wide?y:y+lh+gap,
                    wide?width-lw-gap:width,wide?height:height-lh-gap);
                Place(marchHeadingSurface,8,0,lw-16,wide?38:58);
                Place(unitTitle.rectTransform,14,8,lw-28,wide?30:50);
                // More room for the real troop controls below the hero gallery.
                float cardsY=wide?43:65;
                float cardsH=Mathf.Max(90,lh*(compactLandscape?.35f:wide?.42f:.48f));
                float cardW=(lw-40)/3f;
                for(int i=0;i<3;i++)
                {
                    Place((RectTransform)heroSlotButtons[i].transform,14+i*(cardW+6),cardsY,cardW,cardsH);
                    float portraitH=compactLandscape?Mathf.Max(40,cardsH-70):cardsH*.72f;
                    var portraitSprite=approvedHeroes[i].sprite;
                    float ratio=portraitSprite?portraitSprite.rect.width/Mathf.Max(1f,portraitSprite.rect.height):1f;
                    // Original source always fits wholly inside its own portrait recess.
                    // Avoid pseudo-photographic face crops for both approved heroes.
                    float apertureW=cardW-16;
                    Place(heroPortraitViewports[i],8,6,apertureW,portraitH);
                    float maxW=Mathf.Max(16f,apertureW-8f);
                    float maxH=Mathf.Max(16f,portraitH-6f);
                    float portraitW=Mathf.Min(maxW,maxH*ratio);
                    float portraitHeight=portraitW/Mathf.Max(.1f,ratio);
                    Place(approvedHeroes[i].rectTransform,
                        (apertureW-portraitW)*.5f,
                        (portraitH-portraitHeight)*.5f,portraitW,portraitHeight);
                    Place(heroSlotLabels[i].rectTransform,6,
                        compactLandscape?cardsH-60:cardsH*.73f,
                        cardW-12,compactLandscape?54:cardsH*.26f);
                    heroSlotLabels[i].fontSize=compactLandscape?23:wide?21:23;
                    if(compactLandscape)
                    {
                        // A horizontal phone cannot support a short panoramic
                        // portrait strip: retain the complete original image
                        // beside the actual hero name in the same touch target.
                        float imageAreaW=cardW*.40f,imageAreaH=cardsH-12;
                        Place(heroPortraitViewports[i],6,6,imageAreaW,imageAreaH);
                        float imageW=Mathf.Min(imageAreaW,imageAreaH*ratio),imageH=imageW/ratio;
                        Place(approvedHeroes[i].rectTransform,(imageAreaW-imageW)*.5f,
                            (imageAreaH-imageH)*.5f,imageW,imageH);
                        Place(heroSlotLabels[i].rectTransform,cardW*.45f,8,cardW*.52f,cardsH-16);
                    }
                }
                float rowY=cardsY+cardsH+8;
                // Only the order controls need enamel: expose scenic archer art.
                Place(marchTroopSurface,lw*.31f,rowY-4,lw*.67f,lh-rowY-4);
                Place(approvedTroopRow.rectTransform,14,rowY,lw*.29f,lh-rowY-18);
                // Responsive live order: proportional rows in the actual
                // remaining troop region. No portrait/control collisions and no
                // artificial T3+ troops, fake stat or second inventory.
                float orderSpace=Mathf.Max(140f,lh-rowY-8f);
                float detailH=Mathf.Clamp(orderSpace*.25f,wide?31f:60f,wide?54f:84f);
                float tierH=Mathf.Clamp(orderSpace*.18f,wide?31f:45f,wide?55f:74f);
                float controlY=rowY+orderSpace*.50f;
                float controlH=Mathf.Clamp(orderSpace*.30f,wide?40f:69f,wide?60f:90f);
                Place(unitDetail.rectTransform,lw*.34f,rowY+2f,lw*.63f,detailH);
                Place(tierButton.transform as RectTransform,lw*.34f,rowY+detailH+7f,lw*.63f,tierH);
                Place(percentModeButton.transform as RectTransform,lw*.34f,controlY,
                    lw*(wide?.28f:.24f),controlH);
                Place(quantityRow,lw*(wide?.65f:.61f),controlY,
                    lw*(wide?.32f:.36f),controlH);
                Place(slider.transform as RectTransform,lw*.34f,
                    rowY+orderSpace*.86f,lw*.63f,wide?16f:24f);
                float rw=right.rect.width,rh=right.rect.height;
                Place(summary.rectTransform,14,8,rw-28,rh*.58f);
                Place(status.rectTransform,14,rh*.60f,rw-28,rh*.38f);
                summary.fontSize=wide?18:16;status.fontSize=wide?14:13;
                unitDetail.fontSize=14;
                if(compactLandscape)
                {
                    Place(unitDetail.rectTransform,lw*.34f,rowY,lw*.63f,52);
                    Place(tierButton.transform as RectTransform,lw*.34f,rowY+56,lw*.63f,34);
                    Place(percentModeButton.transform as RectTransform,lw*.34f,rowY+96,lw*.20f,68);
                    Place(quantityRow,lw*.57f,rowY+96,lw*.40f,68);
                    Place(slider.transform as RectTransform,lw*.34f,rowY+174,lw*.63f,10);
                }
            }
            // Quantity buttons remain genuine controls within their moved container.
            float qw=quantityRow.rect.width;
            float control=compactLandscape?68:wide?36:Mathf.Min(88f,quantityRow.rect.height);
            float controlHeight=compactLandscape?68:wide?38:quantityRow.rect.height;
            Place(minus.transform as RectTransform,0,0,control,controlHeight);
            Place(plus.transform as RectTransform,qw-control,0,control,controlHeight);
            Place(selectedText.rectTransform,control+2,0,qw-2*(control+2),controlHeight);
            selectedText.fontSize=wide?20:32;
        }

        static RectTransform TrainingPaper(RectTransform parent,string name,float opacity)
        {
            var r=Rect(name,parent);
            r.gameObject.AddComponent<CanvasRenderer>();
            var paper=r.gameObject.AddComponent<Image>();
            paper.color=new Color(.048f,.075f,.099f,opacity);
            paper.raycastTarget=false;
            // The chapter text, active tier tint and portrait stay on their original
            // objects. Only the outside of the donated military frame is painted.
            var edge=Rect("Military manuscript edge",r);
            edge.anchorMin=Vector2.zero;
            edge.anchorMax=Vector2.one;
            edge.offsetMin=new Vector2(2f,2f);
            edge.offsetMax=new Vector2(-2f,-2f);
            var rim=edge.gameObject.AddComponent<MilitaryFrameImage>();
            rim.Configure(false);
            rim.fillCenter=false;
            rim.raycastTarget=false;
            r.SetAsFirstSibling();
            return r;
        }

        static RectTransform Rect(string name,Transform parent)
        {
            var g=new GameObject(name,typeof(RectTransform));
            g.transform.SetParent(parent,false);
            return (RectTransform)g.transform;
        }
        static RectTransform Frame(string name,RectTransform parent,bool primary)
        {
            var r=Rect(name,parent);
            r.gameObject.AddComponent<CanvasRenderer>();
            var graphic=r.gameObject.AddComponent<MilitaryFrameImage>();
            graphic.Configure(primary);
            graphic.color=Color.white;
            graphic.raycastTarget=false;
            return r;
        }
        static Image MilitarySurface(RectTransform parent,string key)
        {
            var surface=RoyalGoldV41SourceArt.Surface(parent,"ValoriaModular25D/UI/CoronaBrecha/"+key);
            if(!surface.sprite)throw new InvalidOperationException("Missing military donor surface: "+key);
            return surface;
        }
        static Font MilitaryFont(bool heading)
        {
            // Same original bytes as donor FontRoot, retained canonical resource path.
            var font=Resources.Load<Font>("VigiliaArt/Fonts/"+(heading?"CormorantGaramond-SemiBold":"SourceSans3-Semibold"));
            if(!font)throw new InvalidOperationException("Missing military donor font");
            return font;
        }
        static void ApplyDonorFeedback(Selectable control)
        {
            // Exact donor CoronaPresentation.ButtonFeedback; no global Corona switch.
            control.transition=Selectable.Transition.ColorTint;
            var state=control.colors;
            state.normalColor=Color.white;
            state.highlightedColor=new Color32(250,239,213,255);
            state.selectedColor=new Color(.90f,.96f,.93f);
            state.pressedColor=new Color(.74f,.82f,.77f,1f);
            state.disabledColor=new Color(.55f,.57f,.56f,.7f);
            state.fadeDuration=.09f;
            control.colors=state;
        }
        static RoyalText Text(string name,RectTransform parent,int size,Color color,bool bold=false)
        {
            var r=Rect(name,parent);
            r.gameObject.AddComponent<CanvasRenderer>();
            var t=r.gameObject.AddComponent<RoyalText>();
            t.font=MilitaryFont(bold);
            t.fontSize=size;t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            t.color=color;t.raycastTarget=false;
            t.alignment=TextAnchor.UpperLeft;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;
            t.verticalOverflow=VerticalWrapMode.Overflow;
            return t;
        }
        static RoyalButton Button(string name,RectTransform parent,string caption,
            Action click,bool primary,out RoyalText text,bool paintedAction=false)
        {
            var r=paintedAction?Rect(name,parent):Frame(name,parent,primary);
            Graphic graphic=paintedAction?(Graphic)MilitarySurface(r,"action_arcane"):r.GetComponent<MilitaryFrameImage>();
            graphic.raycastTarget=true;
            var button=r.gameObject.AddComponent<RoyalButton>();
            button.targetGraphic=graphic;
            ApplyDonorFeedback(button);
            text=Text("Button label",r,17,Ivory,true);
            text.Put(caption);text.alignment=TextAnchor.MiddleCenter;
            text.rectTransform.anchorMin=Vector2.zero;text.rectTransform.anchorMax=Vector2.one;
            text.rectTransform.offsetMin=new Vector2(6,3);text.rectTransform.offsetMax=new Vector2(-6,-3);
            button.onClick.AddListener(()=>click());
            return button;
        }
        static void Place(RoyalText label,float x,float y,float w,float h)
        {
            Place(label.rectTransform,x,y,w,h);
        }
        static void Place(RectTransform r,float x,float y,float w,float h)
        {
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(Mathf.Max(1,w),Mathf.Max(1,h));
        }
    }
}

