using System;
using UnityEngine;

namespace Eldoria.ReferenceClean
{
    // Main places the two lower parcels in the opposite order. A radial turn
    // exchanges them without folding the ground. Its radius is unchanged by the
    // rotation, so the terrain shader can evaluate the exact inverse.
    internal sealed class ValoriaCityProjection
    {
        readonly Vector2 centre, extent, columnX, columnY, origin;
        readonly Vector4[] strips = new Vector4[2];
        readonly Vector2[] shifts = new Vector2[2];

        public ValoriaCityProjection(Vector2[] src, Vector2[] dst)
        {
            centre = (src[3] + src[4]) * .5f;
            float inner = Vector2.Distance(centre, src[3]);
            float outer = Mathf.Min(Vector2.Distance(centre, src[0]),
                Mathf.Min(Vector2.Distance(centre, src[1]), Vector2.Distance(centre, src[2])));
            extent = new Vector2(inner, outer);
            Vector2 a = src[1] - src[0], b = src[2] - src[0];
            float det = a.x * b.y - a.y * b.x;
            if (Mathf.Abs(det) < .001f || outer <= inner) throw new InvalidOperationException("Degenerate city parcel layout");
            columnX = ((dst[1] - dst[0]) * b.y - (dst[2] - dst[0]) * a.y) / det;
            columnY = ((dst[2] - dst[0]) * a.x - (dst[1] - dst[0]) * b.x) / det;
            origin = dst[0] - columnX * src[0].x - columnY * src[0].y;
            // Each remaining correction translates parallel to its strip. The
            // perpendicular distance is invariant and earlier doorways stay fixed.
            for (int i = 0; i < strips.Length; i++)
            {
                var from = Map(src[i+3]);
                shifts[i] = dst[i+3] - from;
                if (shifts[i].sqrMagnitude < .000001f) continue;
                var normal = new Vector2(-shifts[i].y, shifts[i].x).normalized;
                float width = float.PositiveInfinity;
                for (int j = 0; j < i+3; j++)
                    width = Mathf.Min(width, Mathf.Abs(Vector2.Dot(dst[j] - from, normal)));
                if (width < .001f) throw new InvalidOperationException("City doorway lies inside another district correction");
                strips[i] = new Vector4(normal.x, normal.y, Vector2.Dot(from,normal), 1f/width);
            }
        }

        public Vector2 Map(Vector2 p)
        {
            var d = p - centre;
            float angle = Mathf.PI * (1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(extent.x,extent.y,d.magnitude)));
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            p = centre + new Vector2(c*d.x-s*d.y, s*d.x+c*d.y);
            p = origin + columnX*p.x + columnY*p.y;
            for (int i = 0; i < strips.Length; i++)
            {
                var t = strips[i];
                float band = Mathf.Clamp01(1f - Mathf.Abs(t.x*p.x+t.y*p.y-t.z)*t.w);
                p += shifts[i] * Mathf.SmoothStep(0,1,band);
            }
            return p;
        }

        public void BindInverse(Material surface)
        {
            float det = columnX.x * columnY.y - columnY.x * columnX.y;
            surface.SetVector("_DistrictInverse", new Vector4(columnY.y,-columnY.x,-columnX.y,columnX.x)/det);
            surface.SetVector("_DistrictOrigin",new Vector4(origin.x,origin.y,centre.x,centre.y));
            surface.SetVector("_DistrictRadius",new Vector4(extent.x,extent.y,0,0));
            surface.SetVector("_DistrictStripA",strips[0]);
            surface.SetVector("_DistrictStripB",strips[1]);
            surface.SetVector("_DistrictShifts",new Vector4(shifts[0].x,shifts[0].y,shifts[1].x,shifts[1].y));
        }
    }
}
