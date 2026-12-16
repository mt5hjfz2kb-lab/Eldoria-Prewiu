Shader "Eldoria/Valoria/Bridge paint" {
 Properties {
  [HideInInspector] _Cull ("Shadow culling",Float)=2
  [HideInInspector] _ZWrite ("Depth writes",Float)=1
  [MainTexture] _Paint ("Donor painting",2D)="white"{}
  _SecondPaint ("Cap stones or shoreline mineral",2D)="white"{}
  _Region ("Source rectangle in UV",Vector)=(0,0,1,1)
  _RepeatMeters ("Width and height in metres",Vector)=(1,1,0,0)
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma shader_feature_local_fragment _ _BRIDGE_STANDARD _RIVER_BANK _BANK_REEDS
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
   TEXTURE2D(_SecondPaint); SAMPLER(sampler_SecondPaint);
   CBUFFER_START(UnityPerMaterial)
   float4 _Region, _RepeatMeters;
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
   struct Varyings {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;};
   Varyings vert(Attributes a) {
    Varyings o;
    o.world=TransformObjectToWorld(a.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.world);
    o.normalWS=TransformObjectToWorldNormal(a.normalOS);
    o.uv=a.uv;
    return o;
   }
   half4 frag(Varyings i):SV_Target {
    half3 n=normalize(i.normalWS);
    half3 pigment;
    #if defined(_BRIDGE_STANDARD)
     // Keep the existing swallowtail geometry; the lion and cloth come
     // from the red standard painted on Calle del Postigo.
     pigment=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,_Region.xy+saturate(i.uv)*_Region.zw).rgb;
    #elif defined(_RIVER_BANK)
     half3 earth=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,i.world.xz/_RepeatMeters.xy).rgb;
     half3 slate=SAMPLE_TEXTURE2D(_SecondPaint,sampler_SecondPaint,i.world.xz/_RepeatMeters.yx).rgb;
     pigment=lerp(earth,slate,.55h)*half3(.57,.74,.72);
    #elif defined(_BANK_REEDS)
     pigment=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,i.world.xz/_RepeatMeters.xy).rgb;
    #else
     float horizontal=abs(n.x)>abs(n.z)?i.world.z:i.world.x;
     float2 station=float2(horizontal,i.world.y)/_RepeatMeters.xy;
     // Fold the crop at its boundaries to avoid discontinuities in the painted
     // stone joints. The shader never samples the transparent sprite surround.
     float2 tile=1-abs(frac(station*.5)*2-1);
     half3 wall=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,_Region.xy+tile*_Region.zw).rgb;
     half3 cap=SAMPLE_TEXTURE2D(_SecondPaint,sampler_SecondPaint,i.world.xz/3).rgb;
     pigment=lerp(wall,cap,smoothstep(.72h,.96h,n.y));
    #endif
    #if defined(_BRIDGE_STANDARD)
     half cloth=saturate((pigment.r-pigment.g)*7);
     pigment=lerp(pigment,half3(.013,.120,.148)*(1+pigment.r),cloth);
    #endif
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
    half relief=.83h+.17h*saturate(dot(n,sun.direction));
    return half4(pigment*relief*lerp(.75h,1.h,sun.shadowAttenuation),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
