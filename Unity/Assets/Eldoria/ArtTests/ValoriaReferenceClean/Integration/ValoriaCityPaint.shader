Shader "Eldoria/Valoria City Paint" {
 Properties { [MainTexture] _MainTex ("Paint",2D)="white"{} }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
  Pass {
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
   struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
   Varyings vert(Attributes a) { Varyings v; v.positionCS=TransformObjectToHClip(a.positionOS.xyz); v.uv=a.uv; return v; }
   half4 frag(Varyings v):SV_Target { half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,v.uv); clip(color.a-.4h);
     // Let amber lights breathe without pulsing across the pale stonework.
     half warm=smoothstep(.35h,.72h,color.r-color.b)*smoothstep(.66h,.96h,color.r);
     half flicker=.5h+.28h*sin(_Time.y*2.4+v.uv.x*43)+.22h*sin(_Time.y*4.1+v.uv.y*34);
     color.rgb+=warm*half3(.13,.066,.015)*flicker;
     return color; }
   ENDHLSL
  }
  Pass {
   Name "ShadowCaster"
   Tags { "LightMode"="ShadowCaster" }
   Cull Off ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma vertex vertShadow
   #pragma fragment fragShadow
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   float3 _LightDirection;
   float3 _LightPosition;
   struct ShadowIn { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
   struct ShadowOut { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
   ShadowOut vertShadow(ShadowIn a) {
    ShadowOut o;
    float3 pos=TransformObjectToWorld(a.positionOS.xyz);
    float3 normal=TransformObjectToWorldNormal(a.normalOS);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 direction=normalize(_LightPosition-pos);
    #else
    float3 direction=_LightDirection;
    #endif
    o.positionCS=TransformWorldToHClip(ApplyShadowBias(pos,normal,direction));
    o.uv=a.uv;return o;
   }
   half4 fragShadow(ShadowOut a):SV_Target { clip(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,a.uv).a-.4h);return 0; }
   ENDHLSL
  }
 }
}
