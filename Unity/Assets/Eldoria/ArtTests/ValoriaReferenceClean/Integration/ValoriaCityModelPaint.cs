using System;
using UnityEngine;

namespace Eldoria.ReferenceClean {
    public sealed class ValoriaCityModelPaint : MonoBehaviour {
        public static string ResourcePath(string key) {
            switch (key) {
                case "granary": return "BastionIII/Granary/Granary";
                case "stoneworks-base": return "BastionIII/Granary/StoneWorkshop";
                case "bastion-v":
                case "aserradero-v":
                case "cuartel-v":
                case "granero-v":
                case "cantera-v": return "BastionIVV/Models/" + key;
                default: return "ValoriaPaintedCity/" + key;
            }
        }

        public GameObject Find(string key) {
            var model = Resources.Load<GameObject>(ResourcePath(key));
            if (!model) throw new InvalidOperationException("Missing baked city artwork " + key);
            return model;
        }
    }
}
