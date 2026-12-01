using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Eldoria.Application;
using Eldoria.Domain;
using Eldoria.Issue186Art;
using Eldoria.UI.RoyalGold;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Eldoria.UI.RoyalGold.V2
{
    // A presentation-only first-use guide for the real, saved I–V journey.
    // Attaches to the existing RoyalHUD; it NEVER creates a Canvas/EventSystem,
    // sends game commands, changes progress, or paints over an untouchable target.
    // The authoritative objective changes only after the real player action.
    [DisallowMultipleComponent]
    public sealed class Issue186FirstUseCoach : MonoBehaviour
    {
        RoyalHUD hud;
        ICommandGateway gateway;
        MonoBehaviour host, vigilia;
        Canvas canvas;
        RectTransform surface;
        Image hand, halo, noteBack;
        Text note;
        float nextRefresh;
        string pulsedTarget="";
        float targetSince;
        // Animate opacity only. The authored fingertip never moves away from
        // the real first-hit contact and the validated rectangle never grows.
        void UpdateHandEmphasis()
        {
            if(!Visible){pulsedTarget="";return;}
            if(pulsedTarget!=TargetId){pulsedTarget=TargetId;targetSince=Time.unscaledTime;}
            float alpha=GuidedTutorialRules.AttentionOpacity(Time.unscaledTime-targetSince);
            var color=hand.color;
            if(Mathf.Abs(color.a-alpha)>.003f){color.a=alpha;hand.color=color;}
        }
        // Candidate: slightly larger pointer, still subject to first-hit and safe-area checks.
        const float GuideHandWidth = 92f;
        readonly List<RaycastResult> hits = new List<RaycastResult>(16);
        // An instructional label is needed for the first click, but is
        // redundant once the actual action panel is open. Landscape reflow
        // can leave it partially obscured behind the CONSTRUIR sheet.
        CanvasGroup mutedSelectedLabel;
        bool addedSelectedLabelGroup;
        float previousSelectedLabelAlpha;
        bool previousSelectedLabelRaycasts;

        public bool Visible => hand && hand.gameObject.activeInHierarchy;
        public string TargetId {get;private set;} = "";
        public string Rejection {get;private set;} = "not-initialized";
        public string ObjectiveKey {get;private set;} = "";

        public void Initialize(RoyalHUD owner,ICommandGateway authority)
        {
            hud=owner; gateway=authority;
            Rejection="waiting-for-vigilia";
        }

        static object Property(object obj,string name)
        {
            return obj?.GetType().GetProperty(name,
                BindingFlags.Public|BindingFlags.Instance)?.GetValue(obj);
        }

        bool FindLiveSurface()
        {
            if(canvas && canvas.isActiveAndEnabled && vigilia && surface)return true;
            RestoreSelectedCityLabel();
            if(surface){surface.gameObject.SetActive(false);Destroy(surface.gameObject);}
            surface=null;canvas=null;vigilia=null;hand=null;halo=null;note=null;noteBack=null;
            // GameObject.Find interprets slash as a hierarchy separator, but
            // the actual independent Vigilia GameObject name contains a slash.
            // Inspect live Canvases instead of an invalid name/path lookup.
            GameObject objectRoot=null;
            Canvas candidate=null;
            foreach(var item in UnityEngine.Object.FindObjectsByType<Canvas>(
                FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                if(item && item.isActiveAndEnabled &&
                    item.gameObject.name=="VIGILIA / independent canvas")
                    {candidate=item;objectRoot=item.gameObject;break;}
            if(!objectRoot || !candidate)return false;
            foreach(var component in objectRoot.GetComponents<MonoBehaviour>())
                if(component && component.GetType().Name=="BreachWatchHud")
                    {vigilia=component;break;}
            if(!vigilia)return false;
            canvas=candidate;
            surface=new GameObject("Issue186 actual first-use coach",
                typeof(RectTransform)).GetComponent<RectTransform>();
            surface.gameObject.layer=5;
            surface.SetParent(canvas.transform,false);
            surface.anchorMin=Vector2.zero;surface.anchorMax=Vector2.one;
            surface.offsetMin=surface.offsetMax=Vector2.zero;
            hand=CreateImage("Nonblocking actual hand",surface,Color.white);
            halo=CreateImage("Nonblocking target halo",surface,
                new Color(1f,1f,1f,.23f));
            hand.sprite=Resources.Load<Sprite>("Issue186ResourceArt/tutorial_pointing_hand");
            halo.sprite=Resources.Load<Sprite>("Issue186ResourceArt/tutorial_target_halo");
            hand.preserveAspect=halo.preserveAspect=true;
            hand.rectTransform.sizeDelta=new Vector2(GuideHandWidth,48f);
            halo.rectTransform.sizeDelta=new Vector2(54f,54f);
            noteBack=CreateImage("First-use caption plate",surface,
                new Color(.10f,.055f,.061f,.94f));
            var art=Resources.Load<Sprite>("VigiliaArt/PremiumSurfaces/panel_fill");
            if(art){noteBack.sprite=art;noteBack.type=Image.Type.Sliced;
                noteBack.color=new Color(1f,1f,1f,.94f);}
            noteBack.rectTransform.sizeDelta=new Vector2(240f,50f);
            var noteObj=new GameObject("Contextual instruction",
                typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));
            noteObj.layer=5;noteObj.transform.SetParent(noteBack.transform,false);
            var nr=noteObj.GetComponent<RectTransform>();
            nr.anchorMin=Vector2.zero;nr.anchorMax=Vector2.one;
            nr.offsetMin=new Vector2(9,5);nr.offsetMax=new Vector2(-9,-5);
            note=noteObj.GetComponent<Text>();
            note.font=Resources.Load<Font>("VigiliaArt/Fonts/LibreBaskerville-Regular");
            if(!note.font)note.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            note.fontSize=14;note.color=new Color(.96f,.87f,.72f,1f);
            note.alignment=TextAnchor.MiddleCenter;
            note.horizontalOverflow=HorizontalWrapMode.Wrap;
            note.verticalOverflow=VerticalWrapMode.Truncate;
            note.raycastTarget=false;
            Hide("waiting-for-authorized-step");
            return true;
        }

        static Image CreateImage(string name,Transform parent,Color tint)
        {
            var obj=new GameObject(name,typeof(RectTransform),
                typeof(CanvasRenderer),typeof(Image));
            obj.layer=5;obj.transform.SetParent(parent,false);
            var image=obj.GetComponent<Image>();
            image.color=tint;image.raycastTarget=false;return image;
        }
        void RestoreSelectedCityLabel()
        {
            var group=mutedSelectedLabel;
            if(group)
            {
                group.alpha=previousSelectedLabelAlpha;
                group.blocksRaycasts=previousSelectedLabelRaycasts;
                if(addedSelectedLabelGroup)Destroy(group);
            }
            mutedSelectedLabel=null;
            addedSelectedLabelGroup=false;
        }
        void ConcealSelectedCityLabel(string target)
        {
            if(!canvas || string.IsNullOrEmpty(target))
                {RestoreSelectedCityLabel();return;}
            BuildingLabel match=null;
            foreach(var label in canvas.GetComponentsInChildren<BuildingLabel>(true))
                if(label && label.name=="Guidance "+target &&
                    label.gameObject.activeInHierarchy)
                    {match=label;break;}
            if(!match){RestoreSelectedCityLabel();return;}
            var group=match.GetComponent<CanvasGroup>();
            if(mutedSelectedLabel && mutedSelectedLabel!=group)
                RestoreSelectedCityLabel();
            if(!group)
            {
                group=match.gameObject.AddComponent<CanvasGroup>();
                addedSelectedLabelGroup=true;
                previousSelectedLabelAlpha=1f;
                previousSelectedLabelRaycasts=true;
                mutedSelectedLabel=group;
            }
            else if(mutedSelectedLabel!=group)
            {
                mutedSelectedLabel=group;
                addedSelectedLabelGroup=false;
                previousSelectedLabelAlpha=group.alpha;
                previousSelectedLabelRaycasts=group.blocksRaycasts;
            }
            group.alpha=0f;
            group.blocksRaycasts=false;
        }
        void Hide(string reason)
        {
            RestoreSelectedCityLabel();
            Rejection=reason;TargetId="";pulsedTarget="";
            if(hand)hand.color=Color.white;
            if(hand)hand.gameObject.SetActive(false);
            if(halo)halo.gameObject.SetActive(false);
            if(noteBack)noteBack.gameObject.SetActive(false);
        }
        // The overlay lives under the production Canvas, not this component.
        // Disabling the coach must therefore hide its detached presentation too.
        void OnDisable(){Hide("coach-disabled");}
        void OnEnable(){nextRefresh=0f;}
        void OnDestroy()
        {
            RestoreSelectedCityLabel();
            if(surface)Destroy(surface.gameObject);
        }

        void Update()
        {
            UpdateHandEmphasis();
            if(Time.unscaledTime<nextRefresh)return;
            // First-use assistance is not combat UI. Avoid dozens of
            // Physics.RaycastAll/EventSystem allocations per second on Safari;
            // a bounded 350 ms recheck follows camera/scene changes without
            // imposing an extra steady-state 60 Hz pointer probe.
            nextRefresh=Time.unscaledTime+.35f;
            if(!hud || gateway==null || !FindLiveSurface())
                {Hide("no-independent-vigilia-canvas");return;}
            if(!host || !host.isActiveAndEnabled)
            {
                host=null;
                foreach(var candidate in UnityEngine.Object.FindObjectsByType<
                    MonoBehaviour>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                    if(candidate && candidate.isActiveAndEnabled && candidate.GetType().Name=="ValoriaIntegratedWorld")
                        {host=candidate;break;}
            }
            if(!host){Hide("canonical-world-host-not-ready");return;}
            // The real session gateway may be replaced after a saved-game
            // reload. Always follow the canonical city authority; never keep
            // teaching from a stale, disconnected probe state.
            var activeGateway=Property(Property(host,"City"),"Gateway") as ICommandGateway;
            if(activeGateway==null){Hide("canonical-gateway-not-ready");return;}
            if(!ReferenceEquals(gateway,activeGateway))
            {
                Hide("canonical-session-changed");ObjectiveKey="";
                gateway=activeGateway;
            }
            var state=gateway.Snapshot();
            if(state==null){Hide("canonical-save-not-ready");return;}
            ObjectiveKey=SliceRules.CurrentObjectiveKey(state)??"";
            if(string.IsNullOrWhiteSpace(state.PlayerName))
            {
                ShowFirstNamePrompt();
                return;
            }
            if(hud.NarrativeOpen)
            {
                // The real first story uses ONE canonical Continue/Reveal
                // button, inside the reparented modal. It is a first-use
                // interaction too, not a reason to suppress the whole guide.
                if(!NarrativeCoherenceRules.Seen(state,"start"))
                    ShowButton(hud.Modal?hud.Modal.Extra:null,
                        "entry:first-story","Pulsa para leer y continuar.",
                        "narrative-continue");
                else Hide("later-story-already-learned");
                return;
            }
            if(hud.Modal && hud.Modal.gameObject.activeInHierarchy)
                {Hide("other-canonical-modal-active");return;}
            var bag=hud.GetComponent<Issue186BagOverlay>();
            if(bag && bag.IsOpen){Hide("saved-bag-owns-its-first-use-hand");return;}
            if(Property(vigilia,"RealMailbox") is object mail &&
                Property(mail,"IsShowing") is bool mailOpen && mailOpen)
                {Hide("mailbox-open");return;}
            if(Property(vigilia,"RealDestinations") is object dst &&
                Property(dst,"IsShowing") is bool dstOpen && dstOpen)
                {
                    // Only the first actual training / march confirmation is taught.
                    // Never synthesize a control, quantity, click or game command.
                    var management=hud.GetComponent<RoyalGoldV3ManagementScreens>();
                    var objective=ObjectiveKey;
                    if(ActionInProgress(state)){Hide("canonical-action-in-progress");return;}
                    var resolved=ResolveObjectiveTarget();
                    if(!GuidedTutorialRules.ShouldPoint(state.ResourceGuidance??new GuidedTutorialProgress(),
                        "journey:"+objective,resolved,true,true))
                        {Hide("management-objective-completed-or-unavailable");return;}
                    if(management && management.IsOpen && management.VisibleRoot &&
                        management.VisibleRoot.gameObject.activeInHierarchy)
                    {
                        if(objective=="b2.train-archers" && resolved=="barracks" &&
                            management.CurrentDestination==RoyalGoldV3ManagementScreens.Destination.Training)
                        {
                            ShowButton(management.VisibleAction,objective,
                                "Elige tus tropas y confirma el entrenamiento.","training-confirm");return;
                        }
                        if((objective=="b2.prepare-march" || objective=="b2.raise-expedition-power") && resolved=="march-main" &&
                            management.CurrentDestination==RoyalGoldV3ManagementScreens.Destination.March)
                        {
                            ShowButton(management.VisibleAction,objective,
                                "Elige tus tropas y confirma la marcha.","march-confirm");return;
                        }
                    }
                    Hide("management-screen-open");return;
                }
            if(Property(vigilia,"RealHeroes") is object heroes &&
                Property(heroes,"IsShowing") is bool heroesOpen && heroesOpen)
                {Hide("hero-screen-open");return;}
            if(Property(vigilia,"RealRetention") is object retention &&
                Property(retention,"IsShowing") is bool retentionOpen && retentionOpen)
                {Hide("retention-screen-open");return;}
            if(!NarrativeCoherenceRules.Seen(state,"start"))
                {Hide("first-story-not-finished");return;}

            var key=ObjectiveKey;
            if(string.IsNullOrEmpty(key)){Hide("no-current-objective");return;}
            // A paid action is already in progress: do not encourage a second tap.
            if(ActionInProgress(state))
                {Hide("canonical-action-in-progress");return;}
            bool inWorld=Property(host,"InWorld") is bool b && b;
            string target=null;
            switch(key)
            {
                case "b1.build-sawmill":target="sawmill";break;
                case "b1.gather-wood":target="forest-valoria";break;
                case "b1.gather-stone":target="quarry-valoria";break;
                case "b1.clear-route":target="corrupt-scout";break;
                case "b1.return":target="valoria-map-city";break;
                case "b1.ascend":target="bastion";break;
                case "b2.build-barracks":target="barracks";break;
                case "b2.train-archers":target="barracks";break;
                case "b2.prepare-march":case "b2.raise-expedition-power":target="march-main";break;
                case "b2.complete":target="bastion";break;
                case "b2.defeat-engendro":target="engendro-valoria";break;
                case "b3.granary":target="granary";break;
                case "b5.stoneworks":target="stoneworks";break;
                default:Hide("objective-has-no-first-use-route");return;
            }
            // Reuse the real Main objective resolver, which redirects an unaffordable
            // build/upgrade to the necessary resource. Never point at an obsolete goal.
            string canonicalTarget=ResolveObjectiveTarget();
            if(string.IsNullOrEmpty(canonicalTarget)){Hide("canonical-objective-resolver-unavailable");return;}
            if(canonicalTarget!=target)
            {
                if(canonicalTarget=="forest-valoria" || canonicalTarget=="quarry-valoria")
                    target=canonicalTarget;
                else {Hide("canonical-objective-target-mismatch");return;}
            }
            var guide=state.ResourceGuidance;
            // Older saves can predate ResourceGuidance entirely. Their real
            // current objective still decides what has not been completed;
            // do not suppress all introductory help on a null optional ledger.
            if(guide!=null && !GuidedTutorialRules.ShouldPoint(
                guide,"journey:"+key,target,true,true))
                {Hide("first-use-dismissed-or-completed");return;}

            if(target=="march-main")
            {
                // Reino is the real city return; Explorar is idempotent and does not return.
                if(inWorld){ShowButton(Nav(0),key,"Regresa a Valoria para preparar tu marcha.","city-return");return;}
                ShowButton(Nav(2),key,"Toca el ejército para preparar tu primera marcha.",
                    "march-navigation");return;
            }
            if(key=="b1.return")
            {
                if(inWorld)ShowButton(Nav(0),key,
                    "Regresa a la ciudad para continuar.", "city-return");
                else Hide("already-in-city");
                return;
            }
            bool worldTarget=target=="forest-valoria" || target=="quarry-valoria" ||
                target=="corrupt-scout" || target=="engendro-valoria";
            if(worldTarget!=inWorld)
            {
                ShowButton(Nav(worldTarget?3:0),key,worldTarget
                    ?"Abre el mundo para continuar tu misión."
                    :"Regresa a Valoria para construir.","world-toggle");
                return;
            }
            string selected=hud.SelectedBuildingId??"";
            bool selectedTarget=selected==target ||
                (target=="barracks"&&selected=="upgrade-barracks");
            if(!selectedTarget)RestoreSelectedCityLabel();
            if(selectedTarget)
            {
                // The genuine world-anchored RoyalButton selects the canonical
                // RoyalHUD, but does not go through the separate Vigilia HUD
                // SelectBuilding method. Its private display selection can
                // therefore remain empty, hiding the real CONSTRUIR panel.
                // Bridge the already-authorized UI selection using Vigilia's
                // public presentation API; never create gameplay commands.
                if(!EnsureVigiliaBuildingSelection(selected))return;
                ConcealSelectedCityLabel(target);
                if(key=="b2.train-archers" && target=="barracks")
                {
                    // Main may open Training directly on selection. A separate entry is
                    // optional; never substitute an unrelated Upgrade action for it.
                    var trainingEntry=Property(vigilia,"ActualBarracksTrainingEntry") as Button;
                    if(trainingEntry)ShowButton(trainingEntry,key,"Abre el entrenamiento del Cuartel.","barracks-training");
                    else Hide("await-real-training-destination");
                }
                else
                    ShowButton(Property(vigilia,"BuildingAction") as Button,key,
                        worldTarget?"Pulsa la acción para completar el objetivo.":
                        "Pulsa el botón del edificio para continuar.","building-action");
                return;
            }
            // City construction sites have a genuine, world-anchored UI Button
            // ("Guidance sawmill", etc.) on the sole production Vigilia Canvas.
            // Its actual first pointer hit is the player's usable target.
            // Physics behind that large label can be correctly occluded, so
            // requiring a bare collider hit previously hid the approved hand.
            // Reuse the existing selection listener; do not create a fake
            // button, invoke an action or change a save.
            // The same genuine Guidance labels also exist over forest/quarry/enemy
            // hotspots. Try their actual frontmost handlers before the physical picker.
            if(TryGuideGenuineCityLabel(target,key))
                return;
            ShowWorldTarget(target,key,
                worldTarget?"Toca el objetivo señalado en el mundo.":
                "Toca el edificio señalado para abrir sus acciones.");
        }
        static bool ActionInProgress(PlayerState state) => state.BuildingCompletesUtcTicks>0 ||
            state.RecruitmentCompletesUtcTicks>0 || state.BastionUpgradeCompletesUtcTicks>0 ||
            (state.March!=null && state.March.Phase!="idle");
        string ResolveObjectiveTarget()
        {
            var journey=Property(host,"Guidance");
            var resolve=journey?.GetType().GetMethod("ObjectiveTarget",Type.EmptyTypes);
            if(resolve==null)return null;
            try{return resolve.Invoke(journey,null) as string;}
            catch(TargetInvocationException){return null;}
        }
        bool EnsureVigiliaBuildingSelection(string canonical)
        {
            if(!vigilia || string.IsNullOrEmpty(canonical))
                {Hide("selected-building-ui-not-ready");return false;}
            var type=vigilia.GetType();
            var field=type.GetField("selected",
                BindingFlags.NonPublic|BindingFlags.Instance);
            var select=type.GetMethod("SelectBuilding",new[]{typeof(string)});
            // Fail closed if the independent HUD's presentation contract
            // changes. Do not write its private field or point at a blank CTA.
            if(field==null || field.FieldType!=typeof(string) || select==null)
                {Hide("vigilia-selection-contract-missing");return false;}
            if((string)field.GetValue(vigilia)!=canonical)
            {
                try {select.Invoke(vigilia,new object[]{canonical});}
                catch(TargetInvocationException)
                    {Hide("vigilia-selection-bridge-rejected");return false;}
                Debug.Log("ISSUE186_CANONICAL_BUILDING_SELECTION_BRIDGED "+canonical);
            }
            var actualPanel=Property(vigilia,"BuildingPanel") as RectTransform;
            if((string)field.GetValue(vigilia)!=canonical ||
                !actualPanel || !actualPanel.gameObject.activeInHierarchy)
                {Hide("selected-building-panel-not-rendered");return false;}
            return true;
        }

        bool TryGuideGenuineCityLabel(string target,string key)
        {
            if(!canvas || !canvas.isActiveAndEnabled)return false;
            foreach(var label in canvas.GetComponentsInChildren<BuildingLabel>(true))
            {
                if(!label || label.name!="Guidance "+target ||
                    !label.Select || !label.gameObject.activeInHierarchy ||
                    !label.Select.gameObject.activeInHierarchy)
                    continue;
                // ShowSelectable validates the true EventSystem first-hit on
                // RoyalButton.Select. A hidden/covered label is not an
                // acceptable substitute for a real touch.
                ShowSelectable(label.Select,key,
                    "Toca la señal del edificio para abrir sus acciones.",target);
                if(Visible && TargetId==target)return true;
            }
            return false;
        }
        void ShowFirstNamePrompt()
        {
            // The actual RoyalPlayerNamePrompt is moved into Vigilia by the
            // production presentation. Read its ORIGINAL InputField and
            // confirmation Button; do not create a fake input or submit a name.
            var coordinator=hud.GetComponent("RoyalPlayerEntryCoordinator");
            var prompt=coordinator?.GetType().GetField("prompt",
                BindingFlags.NonPublic|BindingFlags.Instance)
                ?.GetValue(coordinator) as Component;
            if(!prompt || Property(prompt,"IsOpen") is not bool open || !open)
                {Hide("canonical-first-name-prompt-not-ready");return;}
            var type=prompt.GetType();
            var input=type.GetField("editor",BindingFlags.NonPublic|BindingFlags.Instance)
                ?.GetValue(prompt) as InputField;
            var confirm=type.GetField("confirm",BindingFlags.NonPublic|BindingFlags.Instance)
                ?.GetValue(prompt) as Button;
            if(!input || !confirm){Hide("canonical-first-name-input-missing");return;}
            if(string.IsNullOrWhiteSpace(input.text))
                ShowSelectable(input,"entry:first-name",
                    "Escribe el nombre de tu reino para empezar.","nickname-input");
            else ShowSelectable(confirm,"entry:first-name",
                    "Confirma tu nombre para empezar.","nickname-confirm");
        }

        Button Nav(int index)
        {
            var list=Property(vigilia,"NavButtons") as IEnumerable;
            if(list==null)return null;
            int i=0;foreach(var value in list)if(i++==index)return value as Button;
            return null;
        }
        void ShowButton(Button control,string key,string caption,string id)
            => ShowSelectable(control,key,caption,id);
        void ShowSelectable(Selectable control,string key,string caption,string id)
        {
            if(!control || !control.isActiveAndEnabled ||
                !control.gameObject.activeInHierarchy || !control.interactable)
                {Hide("real-button-not-available:"+id);return;}
            // Real destination roots are reparented as last siblings when opened.
            // Bring the non-interactive guide above them before the first-hit probe;
            // every guide graphic remains raycastTarget=false.
            if(surface)surface.SetAsLastSibling();
            if(!Issue186ArtKit.BindFirstUsePointer(
                gateway.Snapshot().ResourceGuidance??new GuidedTutorialProgress(),
                "journey:"+key,id,
                true,canvas,(RectTransform)control.transform,hand,halo))
                {Hide("real-first-hit:"+Issue186ArtKit.LastPointerRejectReason);return;}
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var screen=RectTransformUtility.WorldToScreenPoint(camera,
                ((RectTransform)control.transform).TransformPoint(
                    ((RectTransform)control.transform).rect.center));
            // The real first-name modal, story Continue control, city label
            // and building CTA already explain their actions. An extra 240x50
            // plaque covered the nickname question and story ink in genuine
            // 390x844 Unity captures. Keep the approved native hand/halo only
            // for these self-explanatory targets, never obscure their text.
            bool hasActualCaption=id.StartsWith("nickname-",StringComparison.Ordinal) ||
                id=="narrative-continue" || id=="building-action" ||
                id=="sawmill" || id=="barracks" || id=="granary" ||
                id=="stoneworks" || id=="training-confirm" || id=="march-confirm";
            if(hasActualCaption)
            {
                if(noteBack)noteBack.gameObject.SetActive(false);
            }
            else SetCaption(screen,caption,ScreenBounds((RectTransform)control.transform,camera));
            TargetId=id;Rejection="";
        }
        Rect ViewSafeArea()
        {
            // Editor capture may render a true 390x844 phone-sized target
            // while Screen.safeArea still describes the host 1600x900 window.
            // Match the actual camera render target for defensible native QA.
            var cam=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay
                ?canvas.worldCamera:null;
            if(cam && cam.targetTexture)
                return new Rect(0f,0f,cam.targetTexture.width,cam.targetTexture.height);
            return Screen.safeArea;
        }
        bool NoUiBlocker(Vector2 screen)
        {
            var events=EventSystem.current;
            if(!events || !events.isActiveAndEnabled)return false;
            hits.Clear();
            events.RaycastAll(new PointerEventData(events){position=screen},hits);
            foreach(var hit in hits)
                if(hit.module is GraphicRaycaster)
                    return false;
            return true;
        }
        void ShowWorldTarget(string targetId,string key,string caption)
        {
            var type=host.GetType();
            var found=type.GetMethod("FindTarget",new[]{typeof(string)})
                ?.Invoke(host,new object[]{targetId}) as Component;
            var camera=Property(host,"PlayerCamera") as Camera;
            var picker=type.GetMethod("Pick",new[]{typeof(Vector2)});
            if(!found || !found.gameObject.activeInHierarchy || !camera || picker==null)
                {Hide("real-world-object-or-camera-missing:"+targetId);return;}
            var colliders=found.GetComponentsInChildren<Collider>(true);
            if(colliders.Length==0)
                {Hide("real-world-object-has-no-collider:"+targetId);return;}
            Vector2 point=default;
            bool match=false;
            foreach(var collider in colliders)
            {
                if(!collider || !collider.enabled || !collider.gameObject.activeInHierarchy)
                    continue;
                var bounds=collider.bounds;
                var middle=camera.WorldToScreenPoint(bounds.center);
                if(middle.z<=camera.nearClipPlane)continue;
                float span=Mathf.Min(70f,Mathf.Max(16f,
                    Mathf.Abs(camera.WorldToScreenPoint(bounds.max).x-
                              camera.WorldToScreenPoint(bounds.min).x)));
                foreach(float dx in new float[]{0f,-.20f,.20f,-.42f,.42f})
                {
                    foreach(float dy in new float[]{0f,-.20f,.20f,-.42f,.42f})
                    {
                        var test=new Vector2(middle.x+span*dx,middle.y+span*dy);
                        if(!ViewSafeArea().Contains(test)||!NoUiBlocker(test))continue;
                        object picked=null;
                        try{picked=picker.Invoke(host,new object[]{test});}
                        catch(TargetInvocationException){continue;}
                        if(picked is Component selected &&
                            selected.GetInstanceID()==found.GetInstanceID())
                            {point=test;match=true;break;}
                    }
                    if(match)break;
                }
                if(match)break;
            }
            if(!match){Hide("no-real-physical-hit:"+targetId);return;}
            if(!PlaceWorldHand(point))
                {Hide("real-world-hand-outside-safe-area");return;}
            SetCaption(point,caption);
            TargetId=targetId;Rejection="";
        }
        bool PlaceWorldHand(Vector2 target)
        {
            if(!hand || !halo || !hand.sprite || !surface)return false;
            var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var rect=hand.rectTransform;
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
            rect.pivot=Issue186ArtKit.TutorialFingertip;
            rect.sizeDelta=new Vector2(GuideHandWidth,GuideHandWidth*hand.sprite.rect.height/
                Mathf.Max(1f,hand.sprite.rect.width));
            rect.localRotation=Quaternion.identity;
            var safe=ViewSafeArea();
            safe.xMin+=6;safe.xMax-=6;safe.yMin+=6;safe.yMax-=6;
            bool fit=false;
            foreach(var vertical in new[]{1f,-1f})
            {
            foreach(var sign in new[]{1f,-1f})
            {
                if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(surface,
                    target,cam,out var local))continue;
                rect.localScale=new Vector3(sign,vertical,1f);
                rect.anchoredPosition=local;
                var corners=new Vector3[4];
                rect.GetWorldCorners(corners);
                bool safeCorners=true;
                foreach(var corner in corners)
                    if(!safe.Contains(RectTransformUtility.WorldToScreenPoint(cam,corner)))
                        {safeCorners=false;break;}
                if(safeCorners){fit=true;break;}
            }
            if(fit)break;
            }
            if(!fit)return false;
            hand.gameObject.SetActive(true);
            // New gauntlet includes the contact ring in its own sprite.
            halo.gameObject.SetActive(false);
            surface.SetAsLastSibling();
            return true;
        }
        static Rect ScreenBounds(RectTransform r,Camera camera)
        {
            var corners=new Vector3[4];r.GetWorldCorners(corners);
            var lo=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            var hi=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var corner in corners)
            {
                var q=RectTransformUtility.WorldToScreenPoint(camera,corner);
                lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);
            }
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }
        void SetCaption(Vector2 target,string caption,Rect? actualControl=null)
        {
            if(!noteBack || !note || !surface)return;
            // Fail closed: a caption is optional; the correctly anchored
            // gauntlet is not. Never cover the target or the gauntlet to fit it.
            noteBack.gameObject.SetActive(false);
            if(string.IsNullOrEmpty(caption))return;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            var safe=ViewSafeArea();
            safe.xMin+=8;safe.xMax-=8;safe.yMin+=8;safe.yMax-=8;
            if(safe.width<=0||safe.height<=0)return;
            var r=noteBack.rectTransform;
            r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);
            r.pivot=new Vector2(.5f,.5f);
            r.sizeDelta=new Vector2(240f,50f);
            note.text=caption;
            // Measure actual projected bounds, not a mix of device pixels
            // and CanvasScaler units. This also works with capture textures.
            var size=ScreenBounds(r,camera).size;
            if(size.x>safe.width||size.y>safe.height||size.x<=0||size.y<=0)return;
            var avoid=actualControl??new Rect(target.x-18,target.y-18,36,36);
            var ink=ScreenBounds(hand.rectTransform,camera);
            avoid.xMin-=5;avoid.xMax+=5;avoid.yMin-=5;avoid.yMax+=5;
            ink.xMin-=5;ink.xMax+=5;ink.yMin-=5;ink.yMax+=5;
            float hw=size.x*.5f,hh=size.y*.5f;
            var candidates=new[]{
                new Vector2(target.x,Mathf.Max(avoid.yMax,ink.yMax)+hh+8),
                new Vector2(target.x,Mathf.Min(avoid.yMin,ink.yMin)-hh-8),
                new Vector2(Mathf.Max(avoid.xMax,ink.xMax)+hw+8,target.y),
                new Vector2(Mathf.Min(avoid.xMin,ink.xMin)-hw-8,target.y)};
            foreach(var candidate in candidates)
            {
                var point=new Vector2(Mathf.Clamp(candidate.x,safe.xMin+hw,safe.xMax-hw),
                    Mathf.Clamp(candidate.y,safe.yMin+hh,safe.yMax-hh));
                if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(surface,point,camera,out var local))continue;
                r.anchoredPosition=local;
                var placed=ScreenBounds(r,camera);
                if(placed.xMin<safe.xMin-.5f||placed.xMax>safe.xMax+.5f||
                    placed.yMin<safe.yMin-.5f||placed.yMax>safe.yMax+.5f||
                    placed.Overlaps(avoid)||placed.Overlaps(ink))continue;
                noteBack.gameObject.SetActive(true);surface.SetAsLastSibling();return;
            }
        }
    }
}
