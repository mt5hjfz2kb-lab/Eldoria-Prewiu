Shader "Eldoria/RegionOneAuthoredSurface" {
 Properties {
 [HideInInspector] _CanopyCenterAspect("Canopy bounds center and texture aspect",Vector)=(0,0,0,1)
 [HideInInspector] _CanopyHalfSize("Canopy local half-size",Vector)=(0,0,0,0)
 [HideInInspector] _CanopyRight("World camera right",Vector)=(1,0,0,0)
 [HideInInspector] _CanopyUp("World camera up",Vector)=(0,1,0,0)
 [HideInInspector] _CanopyFoot("Registered foot",Float)=.08
 [HideInInspector] _PaintedSoftEdge("Painted alpha edge",Float)=0
 _RegionalGrass("Regional grass pigment",2D)="white"{}
 _RegionalEarth("Regional earth pigment",2D)="white"{}
 _RegionalSlate("Regional slate pigment",2D)="white"{}
 _RegionalRelief("Regional relief luminance",2D)="white"{}
 _RegionalWater("Regional water pigment",2D)="white"{}
 _PathEarth("City road earth",2D)="white"{}
 _PathCobble("City cobblestones",2D)="white"{}
 _FaultPigment("Existing geological fractures",2D)="black"{}
 _ValoriaLandFinish("Valoria land pigment",Float)=0
 _HiddenCrossing("Replaced existing crossing",Vector)=(0,0,0,0) _BaseMap("Pigment",2D)="white"{} _BaseColor("Colour",Color)=(1,1,1,1) _Fade("Far weight",Range(0,1))=0 _Baked("Baked lighting",Float)=0 _BoundaryWeight("Peripheral atmosphere",Range(0,1))=0 _BoundaryColour("Peripheral linear colour",Vector)=(0,0,0,1) _RegionOrigin("Region origin",Vector)=(0,0,0,0) [PerRendererData] _InstanceTint("Instance tint",Color)=(1,1,1,1) _GroundDetail("AF derived grass grain",2D)="gray"{} _GroundDetailStrength("Grass grain weight",Float)=0 _MineralEmission("Central mineral emission",Float)=0 _MeadowFinish("Warm meadow pigment finish",Float)=0 _WaterSurface("Two sided water lighting",Float)=0 _GeologicalRock("Physical stratification",Float)=0 _QuarryFloor("Grounded extraction edge",Float)=0 _MeadowBrush("Painted grass and earth",2D)="gray"{} _MeadowBrushEnabled("Painted brush weight",Float)=0 _BasinPigment("Same authored basin pigment",2D)="white"{} _BasinPigmentEnabled("Continuous geological pigment",Float)=0 _MeadowSourceMean("Measured source pigment mean",Vector)=(.5,.5,.25,1) _ExistingPathDistance("Existing authored earth distance",2D)="white"{} _ExistingPathEnabled("Path distance readability",Float)=0 }
 SubShader {Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_FaultPigment); SAMPLER(sampler_FaultPigment);
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 TEXTURE2D(_GroundDetail); SAMPLER(sampler_GroundDetail);
 TEXTURE2D(_MeadowBrush); SAMPLER(sampler_MeadowBrush);
 TEXTURE2D(_RegionalGrass); SAMPLER(sampler_RegionalGrass);
 TEXTURE2D(_RegionalEarth); SAMPLER(sampler_RegionalEarth);
 TEXTURE2D(_RegionalSlate); SAMPLER(sampler_RegionalSlate);
 TEXTURE2D(_RegionalRelief); SAMPLER(sampler_RegionalRelief);
 TEXTURE2D(_RegionalWater); SAMPLER(sampler_RegionalWater);
 TEXTURE2D(_PathEarth); TEXTURE2D(_PathCobble);
 TEXTURE2D(_BasinPigment); SAMPLER(sampler_BasinPigment);
 TEXTURE2D(_ExistingPathDistance); SAMPLER(sampler_ExistingPathDistance);
 CBUFFER_START(UnityPerMaterial)
 float4 _CanopyCenterAspect, _CanopyHalfSize, _CanopyRight, _CanopyUp;
 float _ValoriaLandFinish;
 float _CanopyFoot;float _PaintedSoftEdge;float4 _HiddenCrossing;float4 _BaseColor;float4 _BaseMap_ST;float4 _RegionOrigin;float4 _BoundaryColour;float _Fade;float _Baked;float _BoundaryWeight;float _GroundDetailStrength;float _MineralEmission;float _MeadowFinish;float _WaterSurface;float _GeologicalRock;float _QuarryFloor;float _MeadowBrushEnabled;float4 _MeadowSourceMean;float _ExistingPathEnabled;float _BasinPigmentEnabled;
 CBUFFER_END
 UNITY_INSTANCING_BUFFER_START(PerTree)
 UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTint)
 UNITY_INSTANCING_BUFFER_END(PerTree)
 struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 p:SV_POSITION;float3 normal:TEXCOORD0;float2 uv:TEXCOORD1;float3 world:TEXCOORD2;half geographicLight:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID};
 V vert(A a){V o;o.geographicLight=1;UNITY_SETUP_INSTANCE_ID(a);UNITY_TRANSFER_INSTANCE_ID(a,o);o.world=TransformObjectToWorld(a.positionOS.xyz);
 o.normal=TransformObjectToWorldNormal(a.normalOS);
 #if defined(VALORIA_PAINTED_CANOPY)
 // Fit the painting inside the orthographic projection of its canonical volume.
 // The CPU sees the original bounds at every heading and scale.
 float3 x=TransformObjectToWorldDir(float3(_CanopyHalfSize.x,0,0),false);
 float3 y=TransformObjectToWorldDir(float3(0,_CanopyHalfSize.y,0),false);
 float3 z=TransformObjectToWorldDir(float3(0,0,_CanopyHalfSize.z),false);
 float3 right=_CanopyRight.xyz,up=_CanopyUp.xyz;
 float2 extent=float2(abs(dot(x,right))+abs(dot(y,right))+abs(dot(z,right)),
                      abs(dot(x,up))+abs(dot(y,up))+abs(dot(z,up)));
 float aspect=_CanopyCenterAspect.w;
 float3 center=TransformObjectToWorld(_CanopyCenterAspect.xyz);
 float2 footOffset=-float2(dot(y,right),dot(y,up));
 float maxWidth=2*max(0,extent.x-abs(footOffset.x));
 float maxHeight=max(0,min((extent.y+footOffset.y)/_CanopyFoot,(extent.y-footOffset.y)/(1-_CanopyFoot)));
 float width=min(maxWidth,maxHeight*aspect);
 float height=width/aspect;
 float left=footOffset.x-width*.5;
 float bottom=footOffset.y-height*_CanopyFoot;
 // Derive the vertical coordinate from geometry instead of imported glTF UV orientation.
 float top=saturate(.5+.5*(a.positionOS.y-_CanopyCenterAspect.y)/max(_CanopyHalfSize.y,.0001));
 a.uv.y=top;
 o.world=center+right*(left+width*a.uv.x)+up*(bottom+height*top);
 o.normal=float3(0,1,0);
 #endif
 o.p=TransformWorldToHClip(o.world);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);return o;}
 ENDHLSL
 Pass { Name "ForwardLit" Tags {"LightMode"="UniversalForward"} Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex forwardVert
 #pragma multi_compile_instancing
 #pragma multi_compile_local _ VALORIA_PAINTED_CANOPY
 #pragma fragment frag
 #pragma multi_compile _ LOD_FADE_CROSSFADE
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
 #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
 V forwardVert(A a){
     V o=vert(a);
     if(_ValoriaLandFinish>.5){
         float2 uv=saturate((o.world.xz-_RegionOrigin.xz)/float2(1820,3600)+.5);
         half2 light=SAMPLE_TEXTURE2D_LOD(_RegionalRelief,sampler_RegionalRelief,uv,0).rg;
         #if defined(UNITY_COLORSPACE_GAMMA)
         half geographic=light.g;
         #else
         half geographic=light.r;
         #endif
         o.geographicLight=clamp(.93+(.5-geographic)*-.16,.85,1.10);
     }
     return o;
 }
 half4 frag(V i):SV_Target {
 UNITY_SETUP_INSTANCE_ID(i);
 // Only the original timber material instances enable this local replacement.
 if(_HiddenCrossing.w>.5 && abs(i.world.x-_HiddenCrossing.x)<30 && abs(i.world.z-_HiddenCrossing.z)<100)clip(-1);
 #ifdef LOD_FADE_CROSSFADE
 float lodDither=frac(52.9829189*frac(dot(floor(i.p.xy),float2(.06711056,.00583715))));
 clip(unity_LODFade.x-(unity_LODFade.x<0?-lodDither:lodDither));
 #endif
 half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor*UNITY_ACCESS_INSTANCED_PROP(PerTree,_InstanceTint);clip(c.a-lerp(.35h,.025h,_PaintedSoftEdge));
 float d=frac(52.9829189*frac(dot(floor(i.p.xy),float2(.06711056,.00583715))));clip(_Baked>.5?_Fade-d:d-_Fade);
 #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
 float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
 #else
 float4 shadowCoord=TransformWorldToShadowCoord(i.world);
 #endif
 if(_QuarryFloor>.5){
     float2 q=(i.uv-.5)*2;
     float edge=length(q)+.045*sin(q.x*19+q.y*11)+.03*sin(q.y*27-q.x*9);
     clip(1-smoothstep(.83,1.03,edge)-d);
 }
 Light l=GetMainLight(shadowCoord);
 // The AG sector camera is within 300 m; continental cameras are not.
 // Respect URP shadow distance instead of sampling beyond its cascade coverage.
 float shadow=lerp(l.shadowAttenuation,1,GetMainLightShadowFade(i.world));
 float ndl=dot(normalize(i.normal),l.direction);
 float diffuse=_WaterSurface>.5?abs(ndl):saturate(ndl);
 // Geological pigment is continuous across material slots, on the same
 // physical source surface. Unity imported UVs use Blender's original V.
 float2 groundPosition=i.world.xz-_RegionOrigin.xz;
 float basinRadius=distance(groundPosition,float2(-260,150));
 if(_BasinPigmentEnabled>.5&&_MeadowFinish>.5&&basinRadius<130){
     float2 basinUV=(groundPosition-float2(-430,15))/float2(320,275);
     half3 basin=SAMPLE_TEXTURE2D(_BasinPigment,sampler_BasinPigment,basinUV).rgb;
     c.rgb=lerp(c.rgb,basin,1-smoothstep(115,130,basinRadius));
 }
 half3 sourcePigment=c.rgb;
 float2 detailUV=(i.world.xz-_RegionOrigin.xz)/float2(21.1875,12.4921875);
 float2 rotatedDetail=float2(detailUV.x*.8-detailUV.y*.6,detailUV.x*.6+detailUV.y*.8)+float2(.37,.61);
 half4 detailA=SAMPLE_TEXTURE2D(_GroundDetail,sampler_GroundDetail,detailUV);
 half4 detailB=SAMPLE_TEXTURE2D(_GroundDetail,sampler_GroundDetail,rotatedDetail);
 half3 grain=detailA.rgb+detailB.rgb;
 // Alpha carries the AF-derived 2m band, RGB the unchanged close micro-grain.
 // Keep the regional signal instead of asking sub-pixel detail to survive mipmapping.
 float footprint=max(length(ddx(detailUV)),length(ddy(detailUV)));
 half meso=detailA.a+detailB.a;
 grain=lerp(grain,half3(meso,meso,meso),smoothstep(.015,.07,footprint));
 // The same AF grain must survive regional zoom beside the retained core.
 // The existing mip chain/aniso filter performs minification; an additional
 // early derivative fade erased detail only on the extension and exposed a square.
 c.rgb*=lerp(half3(1,1,1),grain,_GroundDetailStrength);
 // Preserve the source's close grass grain and paths. Compress the broad
 // colour contrast with pixel footprint so overview never becomes camouflage.
 if(_MeadowFinish>.5){
     float2 q=i.world.xz-_RegionOrigin.xz;
     float metresPerPixel=max(length(ddx(i.world.xz)),length(ddy(i.world.xz)));
     // The four actual source textures have different colour/value means.
     // Normalise classification; display one common grass/detail field.
     half3 relative=sourcePigment/max(_MeadowSourceMean.rgb,half3(.01,.01,.01));
     half grass=1-smoothstep(1.04,1.20,relative.r/max(.001,relative.g));
     half3 palette=lerp(half3(.60,.64,.28),half3(.52,.56,.27),_ValoriaLandFinish);
     #ifndef UNITY_COLORSPACE_GAMMA
     palette=SRGBToLinear(palette);
     #endif
     float groundWeight=grass;
     if(_BasinPigmentEnabled>.5)groundWeight*=smoothstep(55,125,basinRadius);
     half3 unified=relative*palette;
     if(_MeadowBrushEnabled>.5){
         // The same city pigments remain legible as fine brushwork resolves into broad tones.
         float2 brushUV=q/6.5;
         float2 rotated=float2(brushUV.x*.8-brushUV.y*.6,brushUV.x*.6+brushUV.y*.8);
         half3 closePaint=lerp(SAMPLE_TEXTURE2D(_MeadowBrush,sampler_MeadowBrush,brushUV).rgb,
             SAMPLE_TEXTURE2D(_MeadowBrush,sampler_MeadowBrush,rotated*.59).rgb,.16);
         half3 glade=SAMPLE_TEXTURE2D(_MeadowBrush,sampler_MeadowBrush,q/86+float2(.27,.43)).rgb;
         half3 range=SAMPLE_TEXTURE2D(_MeadowBrush,sampler_MeadowBrush,rotated*6.5/252+float2(.61,.19)).rgb;
         half3 farPaint=lerp(glade,range,.25);
         half strategic=smoothstep(.65,7.2,metresPerPixel);
         half tint=clamp(1+dot(farPaint-closePaint,half3(.25,.64,.11))*.36,.89,1.11);
         unified=lerp(closePaint,farPaint,strategic*.67)*lerp(1,tint,strategic*.48);
         float2 terrainUV=q/15;
         half3 continental=SAMPLE_TEXTURE2D(_RegionalGrass,sampler_RegionalGrass,terrainUV).rgb;
         half3 variety=SAMPLE_TEXTURE2D(_RegionalGrass,sampler_RegionalGrass,rotated*(6.5/15)*.37).rgb;
         unified=lerp(lerp(continental,variety,.29),unified,lerp(.98,.84,strategic));
     }
     c.rgb=lerp(c.rgb,unified,groundWeight);
     // Use one soft meadow light response. Keep real cast shadows and the
     // slope's highlights; dark macro bands must not make a second map.
     diffuse=lerp(diffuse,max(diffuse,saturate(l.direction.y)),groundWeight*.85);
     if(_ExistingPathEnabled>.5){
         float distanceMetres=SAMPLE_TEXTURE2D(_ExistingPathDistance,sampler_ExistingPathDistance,i.uv).r*16;
         float width=lerp(.35,3.3,smoothstep(.3,4.5,metresPerPixel));
         float readable=(1-smoothstep(width,width+1.8,distanceMetres))*smoothstep(.15,.7,metresPerPixel)*.32;
         half4 cityDirt=SAMPLE_TEXTURE2D(_PathEarth,sampler_MeadowBrush,q/6.5+float2(.17,.09));
         half3 soil=SAMPLE_TEXTURE2D(_RegionalEarth,sampler_RegionalEarth,q*(.94/15)).rgb;
         half3 earth=lerp(soil,cityDirt.rgb,cityDirt.a*.75);
         float2 pavingUV=q/float2(5.7,11.4)+float2(.12,.24);
         pavingUV.x=.22+.56*abs(frac(pavingUV.x*.5)*2-1);
         half4 cobble=SAMPLE_TEXTURE2D(_PathCobble,sampler_MeadowBrush,pavingUV);
         earth=lerp(earth,cobble.rgb,(1-smoothstep(55,138,length(q)))*cobble.a*.65);
         float closePath=(1-smoothstep(width,width+1.8,distanceMetres))*(1-grass)*
                         (1-smoothstep(.25,1.0,metresPerPixel));
         c.rgb=lerp(c.rgb,earth,max(readable,closePath));
     }
 }
 if(_GeologicalRock>.5||(_BasinPigmentEnabled>.5&&_MeadowFinish>.5)){
     // Flat sediment belongs to the dark interior; deposited layers describe
     // the sloping walls. This slope distinction keeps the wound below ground
     // instead of reading as a pale striped ribbon across the landscape.
     float wall=1-smoothstep(.48,.86,abs(normalize(i.normal).y));
     // Angular variation follows the newly cut facets; no sinusoidal contour lines.
     float2 facet=floor((i.world.xz-_RegionOrigin.xz)/3.7);
     float fleck=frac(sin(dot(facet,float2(12.9898,78.233)))*43758.5453);
     float wound=1-smoothstep(55,125,distance(i.world.xz-_RegionOrigin.xz,float2(-260,150)));
     c.rgb*=lerp(1,lerp(.84,1.02,wall)*lerp(.91,1.08,fleck),wound);


 }
 if(_GeologicalRock>.5){
     half3 slatePigment=SAMPLE_TEXTURE2D(_RegionalSlate,sampler_RegionalSlate,groundPosition*(.61/15)).rgb;
     c.rgb=lerp(c.rgb,slatePigment,.34);
 }
 if(_ValoriaLandFinish>.5 && (_MeadowFinish>.5 || _GeologicalRock>.5)){
     // The donor atlas is registered against Main's identical production-region faults.
     // Only the pigment reaches these triangles; the physical relief supplies their depth.
     float2 faultUV=(groundPosition-float2(-416,0))/float2(320,288);
     float2 dx=ddx(faultUV),dy=ddy(faultUV);
     if(all(faultUV>=0) && all(faultUV<=1)){
         half4 fault=SAMPLE_TEXTURE2D_GRAD(_FaultPigment,sampler_FaultPigment,faultUV,dx,dy);
         half4 apron=SAMPLE_TEXTURE2D_LOD(_FaultPigment,sampler_FaultPigment,faultUV,5);
         half shattered=smoothstep(.018,.39,apron.a)*(1-fault.a);
         half3 weathered=lerp(c.rgb,apron.rgb,.66)*half3(.74,.67,.85);
         c.rgb=lerp(c.rgb,weathered,shattered*.79);
   half glow=smoothstep(.021,.43,min(fault.b-fault.g,fault.r-fault.g));
   // Pigment isolates the interior seam. Preserve the illuminated rock lip
   // while violet reflected light reaches the near wall of the opening.
   half violetExcess=max(0,min(fault.b-fault.g,fault.r-fault.g));
   half bounce=smoothstep(.002,.026,violetExcess);
   half pulse=.88+.12*sin(_Time.y*.71+faultUV.x*11-faultUV.y*5);
   fault.rgb=fault.rgb*lerp(half3(1,1,1),half3(.86,.81,1.08),bounce)
          +half3(.34,.069,.53)*glow*pulse+half3(.032,.009,.054)*bounce;
   half rockValue=dot(fault.rgb,half3(.29,.57,.14));
   half seam=smoothstep(.03,.33,violetExcess);
   fault.rgb*=lerp(.83,1.10,smoothstep(.018,.28,rockValue));
   fault.rgb+=half3(.14,.022,.23)*seam*pulse;
   fault.rgb+=half3(.047,.006,.087)*smoothstep(.004,.045,violetExcess)*bounce;
   c.rgb=lerp(c.rgb,fault.rgb,fault.a);
  }
 }
 if(_WaterSurface>.5){
     half3 currentPaint=SAMPLE_TEXTURE2D(_RegionalWater,sampler_RegionalWater,groundPosition*(.81/15)+float2(0,_Time.y*.012)).rgb;
     c.rgb=lerp(c.rgb,currentPaint,.72);
 }
 c.rgb*=i.geographicLight;
 half3 originalPigment=c.rgb;
 #if !defined(VALORIA_PAINTED_CANOPY)
 if(_Baked<.5)c.rgb*=(half3(.40,.43,.46)+half3(.60,.57,.54)*diffuse*shadow);
 #endif
 #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX) || USE_CLUSTER_LIGHT_LOOP
 if(_Baked<.5&&distance(i.world.xz-_RegionOrigin.xz,float2(-260,150))<180){
     InputData inputData=(InputData)0;
     inputData.positionWS=i.world;inputData.normalWS=normalize(i.normal);
     inputData.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
     inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);
     uint pixelLightCount=GetAdditionalLightsCount();
     LIGHT_LOOP_BEGIN(pixelLightCount)
         Light interior=GetAdditionalLight(lightIndex,inputData.positionWS,half4(1,1,1,1));
         // Leave the established cool sky fill unchanged. Only the authored
         // mineral sources light the actual inward-facing geological walls.
         if(interior.color.b>interior.color.g*1.2&&interior.color.r>interior.color.g*1.2)
             c.rgb+=originalPigment*interior.color*interior.distanceAttenuation*interior.shadowAttenuation*saturate(dot(inputData.normalWS,interior.direction));
     LIGHT_LOOP_END
 }
 #endif
 // Only the existing exposed central mineral receives this material value.
 // This is emissive geology on the actual ground, never a portal or icon.
 c.rgb+=originalPigment*(_MineralEmission*smoothstep(.004,.04,originalPigment.b-originalPigment.g));
 if(_GeologicalRock>.5){
     float radius=distance(i.world.xz-_RegionOrigin.xz,float2(-260,150));
     float vein=smoothstep(1.8,2.8,originalPigment.b/max(.02,originalPigment.g))*smoothstep(.035,.12,originalPigment.b-originalPigment.g);
     vein*=1-smoothstep(18,75,radius);
     c.rgb+=half3(.30,.045,.48)*vein*.75;
     c.rgb+=half3(.65,.30,.85)*(1-smoothstep(1,5,radius));
 }
 float2 region=i.world.xz-_RegionOrigin.xz;
 // Peripheral atmosphere over the already authored continuation; logical region bounds are unchanged.
 // Reveal existing continuation; broad terrain-following peripheral banks replace the oval cutout.
 float side=abs(region.y)/2110.0;
 float transverse=abs(region.x)/1260.0;
 float irregular=.07*sin(region.y*.0031+1.3)+.035*cos(region.x*.006-region.y*.002);
 float rim=max(side+irregular,transverse-.045*sin(region.y*.004));
 float atmosphere=smoothstep(.86,1.17,rim)*_BoundaryWeight;
 // Existing sea remains, but no ink-dark stripe at the edge of the continental view.
 float coastHaze=smoothstep(560,940,region.x+35*sin(region.y*.002+1));
 atmosphere=max(atmosphere,coastHaze*_BoundaryWeight);
 return half4(lerp(c.rgb,_BoundaryColour.rgb,atmosphere),lerp(1.0h,c.a,_PaintedSoftEdge));
 }
 ENDHLSL
 }
 Pass { Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"} ZWrite On ZTest LEqual ColorMask 0 Cull Off
 HLSLPROGRAM
 #pragma vertex shadowVert
 #pragma multi_compile_instancing
 #pragma multi_compile_local _ VALORIA_PAINTED_CANOPY
 #pragma multi_compile _ LOD_FADE_CROSSFADE
 #pragma fragment shadowFrag
 float3 _LightDirection;
 V shadowVert(A a){V o=vert(a);o.p=TransformWorldToHClip(ApplyShadowBias(o.world,o.normal,_LightDirection));
 #if UNITY_REVERSED_Z
 o.p.z=min(o.p.z,o.p.w*UNITY_NEAR_CLIP_VALUE);
 #else
 o.p.z=max(o.p.z,o.p.w*UNITY_NEAR_CLIP_VALUE);
 #endif
 return o;}
 half4 shadowFrag(V i):SV_Target {
 UNITY_SETUP_INSTANCE_ID(i);
 // Only the original timber material instances enable this local replacement.
 if(_HiddenCrossing.w>.5 && abs(i.world.x-_HiddenCrossing.x)<30 && abs(i.world.z-_HiddenCrossing.z)<100)clip(-1);
 #ifdef LOD_FADE_CROSSFADE
 float lodDither=frac(52.9829189*frac(dot(floor(i.p.xy),float2(.06711056,.00583715))));
 clip(unity_LODFade.x-(unity_LODFade.x<0?-lodDither:lodDither));
 #endif
 float detailDither=frac(52.9829189*frac(dot(floor(i.p.xy),float2(.06711056,.00583715))));clip(detailDither-_Fade);
 clip(.5-_Baked);clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a*_BaseColor.a-.35);return 0;}
 ENDHLSL
 }
 }
}

