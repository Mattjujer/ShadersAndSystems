Shader "ShadersAndSystems/Cyberpunk/Night Sky"
{
 Properties { _Zenith("Zenith", Color)=(0.008,0.012,0.04,1) _Horizon("City glow", Color)=(0.15,0.055,0.18,1) }
 SubShader {
 Tags { "Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "PreviewType"="Skybox" }
 Cull Off ZWrite Off
 Pass {
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Zenith, _Horizon;
 struct A { float4 p:POSITION; }; struct V { float4 p:SV_POSITION; float3 dir:TEXCOORD0; };
 float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
 float noise(float2 p) { float2 i=floor(p), f=frac(p); f=f*f*(3-2*f); return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y); }
 V Vert(A i) { V o; o.p=TransformObjectToHClip(i.p.xyz); o.dir=i.p.xyz; return o; }
 half4 Frag(V i):SV_Target {
 float3 d=normalize(i.dir); float h=saturate(d.y);
 float3 c=lerp(_Horizon.rgb,_Zenith.rgb,pow(h,0.45));
 float2 uv=d.xz/max(0.18,d.y+0.25)*1.3+float2(_Time.y*0.003,0);
 float cloud=noise(uv)*0.55+noise(uv*2.1)*0.3+noise(uv*4.3)*0.15;
 c+=float3(0.055,0.045,0.095)*smoothstep(0.45,0.8,cloud)*smoothstep(0,0.22,h);
 float3 moon=normalize(float3(0.025,0.51,0.90));
 float disk=1-smoothstep(0.027,0.029,length(d-moon));
 float cut=1-smoothstep(0.024,0.026,length(d-normalize(moon+float3(0.015,0.004,0))));
 c+=float3(1.1,0.85,0.68)*disk*(1-cut*0.95);
 c+=float3(0.12,0.09,0.13)*exp(-length(d-moon)*18);
 return half4(c,1);
 }
 ENDHLSL
 }
 }
}
