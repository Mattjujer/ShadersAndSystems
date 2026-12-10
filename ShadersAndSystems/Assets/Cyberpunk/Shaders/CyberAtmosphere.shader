Shader "ShadersAndSystems/Cyberpunk/Atmosphere"
{
 Properties { [HDR] _Color("Tint",Color)=(0.2,0.5,0.6,0.12) _MainTex("Shape",2D)="white"{} _Speed("Drift",Float)=0.12 _Noise("Noise",Range(0,1))=0.7 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 Pass {
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial) half4 _Color;float _Speed,_Noise;CBUFFER_END
 struct A {float4 p:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;float3 ws:TEXCOORD1;};
 V Vert(A i){V o;o.ws=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.ws);o.uv=i.uv;o.color=i.color;return o;}
 half4 Frag(V i):SV_Target {
 float2 p=i.uv*2-1;
 float shape=pow(saturate(1-dot(p,p)),2);
 float n=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv*1.5+float2(_Time.y*_Speed, -_Time.y*_Speed*0.6)).r;
 float raw=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.p));
 float depth=LinearEyeDepth(raw,_ZBufferParams);
 float own=-TransformWorldToView(i.ws).z;
 float soft=saturate((depth-own)/0.8);
 return half4(_Color.rgb*i.color.rgb,shape*lerp(1,n*1.5,_Noise)*_Color.a*i.color.a*soft);
 }
 ENDHLSL
 }
 }
}
