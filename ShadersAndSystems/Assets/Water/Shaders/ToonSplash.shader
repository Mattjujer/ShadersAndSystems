Shader "ShadersAndSystems/Toon Splash"
{
    Properties
    {
        _Tint ("Droplet color", Color) = (0.93, 0.99, 1, 1)
        _RimColor ("Toon rim", Color) = (0.35, 0.83, 0.94, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" }
        Pass
        {
            Name "ToonDrops"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WaterWaves.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _RimColor;
                float4 _WaterWaves;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.color = input.color;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                float height;
                float2 slope;
                WaterWaves(input.positionWS.xz, _WaterWaves.x, _WaterWaves.y, _WaterWaves.z, height, slope);
                // Gotas que vuelven al agua desaparecen sin consultas de colision por particula.
                clip(input.positionWS.y - (_WaterWaves.w + height) + 0.015);
                float2 p = input.uv * 2 - 1;
                p.x /= lerp(0.7, 0.42, saturate(p.y * 0.5 + 0.5));
                float radius = length(p);
                float aa = max(fwidth(radius), 0.025);
                half alpha = (1 - smoothstep(1 - aa, 1 + aa, radius)) * input.color.a;
                clip(alpha - 0.01);
                half3 color = lerp(_Tint.rgb, _RimColor.rgb, smoothstep(0.62, 0.8, radius) * 0.55) * input.color.rgb;
                return half4(MixFog(color, input.fog), alpha * _Tint.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
