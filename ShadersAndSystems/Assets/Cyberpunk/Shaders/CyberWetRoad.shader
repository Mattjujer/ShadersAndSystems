Shader "ShadersAndSystems/Cyberpunk/Wet Road"
{
 Properties {
 _BaseColor("Asphalt",Color)=(0.035,0.045,0.065,1)
 _Reflection("Reflection",Range(0,1))=0.65 _Wetness("Wetness",Range(0,1))=0.7
 _CyberReflectionTexture("Planar reflection",2D)="black"{}
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
 Pass {
 Tags { "LightMode"="UniversalForwardOnly" }
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile _ _ADDITIONAL_LIGHTS
 #pragma multi_compile _ _FORWARD_PLUS
 #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
 #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_CyberReflectionTexture); SAMPLER(sampler_CyberReflectionTexture);
 CBUFFER_START(UnityPerMaterial) half4 _BaseColor; float _Reflection,_Wetness; CBUFFER_END
 float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
 float noise(float2 p) { float2 i=floor(p),f=frac(p); f=f*f*(3-2*f); return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y); }
 struct A {float4 p:POSITION;float3 n:NORMAL;};
 struct V {float4 p:SV_POSITION;float3 ws:TEXCOORD0;float4 screen:TEXCOORD1;float fog:TEXCOORD2;};
 V Vert(A i) {V o;o.ws=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.ws);o.screen=ComputeScreenPos(o.p);o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 Frag(V i):SV_Target {
 float2 w=i.ws.xz;
 float pool=smoothstep(0.32,0.66,noise(w*0.42)+noise(w*1.1)*0.2)*_Wetness;
 float grain=hash(floor(w*90));
 float2 wave=float2(sin(w.y*25+_Time.y*1.1),sin(w.x*31-_Time.y))*0.00035;
 float2 distortion=(float2(noise(w*9),noise(w*9+42))-0.5)*0.003+wave;
 float3 normal=normalize(float3(distortion.x*3,1,distortion.y*3));
 InputData input=(InputData)0;
 input.positionWS=i.ws;input.positionCS=i.p;input.normalWS=normal;input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.ws);
 input.shadowCoord=TransformWorldToShadowCoord(i.ws);input.bakedGI=SampleSH(normal);input.shadowMask=half4(1,1,1,1);
 input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);
 SurfaceData s=(SurfaceData)0;s.albedo=_BaseColor.rgb*lerp(0.7,1.2,grain)*(1-pool*0.35);s.metallic=0;s.smoothness=lerp(0.35,0.92,pool);s.occlusion=1;s.alpha=1;
 half3 c=UniversalFragmentPBR(input,s).rgb;
 float2 uv=i.screen.xy/i.screen.w;
 half3 reflected=SAMPLE_TEXTURE2D(_CyberReflectionTexture,sampler_CyberReflectionTexture,uv+distortion*lerp(2,0.3,pool)).rgb;
 float fresnel=0.12+0.88*pow(1-saturate(dot(normal,input.viewDirectionWS)),3);
 c=lerp(c,reflected, saturate(_Reflection*fresnel*lerp(0.32,1,pool)));
 return half4(MixFog(c,i.fog),1);
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
