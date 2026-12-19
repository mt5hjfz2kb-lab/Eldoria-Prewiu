using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    /// <summary>
    /// New portrait-oriented carved stone/bronze frame for Vigilia's contextual
    /// building display. Detailed original low-poly metalwork, not a screenshot
    /// background or inherited HUD border. Responds to exact RectTransform size.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BreachWatchFrameEngraving : MaskableGraphic
    {
        static readonly Color Shadow = new Color(.026f,.023f,.020f,.94f);
        static readonly Color Copper = new Color(.47f,.25f,.12f,.95f);
        static readonly Color Burnished = new Color(.73f,.49f,.28f,.95f);
        static readonly Color Glint = new Color(.98f,.79f,.44f,.89f);

        protected override void Awake()
        {
            base.Awake();
            raycastTarget=false;
            color=Color.white;
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            // Ocaso premium, frameless: the carved stone/bronze border,
            // corner pins and label rules are retired. The contextual
            // building display floats over the real scene; positions,
            // sizes and raycast behaviour are unchanged.
            mesh.Clear();
        }
    }
}
