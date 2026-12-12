using System;
using UnityEngine;

namespace Eldoria.ReferenceClean {
    internal static class ValoriaStrategicPaint {
        // Map Main's existing II-IV canvas to the original city painting, with its
        // door still at the exact geographic gate registered by Main's mesh.
        static readonly Vector4 TierThree=new Vector4(1.264530681f,1.706300907f,0.050890680f,0.008047845f);
        static readonly Vector4 TierFour=new Vector4(1.264530681f,1.714988794f,0.050890680f,0.008088870f);

        static Shader RegisteredShader() {
            var shader=Resources.Load<Shader>("ValoriaStrategic/RegisteredKeep");
            if(!shader)throw new InvalidOperationException("Missing strategic keep shader");
            return shader;
        }

        public static Material MaterialFor(Texture texture) {
            return new Material(RegisteredShader()){name="World Bastion V",mainTexture=texture};
        }

        public static void SelectUpper(Material material, Texture tierTwo, int tier, ValoriaPaintedBuilding binding) {
            if(tier==2){
                material.shader=Shader.Find("Eldoria/World4X/LocalCanopy");
                material.mainTexture=tierTwo;
                material.mainTextureScale=Vector2.one;
                material.mainTextureOffset=Vector2.zero;
                return;
            }
            material.shader=RegisteredShader();
            material.mainTexture=binding.tiers[tier-2].mainTexture;
            var map=tier==3?TierThree:TierFour;
            material.mainTextureScale=new Vector2(map.x,map.y);
            material.mainTextureOffset=new Vector2(map.z,map.w);
        }

        public static float Width(Bounds bounds,Vector3 gate,Camera camera,float aspect) {
            var right=camera.transform.right;
            var up=camera.transform.up;
            var e=bounds.extents;
            float horizontal=Mathf.Abs(right.x)*e.x+Mathf.Abs(right.y)*e.y+Mathf.Abs(right.z)*e.z;
            float vertical=Mathf.Abs(up.x)*e.x+Mathf.Abs(up.y)*e.y+Mathf.Abs(up.z)*e.z;
            var relative=gate-bounds.center;
            float width=2f*(horizontal-Mathf.Abs(Vector3.Dot(relative,right)));
            float height=(vertical-Vector3.Dot(relative,up))/(1f-.063712f);
            return Mathf.Max(0f,Mathf.Min(width,height*aspect));
        }
    }
}
