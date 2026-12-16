Shader "Eldoria/World4X/PrivateFissurePaint"
{
    Properties
    {
        _MainTex ("Fissure painting", 2D) = "white" {}
        _FaultLight ("Open fissure light", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Off
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half _FaultLight;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv);
                clip(colour.a - .025h);
                half violet = smoothstep(.014,.24,min(colour.b - colour.g,colour.r - colour.g));
                half pulse = .5h + .5h * sin(_Time.y * 1.8 + input.uv.x * 9);
                colour.rgb += half3(.17,.028,.35) * violet * (.2 + .8 * pulse) * _FaultLight;
                return colour;
            }
            ENDHLSL
        }
    }
}
