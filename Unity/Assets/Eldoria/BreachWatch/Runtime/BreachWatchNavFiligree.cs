using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.BreachWatch
{
    /// <summary>
    /// Original fine copper linkwork between five independent native uGUI
    /// medallions. No full-width HUD bar, no old navigation prefab or sprites.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BreachWatchNavFiligree : MaskableGraphic
    {
        float medallionStep=70f;
        float medallionSize=55f;
        int visibleMedallions=5;
        public void Configure(float step,float diameter,int count=5)
        {
            medallionStep=Mathf.Max(20f,step);
            medallionSize=Mathf.Max(15f,diameter);
            visibleMedallions=Mathf.Clamp(count,0,5);
            SetVerticesDirty();
        }
        protected override void Awake()
        {
            base.Awake();
            raycastTarget=false;
            color=Color.white;
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            // Ocaso premium, frameless: gold dock filigree retired.
            // Navigation medallions keep their positions and icons;
            // only the ornament between them is removed.
            vh.Clear();
        }
    }
}
