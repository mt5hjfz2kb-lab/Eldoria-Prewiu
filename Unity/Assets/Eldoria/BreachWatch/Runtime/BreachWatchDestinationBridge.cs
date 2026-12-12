using Eldoria.ReferenceClean;
using Eldoria.UI.RoyalGold;
using Eldoria.UI.RoyalGold.V2;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    /// <summary>
    /// Reversible adapter for the REAL training and march screens.
    /// The destination's existing controllers, save gateway, actions and text
    /// are never duplicated. It moves only the visible RectTransform into
    /// the approved independent Canvas while that destination is open.
    ///
    /// Pilot only: do not expose a new navigation button until native
    /// snapshots and interaction tests approve each destination.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BreachWatchDestinationBridge : MonoBehaviour
    {
        ValoriaIntegratedWorld host;
        Canvas vigilia;
        RoyalGoldV3ManagementScreens management;
        RectTransform destinationRoot;
        Transform originalParent;
        int originalSibling;
        BreachWatchMarchComposition cinematicMarch;

        public bool IsShowing => destinationRoot &&
            destinationRoot.gameObject.activeInHierarchy &&
            destinationRoot.parent==vigilia.transform;
        // These diagnostics belong to the historical Vigilia overlay.
        public bool HasApprovedTheme => false;
        public bool RealMarchFullWidthScorecard => false;
        public bool RealMarchThreeSpaceRoster => false;
        public bool RealTrainingCinematic => false;
        public string NativeTrainingLayoutDiagnostic => "Canonical training controller owns the layout";
        public string NativeThemeDiagnostic => "Canonical military controller owns the layout";

        public void Initialize(ValoriaIntegratedWorld source, Canvas canvas)
        {
            host=source;
            vigilia=canvas;
            management=host && host.Hud
                ? host.Hud.GetComponent<RoyalGoldV3ManagementScreens>()
                : null;
        }

        public bool TryOpen(RoyalGoldV3ManagementScreens.Destination destination)
        {
            if(!host || !vigilia || !management ||
               !host.CanOpen(RoyalSection.Army) || IsShowing)
                return false;

            // Canonical guards (chapters, modal, training availability)
            // remain owned by the existing destination controller.
            management.Open(destination);
            if(!management.IsOpen) return false;
            return TryAdoptAlreadyOpen();
        }

        /// <summary>
        /// The canonical Heroes.Close handler may reopen the real Training or
        /// March controller itself. Adopt that EXISTING open destination rather
        /// than running its command twice or leaving it on the hidden Canvas.
        /// </summary>
        public bool TryAdoptAlreadyOpen()
        {
            if(!host || !vigilia || !management ||
               !management.IsOpen || IsShowing ||
               !host.CanOpen(RoyalSection.Army))
                return false;
            var root=management.VisibleRoot;
            if(!root) return false;

            originalParent=root.parent;
            originalSibling=root.GetSiblingIndex();
            destinationRoot=root;
            root.SetParent(vigilia.transform,false);
            ValoriaControllerArtwork.Mark(root);
            root.anchorMin=Vector2.zero;
            root.anchorMax=Vector2.one;
            root.offsetMin=Vector2.zero;
            root.offsetMax=Vector2.zero;
            root.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();
            management.SynchronizeLayout();
            cinematicMarch=root.GetComponent<BreachWatchMarchComposition>();
            if(!cinematicMarch)
                cinematicMarch=root.gameObject.AddComponent<BreachWatchMarchComposition>();
            cinematicMarch.Initialize(management);
            if(cinematicMarch.RefreshDonorInformationOnly())
            {
                management.SynchronizeMarchModeCaption();
                return true;
            }
            management.Close();
            Restore();
            return false;
        }

        public void SynchronizeVisual()
        {
            if(IsShowing && cinematicMarch)
            {
                cinematicMarch.RefreshDonorInformationOnly();
                management.SynchronizeMarchModeCaption();
            }
        }

        void LateUpdate()
        {
            if(!destinationRoot)
            {
                // Real building commands may open Training/March directly
                // through the existing gameplay controller. Adopt that same
                // screen; never leave it invisible on the disabled old HUD.
                if(management && management.IsOpen && host &&
                   host.CanOpen(RoyalSection.Army))
                    TryAdoptAlreadyOpen();
                return;
            }
            if(!management || !management.IsOpen)
            {
                Restore();
                return;
            }
            SynchronizeVisual();
            // The canonical destination's own Update handles Back/Escape,
            // live counts, sliders and action delivery. No parallel UI logic.
        }

        public void Close()
        {
            if(management && management.IsOpen)management.Close();
            Restore();
        }

        void Restore()
        {
            if(cinematicMarch)cinematicMarch.Restore();
            if(destinationRoot && originalParent)
            {
                destinationRoot.SetParent(originalParent,false);
                destinationRoot.SetSiblingIndex(
                    Mathf.Clamp(originalSibling,0,
                        originalParent.childCount-1));
            }
            destinationRoot=null;
            originalParent=null;
        }

        void OnDestroy() { Restore(); }
    }
}
