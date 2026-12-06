Shader "ShadersAndSystems/Toon Rain"
{
    Properties { _Tint ("Rain", Color) = (0.7, 0.88, 1, 0.55) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Tint; CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vertex(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            half4 Fragment(Varyings i) : SV_Target
            {
                float2 p = abs(i.uv * 2 - 1);
                float alpha = (1 - smoothstep(0.25, 0.9, p.x)) * (1 - smoothstep(0.35, 1, p.y));
                return half4(_Tint.rgb * i.color.rgb, alpha * i.color.a * _Tint.a);
            }
            ENDHLSL
        }
    }
}
