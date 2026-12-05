using System;
using Eldoria.Domain;
using UnityEngine;

namespace Eldoria.BreachWatch
{
    // One catalog of references to the original paintings, including textures
    // already referenced by world materials outside Resources.
    public sealed class ValoriaWorldPortraits : ScriptableObject
    {
        public Texture2D timber, quarry, wolf, boar, hunterCache, ashStalker, fault, camp, spawn, ruin;

        public Texture2D ForDestination(string id, PlayerState state)
        {
            if (string.IsNullOrEmpty(id)) return null;
            switch (id)
            {
                case "forest-valoria": return timber;
                case "quarry-valoria": return quarry;
                case "hunt-wolf": return wolf;
                case "hunt-boar": return boar;
                case "meat-valoria": return hunterCache;
                case "ash-stalker-valoria": return ashStalker;
                case "fissure-valoria": return fault;
                case "corrupt-scout": return camp;
                case "engendro-valoria": return spawn;
                case "old-watch-ruin": return ruin;
            }
            if (id.StartsWith("region1:wood:", StringComparison.Ordinal)) return timber;
            if (id.StartsWith("region1:stone:", StringComparison.Ordinal)) return quarry;
            if (!id.StartsWith("region1:", StringComparison.Ordinal)) return null;
            var creature = state.WorldCreatureLocations?.Find(entry => entry.TargetId == id);
            return creature == null ? null : creature.CreatureKind == "boar" ? boar : spawn;
        }
    }
}
