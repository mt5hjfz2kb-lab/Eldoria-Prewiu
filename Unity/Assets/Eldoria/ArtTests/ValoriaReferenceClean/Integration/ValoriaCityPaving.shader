Shader "Eldoria/Valoria City Paving" {
 Properties { [MainTexture] _MainTex ("Paving",2D)="white"{} _Meters ("Repeat metres",Float)=3
              _DistrictPaving ("District paving",2D)="white"{}
              _Earth ("Earth",2D)="white"{}
              [HideInInspector] _DistrictEdgeZ ("Northern edge",Float)=100000
              [Toggle(_CITY_ROAD)] _CityRoad ("Road paint",Float)=0 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma shader_feature_local_fragment _CITY_ROAD
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_DistrictPaving); SAMPLER(sampler_DistrictPaving);
   TEXTURE2D(_Earth); SAMPLER(sampler_Earth);
   CBUFFER_START(UnityPerMaterial)
   float _Meters, _DistrictEdgeZ;
   CBUFFER_END
   struct Attributes { float4 positionOS:POSITION; };
   struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
   Varyings vert(Attributes a) { Varyings v; float3 world=TransformObjectToWorld(a.positionOS.xyz); v.positionCS=TransformWorldToHClip(world); v.uv=world.xz/_Meters; return v; }
   half4 frag(Varyings v):SV_Target {
      float2 p = v.uv;
      clip(_DistrictEdgeZ - p.y * _Meters);
      float2 soilUV = float2(.24 + .44 * frac(.29 * p.x + .09 * p.y), frac(.31 * p.y));
      half3 soil = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, soilUV).rgb;
      #if defined(_CITY_ROAD)
        // Main's road is a solid mesh. Preserve its footprint and resolve paint coverage against earth.
        half4 paint = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, frac(p));
        float2 cobbleUV = float2(.85 * p.x + .32 * p.y, 1.08 * p.y - .25 * p.x);
        half3 stone = SAMPLE_TEXTURE2D(_DistrictPaving, sampler_DistrictPaving, cobbleUV).rgb;
        half variation = dot(stone, half3(.24, .56, .20));
        half edge = 2 * abs(frac(p.x) - .5);
        half shoulder = smoothstep(.50, .96, edge);
        half chips = saturate((variation - .24) * 2.8);
        half stoneMix = .36 + .55 * (1 - smoothstep(.22, .96, edge)) + .13 * chips * shoulder;
        half coverage = saturate(paint.a + .12) * (.76 + .22 * variation) *
                        (1 - shoulder * (.35 + .40 * (1 - chips)));
        half3 wheelBed = lerp(paint.rgb * .88, stone * half3(.93, .88, .79), stoneMix);
        return half4(lerp(soil, wheelBed, coverage), 1);
      #else
        // Donor forecourt flags on Main's already bounded axial and bridge paving.
        float2 flagUV = float2(.94 * p.x + .34 * p.y, 1.18 * p.y - .16 * p.x);
        half3 flag = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flagUV).rgb;
        return half4(lerp(flag, soil, .30) * half3(1.01, .98, .92), 1);
      #endif
   }
   ENDHLSL
  }
 }
}
