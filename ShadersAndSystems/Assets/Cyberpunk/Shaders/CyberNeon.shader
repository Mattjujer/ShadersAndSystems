Shader "ShadersAndSystems/Cyberpunk/Neon"
{
 Properties {
 [HDR] _Color("Emission",Color)=(0.1,3,4,1)
 _MainTex("Font or display",2D)="white"{} _Text("Font alpha",Float)=0
 _Scanlines("Display scanlines",Range(0,1))=0 _Flicker("Flicker",Range(0,1))=0
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
 Cull Off
 Pass {
 Tags { "LightMode"="UniversalForward" }
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial) float4 _Color; float _Text,_Scanlines,_Flicker; CBUFFER_END
 struct A { float4 p:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
 struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float fog:TEXCOORD1; float4 color:COLOR; };
 V Vert(A i) { V o; o.p=TransformObjectToHClip(i.p.xyz); o.uv=i.uv; o.color=i.color; o.fog=ComputeFogFactor(o.p.z); return o; }
 half4 Frag(V i):SV_Target {
 float alpha=lerp(1,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a,_Text); clip(alpha-0.35);
 float scan=1-_Scanlines*(0.2+0.12*sin(i.uv.y*420+_Time.y*3));
 float flick=1-_Flicker*pow(saturate(sin(_Time.y*17.3)*sin(_Time.y*3.71)),14);
 return half4(MixFog(_Color.rgb*scan*flick,i.fog),1);
 }
 ENDHLSL
 }
 }
}
