using System;
using Eldoria.ReferenceClean;
using Eldoria.HeroesUI;
using Eldoria.UI.RoyalGold.V2;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    /// <summary>
    /// Migration of ONE canonical heroes destination to the independent
    /// Vigilia Canvas. Does not create hero data or a second hero screen.
    /// Adopts story-driven recruitment as well as explicit navigation.
    /// Restores its old parent and callbacks if the staged replacement fails.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BreachWatchHeroesBridge : MonoBehaviour
    {
        ValoriaIntegratedWorld host;
        Canvas canvas;
        HeroesApprovedDestination heroes;
        BreachWatchDestinationBridge army;
        RectTransform root;
        Transform parent;
        int siblingIndex;
        Action originalClosed;
        Action bridgeClosed;
        Func<HeroesApprovedDestination.HeroState[]> originalReadHeroes;
        Func<HeroesApprovedDestination.HeroState[]> presentationReadHeroes;
        Sprite originalLyraBust;
        public const string OriginalLyraBustName="canonical_lyra_original_bust";
        public bool OriginalLyraIllustrationBound=>originalLyraBust && heroes &&
            heroes.ReadHeroes==presentationReadHeroes;
        public bool IsShowing => heroes && heroes.IsOpen && root &&
            root.parent==canvas.transform;
        // Historical diagnostics describe the Vigilia theme specifically.
        public bool ReplacedOldFrames => false;
        public bool HallGradeActive => false;
        public bool DesktopHallIntroductionUnobstructed => false;
        public string HallGradeDiagnostic => "Canonical hero controller owns the hall";

        public void Initialize(ValoriaIntegratedWorld source,Canvas presentation,
            BreachWatchDestinationBridge militaryDestination)
        {
            host=source;canvas=presentation;army=militaryDestination;
            heroes=source && source.Hud
                ?source.Hud.GetComponent<HeroesApprovedDestination>():null;
            if(!heroes)return;
            originalClosed=heroes.Closed;
            bridgeClosed=OnCanonicalHeroesClosed;
            heroes.Closed=bridgeClosed;
        }

        public bool TryOpen()
        {
            if(!heroes || !canvas || IsShowing)return false;
            if(!heroes.IsOpen)heroes.Open(); // canonical story unlock guard
            return heroes.IsOpen && TryAdoptAlreadyOpen();
        }

        public bool TryAdoptAlreadyOpen()
        {
            if(!heroes || !heroes.IsOpen || !canvas || IsShowing)return false;
            var actual=heroes.VisibleRoot;
            if(!actual)return false;
            parent=actual.parent;
            siblingIndex=actual.GetSiblingIndex();
            root=actual;
            root.SetParent(canvas.transform,false);
            ValoriaControllerArtwork.MarkHeroes(root,heroes);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;
            root.offsetMin=Vector2.zero;root.offsetMax=Vector2.zero;
            root.SetAsLastSibling();
            InstallOriginalLyraIllustration();
            Canvas.ForceUpdateCanvases();
            heroes.Refresh();
            return true;
        }

        void InstallOriginalLyraIllustration()
        {
            if(!heroes || heroes.ReadHeroes==presentationReadHeroes)return;
            if(!originalLyraBust)
            {
                // Reuse the same original-reference texture as the ceremony
                // when both PRs are assembled. This branch-local fallback is
                // byte-identical; never load another GLB or repaint a face.
                var source=Resources.Load<Sprite>(
                    "DailyTreasureCeremonies/canonical_lyra_illustration");
                if(!source)source=Resources.Load<Sprite>(
                    "VigiliaArt/Heroes/canonical_lyra_illustration");
                if(!source)return;
                var r=source.rect;
                // Upper-body view of ORIGINAL pixels, with a FullRect sprite.
                // No copied Texture2D, readback or readable texture required.
                var bust=new Rect(r.x+r.width*.25f,r.y+r.height*.56f,
                    r.width*.50f,r.height*.44f);
                originalLyraBust=Sprite.Create(source.texture,bust,
                    new Vector2(.5f,.5f),source.pixelsPerUnit,0,
                    SpriteMeshType.FullRect,Vector4.zero,false);
                originalLyraBust.name=OriginalLyraBustName;
            }
            originalReadHeroes=heroes.ReadHeroes;
            if(originalReadHeroes==null)return;
            if(presentationReadHeroes==null)
                presentationReadHeroes=ReadHeroesWithOriginalLyra;
            heroes.ReadHeroes=presentationReadHeroes;
        }

        HeroesApprovedDestination.HeroState[] ReadHeroesWithOriginalLyra()
        {
            var actual=originalReadHeroes?.Invoke();
            if(actual==null || !originalLyraBust)return actual;
            // HeroState is a value type. Clone the array and replace ONLY
            // its portrait; all identity, stats, unlocks and model callbacks
            // remain the actual authoritative values, never a parallel save.
            var view=(HeroesApprovedDestination.HeroState[])actual.Clone();
            for(int i=0;i<view.Length;i++)
                if(string.Equals(view[i].Id,"lyra",StringComparison.OrdinalIgnoreCase))
                    view[i].Portrait=originalLyraBust;
            return view;
        }

        public void SynchronizeVisual()
        {
            if(IsShowing)heroes.Refresh();
        }

        void LateUpdate()
        {
            if(!heroes || !canvas)return;
            if(heroes.IsOpen && !IsShowing)
            {
                // Canonical story may open recruitment without our own button.
                // Do not leave that legitimate screen on a disabled Canvas.
                TryAdoptAlreadyOpen();
            }
            else if(root && !heroes.IsOpen)Restore();
        }

        void OnCanonicalHeroesClosed()
        {
            // Preserve exactly the original close behavior, including
            // returning to an already-open real management destination.
            originalClosed?.Invoke();
            Restore();
            if(army)army.TryAdoptAlreadyOpen();
        }

        public void Close()
        {
            if(heroes && heroes.IsOpen)heroes.Close();
            Restore();
        }

        void Restore()
        {
            if(root && parent)
            {
                root.SetParent(parent,false);
                root.SetSiblingIndex(Mathf.Clamp(siblingIndex,0,parent.childCount-1));
            }
            root=null;parent=null;
            bool changed=heroes && heroes.ReadHeroes==presentationReadHeroes;
            if(changed)heroes.ReadHeroes=originalReadHeroes;
            originalReadHeroes=null;
            if(changed && heroes.IsOpen)heroes.Refresh();
        }

        void OnDestroy()
        {
            Restore();
            if(heroes && heroes.Closed==bridgeClosed)
                heroes.Closed=originalClosed;
            if(originalLyraBust)
            {
                if(UnityEngine.Application.isPlaying)Destroy(originalLyraBust);
                else DestroyImmediate(originalLyraBust);
                originalLyraBust=null;
            }
        }
    }
}

