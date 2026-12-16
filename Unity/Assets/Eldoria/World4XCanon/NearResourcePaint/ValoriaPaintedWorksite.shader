Shader "Eldoria/World4X/PaintedWorksite"
{
    Properties
    {
        _MainTex("Pigment",2D)="white"{}
        _HullCenter("Local bounds center",Vector)=(0,0,0,0)
        _HullExtents("Local half size",Vector)=(1,1,1,0)
        _PictureAspect("Painting width / height",Float)=1
        _Foot("Painted ground contact",Float)=0.08
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
        float4 _HullCenter, _HullExtents;
        float _PictureAspect, _Foot;
        CBUFFER_END
        struct Input { float3 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Output { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; };
        Output vertex(Input input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            float3 x=TransformObjectToWorldDir(float3(_HullExtents.x,0,0),false);
            float3 y=TransformObjectToWorldDir(float3(0,_HullExtents.y,0),false);
            float3 z=TransformObjectToWorldDir(float3(0,0,_HullExtents.z),false);
            float3 r=UNITY_MATRIX_I_V._m00_m10_m20;
            float3 u=UNITY_MATRIX_I_V._m01_m11_m21;
            float2 ext=float2(abs(dot(x,r))+abs(dot(y,r))+abs(dot(z,r)),
                              abs(dot(x,u))+abs(dot(y,u))+abs(dot(z,u)));
            float2 foot=-float2(dot(y,r),dot(y,u));
            float maxWidth=2*max(0,ext.x-abs(foot.x));
            float maxHeight=max(0,min((ext.y+foot.y)/_Foot,(ext.y-foot.y)/(1-_Foot)));
            float w=min(maxWidth,maxHeight*_PictureAspect);
            float h=w/_PictureAspect;
            float left=foot.x-w*.5;
            float bottom=foot.y-h*_Foot;
            float3 center=TransformObjectToWorld(_HullCenter.xyz);
            Output result;
            result.clip=TransformWorldToHClip(center+r*(left+w*input.uv.x)+u*(bottom+h*input.uv.y));
            result.uv=input.uv;
            return result;
        }
        half4 fragment(Output input):SV_Target
        {
            half4 pigment=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv);
            clip(pigment.a-.025h);
            return pigment;
        }
        ENDHLSL
        Pass
        {
            Name "Paint"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vertex
            #pragma fragment fragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Off ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertex
            #pragma fragment fragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
