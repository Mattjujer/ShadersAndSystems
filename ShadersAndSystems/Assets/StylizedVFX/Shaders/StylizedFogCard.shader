Shader "ShadersAndSystems/Stylized Fog Card"
{
    // Fake volumetric mist: camera-facing (upright) cards built by FogCardVolume. Cloud-like
    // cut edges, two-tone shading, soft scene intersection and opacity driven by the look's
    // low fog, so banks appear in misty moods and thin out on clear days.
    Properties
    {
        _Color ("Color", Color) = (0.86, 0.9, 0.92, 1)
        [ToggleUI] _UseLookColor ("Use look low-fog color", Float) = 1
        _Opacity ("Opacity", Range(0, 1)) = 0.6
        _BottomShade ("Bottom shade", Range(0, 1)) = 0.78
        _Threshold ("Edge threshold", Range(0, 0.9)) = 0.22
        _Softness ("Edge softness", Range(0.01, 0.6)) = 0.18
        _NoiseScale ("Noise scale", Range(0.5, 6)) = 2.2
        _NoiseStrength ("Noise strength", Range(0, 1)) = 0.55
        _NoiseSpeed ("Drift speed", Range(0, 1)) = 0.05
        _Aspect ("Card height / width", Range(0.2, 1.5)) = 0.45
        [ToggleUI] _LookDriven ("Opacity follows look low fog", Float) = 1
        _LookBase ("Opacity without low fog", Range(0, 1)) = 0.03
        _LookGain ("Low fog gain", Range(0, 3)) = 1.6
        _SoftDistance ("Soft intersection (m)", Range(0, 6)) = 2
        _NearFade ("Near camera fade (m)", Range(0, 20)) = 6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "StylizedFogCard"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StylizedVFXCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _UseLookColor, _Opacity, _BottomShade, _Threshold, _Softness, _NoiseScale, _NoiseStrength, _NoiseSpeed;
                half _Aspect, _LookDriven, _LookBase, _LookGain, _SoftDistance, _NearFade;
            CBUFFER_END

            // uv0 = card corner (0..1), uv1 = card centre (object space) + width, color.a = random seed.
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 card : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 uv : TEXCOORD1; };

            Varyings Vertex(Attributes input)
            {
                Varyings o;
                float3 center = TransformObjectToWorld(input.card.xyz);
                float scale = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float width = input.card.w * scale;
                float3 toCamera = _WorldSpaceCameraPos - center;
                toCamera.y = 0;
                toCamera = dot(toCamera, toCamera) > 1e-4 ? normalize(toCamera) : float3(0, 0, -1);
                float3 right = normalize(cross(float3(0, 1, 0), toCamera));
                o.positionWS = center + right * (input.uv.x - 0.5) * width + float3(0, 1, 0) * (input.uv.y - 0.5) * width * _Aspect;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float3(input.uv, input.color.a);
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float2 p = (i.uv.xy - 0.5) * 2;
                float seed = i.uv.z * 37.3;
                float n = VfxFbm(i.uv.xy * _NoiseScale + seed + float2(_Time.y * _NoiseSpeed, 0));
                // Flat bottom, billowy top: mist sits on the ground.
                float blob = 1 - length(float2(p.x, p.y > 0 ? p.y * 1.15 : p.y * 0.8));
                float shape = blob + (n - 0.5) * _NoiseStrength;
                float alpha = smoothstep(_Threshold, _Threshold + _Softness, shape) * _Opacity;

                half3 baseColor = _UseLookColor > 0.5 && LookReady() ? _LookHeightFogColor.rgb : _Color.rgb;
                float tone = smoothstep(0.25, 0.75, i.uv.y + (n - 0.5) * 0.35);
                Light light = GetMainLight();
                half3 color = baseColor * lerp(_BottomShade, 1, tone) * lerp(1, saturate(light.color * 0.6 + 0.5), 0.35);

                if (_LookDriven > 0.5 && LookReady())
                    alpha *= saturate(_LookBase + _LookHeightFogParams.z * _LookGain);
                alpha *= VfxDepthFade(i.positionCS, i.positionWS, _SoftDistance)
                    * VfxCameraFade(i.positionWS, _NearFade * 0.3, _NearFade);
                color = LookApplyFog(color, i.positionWS);
                return half4(LookDebugValue(color), alpha);
            }
            ENDHLSL
        }
    }
}
