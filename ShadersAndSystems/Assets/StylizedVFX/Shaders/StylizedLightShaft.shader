Shader "ShadersAndSystems/Stylized Light Shaft"
{
    // Graphic god rays on crossed planes (built by LightShaftGroup). Color comes from the
    // main light, so shafts follow the Stylized Look sun, golden hour or moonlight.
    Properties
    {
        [HDR] _Color ("Tint", Color) = (1, 0.96, 0.85, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.3
        _SideSoftness ("Side softness", Range(0.01, 1)) = 0.5
        _FadeIn ("Fade in (source)", Range(0.01, 1)) = 0.35
        _FadeOut ("Fade out (ground)", Range(0.01, 1)) = 0.25
        _StripeCount ("Stripes", Range(1, 12)) = 4
        _StripeAmount ("Stripe contrast", Range(0, 1)) = 0.6
        _Drift ("Stripe drift", Range(0, 1)) = 0.08
        _PulseSpeed ("Pulse speed", Range(0, 3)) = 0.6
        _Banding ("Toon banding", Range(0, 1)) = 0.7
        _Bands ("Bands", Range(2, 6)) = 3
        _SoftDistance ("Soft intersection (m)", Range(0, 5)) = 1.5
        _NearFade ("Near camera fade (m)", Range(0, 20)) = 9
        [ToggleUI] _LookDriven ("Strength follows look haze", Float) = 1
        _ClearAmount ("Strength without haze", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "StylizedLightShaft"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StylizedVFXCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity, _SideSoftness, _FadeIn, _FadeOut, _StripeCount, _StripeAmount, _Drift, _PulseSpeed;
                half _Banding, _Bands, _SoftDistance, _NearFade, _LookDriven, _ClearAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float3 uv : TEXCOORD2; half4 color : COLOR;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv; o.color = input.color;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float side = smoothstep(0, _SideSoftness, 1 - abs(i.uv.x * 2 - 1));
                float along = smoothstep(0, _FadeIn, i.uv.y) * (1 - smoothstep(1 - _FadeOut, 1, i.uv.y));
                float phase = i.uv.z;
                float stripes = VfxNoise(float2(i.uv.x * _StripeCount + phase * 7 + _Time.y * _Drift, phase * 3));
                stripes = lerp(1, smoothstep(0.3, 0.7, stripes), _StripeAmount);
                float pulse = 0.75 + 0.25 * sin(_Time.y * _PulseSpeed + phase * 6.2831);

                float3 viewWS = normalize(_WorldSpaceCameraPos - i.positionWS);
                float facing = smoothstep(0.08, 0.5, abs(dot(normalize(i.normalWS), viewWS)));
                float intensity = side * along * stripes * pulse * facing * i.color.a;
                // Quantize into a few flat steps: reads as painted light, not a gradient.
                float banded = floor(intensity * _Bands + 0.25) / _Bands;
                intensity = lerp(intensity, banded, _Banding);
                intensity *= VfxDepthFade(i.positionCS, i.positionWS, _SoftDistance)
                    * VfxCameraFade(i.positionWS, _NearFade * 0.25, _NearFade)
                    * (1 - LookFogAmount(i.positionWS));
                // Rays read best through haze: full strength with low fog, subtle on clear days.
                if (_LookDriven > 0.5 && LookReady())
                    intensity *= lerp(_ClearAmount, 1, saturate(_LookHeightFogParams.z * 2.5));

                Light light = GetMainLight();
                half3 color = _Color.rgb * light.color * intensity * _Intensity;
                return half4(LookDebugValue(color), 0);
            }
            ENDHLSL
        }
    }
}
