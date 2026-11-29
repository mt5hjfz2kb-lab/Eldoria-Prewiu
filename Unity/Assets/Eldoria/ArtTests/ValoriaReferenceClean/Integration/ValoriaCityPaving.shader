Shader "Eldoria/Valoria City Paving" {
 Properties { [MainTexture] _MainTex ("Paving",2D)="white"{} _Meters ("Repeat metres",Float)=3 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   float _Meters;
   CBUFFER_END
   struct Attributes { float4 positionOS:POSITION; };
   struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
   Varyings vert(Attributes a) { Varyings v; float3 world=TransformObjectToWorld(a.positionOS.xyz); v.positionCS=TransformWorldToHClip(world); v.uv=world.xz/_Meters; return v; }
   half4 frag(Varyings v):SV_Target { half3 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,frac(v.uv)).rgb; return half4(color,1); }
   ENDHLSL
  }
 }
}
