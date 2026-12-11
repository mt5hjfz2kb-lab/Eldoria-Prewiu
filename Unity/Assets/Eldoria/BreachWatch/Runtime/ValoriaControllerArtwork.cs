using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    // A canonical controller builds all graphics below this transform.
    // Reparenting that screen must not enable the former canvas-wide reskin.
    [DisallowMultipleComponent]
    public sealed class ValoriaControllerArtwork : MonoBehaviour
    {
        Eldoria.HeroesUI.HeroesApprovedDestination heroes;

        public static void MarkHeroes(RectTransform root,Eldoria.HeroesUI.HeroesApprovedDestination owner)
        {
            if(!owner || owner.VisibleRoot!=root)return;
            Mark(root);
            root.GetComponent<ValoriaControllerArtwork>().heroes=owner;
        }

        public static bool OwnsCanonicalHeroPaint(Graphic graphic)
        {
            var marker=graphic.GetComponentInParent<ValoriaControllerArtwork>(true);
            return marker && marker.heroes && marker.heroes.VisibleRoot==marker.transform &&
                marker.heroes.OwnsCanonicalHallPaint(graphic);
        }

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
