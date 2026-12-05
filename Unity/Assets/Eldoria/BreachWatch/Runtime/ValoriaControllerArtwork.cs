using UnityEngine;

namespace Eldoria.BreachWatch
{
    // A canonical controller builds all graphics below this transform.
    // Reparenting that screen must not enable the former canvas-wide reskin.
    [DisallowMultipleComponent]
    public sealed class ValoriaControllerArtwork : MonoBehaviour
    {
        public static void Mark(RectTransform root)
        {
            if (!root.TryGetComponent<ValoriaControllerArtwork>(out _))
                root.gameObject.AddComponent<ValoriaControllerArtwork>();
        }

        public static bool Owns(Component graphic)
        {
            return graphic.GetComponentInParent<ValoriaControllerArtwork>(true) ||
                graphic.GetComponentInParent<Eldoria.DailyTreasures.DailyTreasurePanel>(true);
        }
    }
}
