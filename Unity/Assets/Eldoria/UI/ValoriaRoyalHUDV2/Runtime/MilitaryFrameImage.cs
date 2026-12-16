using System;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.UI.RoyalGold.V2
{
    // Baked from the Experimental military controls. Choose exactly the same
    // corner detail as the original frame when a control changes orientation.
    public sealed class MilitaryFrameImage : Image
    {
        const string Root = "VigiliaArt/ExperimentalMilitary/";
        static readonly string[] Families = { "plain", "etched", "ornate" };
        static readonly Sprite[,] Frames = new Sprite[2,3];
        int style;
        bool configured;

        public void Configure(bool primary)
        {
            style = primary ? 1 : 0;
            configured = true;
            type = Image.Type.Sliced;
            RefreshFrame();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (configured) RefreshFrame();
        }

        void RefreshFrame()
        {
            Rect bounds = rectTransform.rect;
            int family = bounds.width < 110f || bounds.height < 45f ? 0 :
                bounds.height > 65f ? 2 : 1;
            var frame = Frames[style,family];
            if (!frame)
            {
                string key = Root + (style == 1 ? "primary_" : "secondary_") + Families[family];
                frame = Resources.Load<Sprite>(key);
                if (!frame) throw new InvalidOperationException("Missing Experimental military frame: " + key);
                Frames[style,family] = frame;
            }
            if (sprite != frame) sprite = frame;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            if (rectTransform.rect.width < 14f || rectTransform.rect.height < 14f)
            {
                mesh.Clear();
                return;
            }
            base.OnPopulateMesh(mesh);
        }
    }
}
