using System;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.LegacyProgression.UI
{
    // Assign existing approved text/button/state graphics in the prefab.
    public sealed class LegacyProfileRow : MonoBehaviour
    {
        [SerializeField] Text title,detail;
        [SerializeField] Button button;
        [SerializeField] GameObject earnedMark,lockedMark,unavailableMark;
        // Optional themed rank marks in the shared row template, no new canvas.
        [SerializeField] GameObject firstPlaceMark,secondPlaceMark,thirdPlaceMark;
        // Unity clones serialized references inside the inactive template; plain
        // private fields would be lost when Instantiate creates the live row.
        [SerializeField] Image nativeIcon,nativeFrame;
        [SerializeField] Text nativeState,nativeRank;
        [SerializeField] bool nativePodium;
        internal void ConfigureNative(Text main,Text secondary,Button click,Image icon,Image frame,Text state,Text rank,bool podium)
        {title=main;detail=secondary;button=click;nativeIcon=icon;nativeFrame=frame;nativeState=state;nativeRank=rank;nativePodium=podium;}
        public void Bind(ProfileEntry entry,Action activate)
        {
            if(!title||!detail)throw new InvalidOperationException("Profile row missing themed labels");
            title.supportRichText=false;detail.supportRichText=false;
            title.text=entry.Title;detail.text=entry.Detail;
            if(nativeIcon)
            {
                string key=LegacyProfileArt.EntryIcon(entry);
                nativeIcon.sprite=string.IsNullOrEmpty(key)?null:LegacyProfileArt.Get(key);
                nativeIcon.gameObject.SetActive(nativeIcon.sprite!=null);
                nativeIcon.color=entry.State==ProfileEntryState.Locked?new Color(.58f,.56f,.63f,1):Color.white;
            }
            if(nativeState)
            {
                nativeState.text=entry.State==ProfileEntryState.Earned?"Conseguido":entry.State==ProfileEntryState.Locked?"Bloqueado":entry.State==ProfileEntryState.Available?"Disponible":entry.State==ProfileEntryState.Unavailable?"No disponible":"";
                nativeState.gameObject.SetActive(!string.IsNullOrEmpty(nativeState.text));
            }
            if(nativeRank)
            {
                nativeRank.text=entry.RankingPosition>0?entry.RankingPosition.ToString():"";
                nativeRank.gameObject.SetActive(entry.RankingPosition>0);
            }
            if(nativeFrame&&nativePodium)
            {
                nativeFrame.color=entry.RankingPosition==1?LegacyProfileArt.ColorOf("#57442D"):entry.RankingPosition==2?LegacyProfileArt.ColorOf("#303B4B"):LegacyProfileArt.ColorOf("#46342D");
                var le=GetComponent<LayoutElement>();if(le){le.minHeight=le.preferredHeight=entry.RankingPosition==1?128:106;}
                // Position is already a separate live label; avoid duplicating its prefix.
                int cut=entry.Title.IndexOf(". ",StringComparison.Ordinal);
                if(cut>=0)title.text=entry.Title.Substring(cut+2);
            }
            if(earnedMark)earnedMark.SetActive(entry.State==ProfileEntryState.Earned);
            if(lockedMark)lockedMark.SetActive(entry.State==ProfileEntryState.Locked);
            if(unavailableMark)unavailableMark.SetActive(entry.State==ProfileEntryState.Unavailable);
            if(firstPlaceMark)firstPlaceMark.SetActive(entry.RankingPosition==1);
            if(secondPlaceMark)secondPlaceMark.SetActive(entry.RankingPosition==2);
            if(thirdPlaceMark)thirdPlaceMark.SetActive(entry.RankingPosition==3);
            if(activate!=null&&!button)throw new InvalidOperationException("Navigable row requires a real themed Button");
            if(button)
            {
                button.onClick.RemoveAllListeners();
                button.interactable=activate!=null;
                if(activate!=null)button.onClick.AddListener(()=>activate());
            }
        }
    }
}
