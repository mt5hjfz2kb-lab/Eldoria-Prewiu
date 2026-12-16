using System;
using UnityEngine;

namespace Eldoria.ReferenceClean
{
    // One affine ground chart anchored to the three permanent city lots.
    // Later lots are registered in this chart before paths and props are built.
    internal sealed class ValoriaCityProjection
    {
        readonly Vector2 columnX, columnY, origin;
        readonly Vector4 inverse;

        public ValoriaCityProjection(Vector2[] src, Vector2[] dst)
        {
            Vector2 a = src[1] - src[0], b = src[2] - src[0];
            float det = a.x * b.y - a.y * b.x;
            if (Mathf.Abs(det) < .001f) throw new InvalidOperationException("Degenerate city parcel layout");
            columnX = ((dst[1] - dst[0]) * b.y - (dst[2] - dst[0]) * a.y) / det;
            columnY = ((dst[2] - dst[0]) * a.x - (dst[1] - dst[0]) * b.x) / det;
            origin = dst[0] - columnX * src[0].x - columnY * src[0].y;
            float area = columnX.x * columnY.y - columnX.y * columnY.x;
            if (Mathf.Abs(area) < .001f) throw new InvalidOperationException("Main city entrance axes coincide");
            inverse = new Vector4(columnY.y,-columnY.x,-columnX.y,columnX.x)/area;
        }

        public Vector2 Map(Vector2 p) => origin + columnX*p.x + columnY*p.y;

        public Vector2 Unmap(Vector2 p)
        {
            p -= origin;
            return new Vector2(p.x*inverse.x+p.y*inverse.y, p.x*inverse.z+p.y*inverse.w);
        }

        public void BindInverse(Material surface, Vector3 cameraRight, Vector3 cameraUp)
        {
            // The broad meadow pigment has equal apparent scale along the
            // original camera axes. The two measured street axes still own
            // parcel and paving registration. Both mappings are fixed in space.
            float determinant = columnX.x * columnY.y - columnX.y * columnY.x;
            float viewArea = cameraRight.x * cameraUp.z - cameraRight.z * cameraUp.x;
            float grainScale = Mathf.Sqrt(Mathf.Abs(determinant * viewArea));
            if (grainScale < .001f) throw new InvalidOperationException("City camera looks along the ground");
            surface.SetVector("_MeadowAxes",new Vector4(cameraRight.x,cameraRight.z,cameraUp.x,cameraUp.z)/grainScale);
            surface.SetVector("_DistrictInverse", inverse);
            surface.SetVector("_DistrictOrigin",new Vector4(origin.x,origin.y,0,0));
        }
    }
}
