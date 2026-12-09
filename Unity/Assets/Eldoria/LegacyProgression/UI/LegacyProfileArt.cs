using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eldoria.LegacyProgression.UI
{
    // Original candidate art imported from the hash-pinned studio result.
    // No generated placeholders, network, or production approval.
    public static class LegacyProfileArt
    {
        const string Root="LegacyProgressionArt/";
        static readonly Dictionary<string,Sprite> Cache=new Dictionary<string,Sprite>(StringComparer.Ordinal);
        public static Color ColorOf(string value)
        { if(!ColorUtility.TryParseHtmlString(value,out var c))throw new ArgumentException("Invalid art color");return c; }
        public static Sprite Get(string id)
        {
            if(string.IsNullOrEmpty(id))return null;
            if(Cache.TryGetValue(id,out var s)&&s)return s;
            s=Resources.Load<Sprite>(Root+id);
            if(!s)throw new InvalidOperationException("Missing verified PR198 art: "+id);
            Cache[id]=s;return s;
        }
        public static string CategoryIcon(RankingKind k)
        {
            switch(k){
                case RankingKind.TotalPower:return "power";
                case RankingKind.Kingdom:return "kingdom";
                case RankingKind.Army:return "army";
                case RankingKind.Vigilants:return "vigilants";
                case RankingKind.Hunters:return "hunters";
                case RankingKind.Explorers:return "explorers";
                default:throw new ArgumentOutOfRangeException(nameof(k));
            }
        }
        public static string SectionIcon(ProfileSection s,RankingKind? k)
        {
            if(k.HasValue)return CategoryIcon(k.Value);
            switch(s){
                case ProfileSection.Overview:return "profile";
                case ProfileSection.Rankings:return "power";
                case ProfileSection.Trophies:return "trophy";
                case ProfileSection.Discoveries:return "chronicle";
                case ProfileSection.Heraldry:return "banner";
                case ProfileSection.Monuments:return "founder";
                default:throw new ArgumentOutOfRangeException(nameof(s));
            }
        }
        public static string Backdrop(ProfileSection s,RankingKind? k)
        {
            if(k.HasValue)return k.Value==RankingKind.Army||k.Value==RankingKind.Hunters||k.Value==RankingKind.Explorers?"relic":"hall";
            return s==ProfileSection.Discoveries||s==ProfileSection.Trophies?"relic":"hall";
        }
        public static string EntryIcon(ProfileEntry e)
        {
            if(e.RankingPosition>0)return null;
            if(ProfilePresentation.TryRankingKind(e.Key,out var kind))return CategoryIcon(kind);
            // Do not reveal artwork of undiscovered narrative or creature entries.
            if(e.Title=="Distinción por descubrir"||e.Title=="Hazaña por descubrir"||e.Title=="Hallazgo desconocido")return "unknown";
            switch(e.Key){
                case "name":return "profile";case "power":return "power";case "kingdom":return "kingdom";case "army":return "army";
                case "trophies":return "trophy";case "discoveries":return "explorers";case "title":return "title";case "prestige":return "prestige";
                case "next-title":return "gem";case "offline":case "status":case "empty":return "seal";
                case "week:discoveries":return "explorers";case "week:gathered":return "kingdom";
                case "ashes":return "ashes";case "fissure":return "fissure";case "frontier":return "frontier";
                case "monument-founder":return "founder";case "monument-guard":return "fountain";case "monument-hunt":return "hunting-monument";
                case "monument-fissure":return "fissure-memorial";case "monument-ash":return "ash-memorial";
                case "own-position":return "profile";case "back":case "back-ranking":case "period":case "page-prev":case "page-next":return null;
            }
            if(e.Key.StartsWith("clear:",StringComparison.Ordinal))return null;
            if(e.Key.StartsWith("title:",StringComparison.Ordinal))return "title";
            if(e.Key.StartsWith("banner-",StringComparison.Ordinal))return "banner";
            if(e.Key.StartsWith("bastion-",StringComparison.Ordinal))return "bastion";
            if(e.Key.StartsWith("vigilant-",StringComparison.Ordinal))return "guard";
            if(e.Key.StartsWith("hunt-",StringComparison.Ordinal))return "hunt";
            if(e.Key.StartsWith("scout-",StringComparison.Ordinal))return "scout";
            if(e.Key.StartsWith("discovery-",StringComparison.Ordinal))return "explorers";
            return "chronicle";
        }
    }
}
