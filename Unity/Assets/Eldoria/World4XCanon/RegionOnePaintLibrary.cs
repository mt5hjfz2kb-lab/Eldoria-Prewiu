using System;
using UnityEngine;

namespace Eldoria.World4XCanon
{
    // Reuse the game's existing imports. Sprite pivots and gameplay references
    // both depend on keeping their original Unity identifiers.
    internal sealed class RegionOnePaintLibrary : ScriptableObject
    {
        [Serializable] public sealed class Painting
        {
            public string key;
            public Texture2D texture;
            public Sprite sprite;
        }
        public Painting[] paintings;
        static RegionOnePaintLibrary shared;

        public static T Load<T>(string key) where T : UnityEngine.Object
        {
            switch (key)
            {
                case "ValoriaModular25D/RecoveredProps/ArbolAntiguo": return Resources.Load<T>("World4X/ValoriaRegionArbolAntiguo");
                case "ValoriaModular25D/RecoveredProps/ArboledaAntigua": return Resources.Load<T>("World4X/ValoriaRegionArboledaAntigua");
                case "World4X/Illustrated/Earth": return Resources.Load<T>("World4X/ValoriaRegionEarth");
                case "World4X/Illustrated/Fault": return Resources.Load<T>("World4X/ValoriaChapterFault");
                case "World4X/Illustrated/FaultPigment": return Resources.Load<T>("World4X/CoronaFaultPigment");
                case "World4X/Illustrated/Grass": return Resources.Load<T>("World4X/ValoriaRegionGrass");
                case "World4X/Illustrated/Grove": return Resources.Load<T>("World4X/ValoriaRegionGrove");
                case "World4X/Illustrated/HunterCache": return Resources.Load<T>("World4X/ValoriaHunterCache");
                case "World4X/Illustrated/SealedFault": return Resources.Load<T>("World4X/ValoriaChapterSealedFault");
                case "World4X/Illustrated/Slate": return Resources.Load<T>("World4X/ValoriaRegionSlate");
                case "World4X/Illustrated/Water": return Resources.Load<T>("World4X/ValoriaRegionWater");
                case "ValoriaModular25D/BastionMeadow":
                case "ValoriaModular25D/HaulersEarth":
                case "ValoriaModular25D/OrganicCobbleRoad":
                case "ValoriaModular25D/Progression/bastion_2":
                case "ValoriaModular25D/Progression/bastion_3":
                case "ValoriaModular25D/Progression/bastion_4":
                case "ValoriaModular25D/Progression/bastion_5":
                case "ValoriaModular25D/bastion_i_hd":
                case "World4X/Illustrated/Boar":
                case "World4X/Illustrated/Quarry":
                case "World4X/Illustrated/Spawn":
                case "World4X/Illustrated/Timber":
                    if (!shared) shared = Resources.Load<RegionOnePaintLibrary>("World4X/RegionOnePaintLibrary");
                    if (!shared) throw new InvalidOperationException("Missing Region 1 painting references");
                    foreach (var art in shared.paintings)
                        if (art.key == key)
                            return typeof(T) == typeof(Sprite) ? art.sprite as T : art.texture as T;
                    throw new InvalidOperationException("Missing Region 1 painting: " + key);
                default: return Resources.Load<T>(key);
            }
        }
    }
}
