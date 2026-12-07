Shader "ShadersAndSystems/Stylized Particle"
{
    // Toon particles: a shape field (R) is eroded by particle alpha, giving hard, graphic
    // dissolves instead of soft fades. Optional toon lighting from the global Stylized Look.
    Properties
    {
        [NoScaleOffset] _ShapeTex ("Shape field (R)", 2D) = "white" {}
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        [HDR] _CoreColor ("Core color", Color) = (1, 1, 1, 1)
        _CoreThreshold ("Core threshold (1 = off)", Range(0, 1)) = 1
        [HDR] _EdgeColor ("Edge color", Color) = (0, 0, 0, 1)
        _EdgeWidth ("Edge width (0 = off)", Range(0, 0.5)) = 0
        _Softness ("Edge softness", Range(0.001, 0.5)) = 0.04
        [Enum(Erode, 0, Fade, 1)] _AlphaMode ("Particle alpha", Float) = 0
        _NoiseStrength ("Noise distortion", Range(0, 1)) = 0.25
        _NoiseScale ("Noise scale", Range(0.5, 8)) = 2.5
        _NoiseSpeed ("Noise speed", Range(0, 3)) = 0.4
        _Lit ("Toon lighting", Range(0, 1)) = 0
        _SoftDistance ("Soft intersection (m)", Range(0, 3)) = 0.4
        _CameraFade ("Near camera fade (m)", Range(0, 5)) = 0.8
        _FogAmount ("Look fog", Range(0, 1)) = 1
        [Enum(Alpha, 10, Additive, 1)] _DstBlend ("Blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "StylizedParticle"
            Tags { "LightMode"="UniversalForward" }
            Blend One [_DstBlend]
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StylizedVFXCommon.hlsl"

            TEXTURE2D(_ShapeTex); SAMPLER(sampler_ShapeTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _CoreColor, _EdgeColor;
                half _CoreThreshold, _EdgeWidth, _Softness, _AlphaMode, _NoiseStrength, _NoiseScale, _NoiseSpeed;
                half _Lit, _SoftDistance, _CameraFade, _FogAmount, _DstBlend;
            CBUFFER_END

            // Vertex streams set by StylizedParticlePreset: Position, Color, UV, StableRandom.x (uv.z).
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float3 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 uv : TEXCOORD1; half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float2 uv = i.uv.xy;
                float seed = i.uv.z * 61.7;
                float n = VfxFbm(uv * _NoiseScale + seed + float2(0, -_Time.y * _NoiseSpeed));
                float2 warped = uv + (n - 0.5) * _NoiseStrength * 0.25;
                float shape = SAMPLE_TEXTURE2D(_ShapeTex, sampler_ShapeTex, warped).r + (n - 0.5) * _NoiseStrength * 0.5;

                float erosion = _AlphaMode < 0.5 ? 1 - i.color.a : 0;
                float fade = _AlphaMode < 0.5 ? 1 : i.color.a;
                float soft = max(_Softness, fwidth(shape));
                float mask = smoothstep(erosion, erosion + soft, shape);
                clip(mask - 0.002);

                half3 color = i.color.rgb * _Color.rgb;
                color = lerp(color, _CoreColor.rgb, smoothstep(_CoreThreshold, _CoreThreshold + soft, shape));
                if (_EdgeWidth > 0.0001)
                    color = lerp(color, _EdgeColor.rgb, 1 - smoothstep(erosion + _EdgeWidth, erosion + _EdgeWidth + soft, shape));

                if (_Lit > 0.001)
                {
                    // Fake sphere normal from the billboard so puffs get a lit and a shaded side.
                    float2 p = (uv - 0.5) * 2;
                    float3 normalWS = normalize(UNITY_MATRIX_V[0].xyz * p.x + UNITY_MATRIX_V[1].xyz * p.y
                        + UNITY_MATRIX_V[2].xyz * sqrt(saturate(1 - dot(p, p)) + 0.05));
                    Light light = GetMainLight();
                    half3 ramp = LookRamp(saturate(dot(normalWS, light.direction) * 0.5 + 0.5));
                    half3 lit = color * (light.color * lerp(LookShadowColor(), 1, ramp) + LookAmbient(normalWS));
                    color = lerp(color, lit, _Lit);
                }

                float alpha = mask * fade * _Color.a
                    * VfxDepthFade(i.positionCS, i.positionWS, _SoftDistance)
                    * VfxCameraFade(i.positionWS, _CameraFade * 0.3, _CameraFade);
                if (_DstBlend < 5) color *= 1 - LookFogAmount(i.positionWS) * _FogAmount;   // additive: fade out
                else color = lerp(color, LookApplyFog(color, i.positionWS), _FogAmount);   // alpha: fog color
                return half4(LookDebugValue(color) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
