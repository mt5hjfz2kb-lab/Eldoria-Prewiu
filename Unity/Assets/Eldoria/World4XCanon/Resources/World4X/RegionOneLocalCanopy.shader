Shader "Eldoria/World4X/LocalCanopy"
{
 Properties {
  _SlopeLight("Sun, sky and crest",2D)="white"{}
  _Biome("Deciduous, fir or stone",Float)=0
  _Sundial("City dial centre and inverse radii",Vector)=(0,0,0,0)
  _NodeFinish("Timber, quarry or amethyst",Float)=0
  _FaultLight("Open geological seam",Float)=0 _CreatureTempo("Painted creature idle tempo",Float)=0  _MainTex("Canopy",2D)="white"{} _Tint("Art tint",Color)=(1,1,1,1) _BillboardScale("World silhouette scale",Float)=1 _BoundaryWeight("Panorama boundary",Range(0,1))=0 _BoundaryColour("Panorama haze",Color)=(.63,.685,.665,1) _SoftEdges("Bastion I painterly alpha",Range(0,1))=0 _CameraFacingDepth("Modular orthographic foreground depth",Float)=0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
  Pass
  {
   Cull Off ZWrite On Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_SlopeLight); SAMPLER(sampler_SlopeLight);
   CBUFFER_START(UnityPerMaterial) float4 _Sundial; float _Biome; float _NodeFinish; half4 _Tint; half4 _BoundaryColour; float _BillboardScale; float _BoundaryWeight; float _FaultLight; float _CreatureTempo; float _SoftEdges; float _CameraFacingDepth; CBUFFER_END
   struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; float2 offset:TEXCOORD1; };
   struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float2 metre:TEXCOORD1; half3 light:TEXCOORD2; };
   Varyings vert(Attributes i)
   {
    Varyings o;
    float3 p=TransformObjectToWorld(i.positionOS);
    float3 right=float3(UNITY_MATRIX_I_V._m00,UNITY_MATRIX_I_V._m10,UNITY_MATRIX_I_V._m20);
    float3 up=float3(UNITY_MATRIX_I_V._m01,UNITY_MATRIX_I_V._m11,UNITY_MATRIX_I_V._m21);
    // Move ONLY the rasterized camera-facing art toward the camera along the
    // view-depth axis. This is orthographic depth ordering: all screen-space
    // positions, authoring feet, world geography, selection, routes and saves
    // remain unchanged. Without it the elevated geographic relief z-buffers
    // away the lower castle, tree trunks and resource sites.
    float3 towardCamera=float3(UNITY_MATRIX_I_V._m02,UNITY_MATRIX_I_V._m12,UNITY_MATRIX_I_V._m22);
    // Batched environmental geometry lives in metres relative to
    // WorldHome. Sample the same relief bake once per corner, with
    // no world texture lookup on the fragment path.
    o.light=half3(1,1,1);
    if(_Sundial.z>.5)
    {
     // Only city quads use this varying for the moving reflection. One
     // phase per vertex, no new textures, shader variants or renderers.
     float angle=_Time.y*.64;
     o.light=half3(cos(angle),sin(angle),smoothstep(80,264,unity_OrthoParams.y*.5));
    }
    else if(_Biome>.5)
    {
     float2 xz=i.positionOS.xz;
     float2 mapUV=(xz*.25+float2(228,450.5))/float2(456,901);
     half2 horizon=SAMPLE_TEXTURE2D_LOD(_SlopeLight,sampler_SlopeLight,mapUV,1).rg;
     half value=.5+.5*sin(dot(xz,float2(.064,.037)));
     half sun=horizon.r*(.79+.21*horizon.g);
     half3 fill=half3(.56,.71,.90);
     half3 key=half3(1.13,1.065,.97);
     half3 tint=lerp(fill,key,sun);
     if(_Biome<2.5)
     {
      // Only trees participate. A low travelling breeze moves the
      // topmost branches, leaving every planted trunk fixed.
      float arc=max(0,i.offset.y);
      float gust=sin(dot(xz,float2(.083,.11))-_Time.y*1.1);
      float flutter=sin(_Time.y*2.7+dot(xz,float2(.57,.33)));
      float amplitude=lerp(1,.17,smoothstep(62,260,unity_OrthoParams.y*.5));
      i.offset.x+=arc*(gust*.013+flutter*.004)*amplitude;
      half3 leaf=lerp(half3(.68,.95,.89),half3(1.17,.95,.71),value);
      half3 pine=lerp(half3(.47,.80,.91),half3(.82,.99,.90),value);
      tint*=lerp(leaf,pine,step(1.5,_Biome));
      tint*=lerp(half3(.68,.80,.90),half3(1.19,1.12,1.03),i.uv.y);
     }
     else if(_Biome>3.5)
     {
      // Preserve the navigable foreground at near zoom. Shrink the
      // physical peak's painted crest continuously as the player dives in.
      i.offset*=lerp(.24,1,smoothstep(66,277,unity_OrthoParams.y*.5));
     }
     else tint*=lerp(half3(.65,.80,1.06),half3(1.02,1.02,1.04),value);
     #ifdef UNITY_COLORSPACE_GAMMA
     tint=sqrt(tint);
     #endif
     o.light=tint;
    }
    float3 painted=p+(right*i.offset.x+up*i.offset.y)*_BillboardScale
                   +towardCamera*_CameraFacingDepth;
    o.positionCS=TransformWorldToHClip(painted);
    // Batched illustrated vegetation is authored in canonical Region 1
    // metres. Preserve the foot position so the final overview can dissolve
    // crowns into the same peripheral atmosphere as the relief beneath them.
    o.uv=i.uv; o.metre=i.positionOS.xz; return o;
   }
   half4 frag(Varyings i):SV_Target
   {
    if (_CreatureTempo>0)
    {
     float3 anchor=float3(GetObjectToWorldMatrix()._m03,0,GetObjectToWorldMatrix()._m23);
     float t=_Time.y*_CreatureTempo+dot(anchor.xz,float2(.13,.21));
     // Inverse sprite warp: snout lowers to sniff, shoulder expands,
     // paws stay registered. Each encounter has its own resting phase.
     float body=smoothstep(.12,.54,i.uv.y);
     float head=(1-smoothstep(.12,.58,i.uv.x))*smoothstep(.10,.31,i.uv.y);
     float sniff=pow(saturate(.5+.5*sin(t*.71)),4);
     i.uv.y+=head*.040*sniff-body*.016*sin(t*2.1);
     i.uv.x+=body*.009*sin(t*1.3);
     // A slower, independent shift of the upright enemy's shoulders. Leave
     // the lower silhouette pinned while the boar keeps its rooting motion.
     if(_CreatureTempo<1.2) i.uv.x+=body*body*.019*sin(t*.79);
    }
    half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
    if(_Sundial.z>.5)
    {
     // The brass gnomon and sun rays are painted into each façade. Run
     // light over the inlaid ellipse without moving the masonry or door.
     half2 dial=(i.uv-_Sundial.xy)*_Sundial.zw;
     half r2=dot(dial,dial);
     half2 glint=dial-.97*i.light.xy;
     half ring=1-smoothstep(.04,.32,abs(r2-.94));
     half sparkle=1-smoothstep(.004,.19,dot(glint,glint));
     half core=1-smoothstep(.012,.22,r2);
     half warm=smoothstep(.03,.25,c.r-c.b);
     half3 lamp=lerp(half3(.59,.43,.98),half3(1,.56,.14),warm);
     half3 gleam=lamp*(ring*(.037+.23*sparkle)+core*(.14+.06*i.light.y));
     gleam+=half3(.98,.86,.54)*sparkle*sparkle*.43;
     // Keep the five skyline silhouettes distinct when the gate is
     // only a few pixels wide. Leave the imported alpha intact.
     half skyline=smoothstep(.08,.72,i.uv.y);
     half3 relief=lerp(half3(.76,.83,.98),half3(1.13,1.10,1.11),skyline);
     half3 key=lerp(half3(1,1,1),relief,.6+.4*i.light.z);
     #ifdef UNITY_COLORSPACE_GAMMA
     key=sqrt(key);
     gleam*=.60;
     #endif
     c.rgb=c.rgb*key+gleam;
    }
    else c.rgb*=i.light;
    if(_NodeFinish>.5 && _NodeFinish<2.5)
    {
     // Keep the warm grain and cut edges legible against cool foliage.
     half top=smoothstep(.15,.83,i.uv.y);
     half3 timber=lerp(half3(.9,.84,.83),half3(1.22,1.06,.87),top);
     half3 quarry=lerp(half3(.67,.81,1.01),half3(1.12,1.17,1.23),top);
     c.rgb*=lerp(timber,quarry,step(1.5,_NodeFinish));
    }
    if (_FaultLight>.5 || _NodeFinish>2.5)
    {
     half violet=smoothstep(.014,.24,min(c.b-c.g,c.r-c.g));
     half pulse=.5+.5*sin(_Time.y*1.8+i.uv.x*9);
     c.rgb+=half3(.17,.028,.35)*violet*(.2+.8*pulse);
    }
    float edge=min(910-abs(i.metre.x),1800-abs(i.metre.y));
    if(_SoftEdges>.5 && _BoundaryWeight>0){
     float2 chart=abs(i.metre)/float2(910,1800);
     float2 squared=chart*chart;
     edge=lerp(edge,(1-sqrt(sqrt(dot(squared,squared))))*910,.48);
     edge+=42*sin(i.metre.y*.005+sin(i.metre.x*.009))+23*cos(i.metre.x*.014-i.metre.y*.009);
    }
    half boundary=lerp(1,lerp(smoothstep(-16,150,edge),smoothstep(-52,92,edge),_SoftEdges),saturate(_BoundaryWeight));
    // Genuine alpha-blended city sprites have translucent fine edges.
    // In modular mode, keep their anti-aliased painted crowns and roofs
    // without adding another graphics layer or touching geographic data.
    half coverage=saturate(c.a*boundary);
    half softened=saturate(_SoftEdges);
    clip(coverage-lerp(.35h,.025h,softened));
    half3 colour=lerp(c.rgb*_Tint.rgb,_BoundaryColour.rgb,(1-boundary)*saturate(_BoundaryWeight));
    return half4(colour,lerp(1.0h,coverage,softened));
   }
   ENDHLSL
  }
 }
}
