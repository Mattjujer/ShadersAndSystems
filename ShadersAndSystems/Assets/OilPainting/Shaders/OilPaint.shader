Shader "ShadersAndSystems/Oil Paint"
{
    Properties
    {
        [Header(Pigment)]
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Pigment color", Color) = (0.65, 0.34, 0.16, 1)
        _VertexColor ("Vertex color", Range(0, 1)) = 0
        _PaintVariation ("Pigment variation", Range(0, 0.6)) = 0.24
        _TemperatureVariation ("Warm and cool dabs", Range(0, 0.6)) = 0.22
        _Pastel ("Pastel pigment mixing", Range(0, 1)) = 0.25
        _DryBrush ("Dry brush scumble", Range(0, 1)) = 0.25
        [Header(Brushwork)]
        [NoScaleOffset] _BrushMap ("Layered pigment (linear RGBA)", 2D) = "gray" {}
        [NoScaleOffset] _BrushRelief ("Paint slopes (linear RGBA)", 2D) = "gray" {}
        [ToggleUI] _BakedBrush ("Use layered brush textures", Float) = 0
        _BrushScale ("Brushwork density", Range(0.1, 12)) = 1.2
        _BrushAngle ("Brush direction (degrees)", Range(-180, 180)) = 25
        _AngleVariation ("Direction variation", Range(0, 1)) = 0.65
        _BrushLength ("Dab length", Range(0.65, 1.6)) = 1.25
        _Impasto ("Paint relief", Range(0, 3)) = 1.2
        _Bristles ("Bristle ridges", Range(0, 1)) = 0.45
        _Canvas ("Canvas weave", Range(0, 1)) = 0.12
        [Header(Painted light)]
        _ShadowColor ("Shadow pigment", Color) = (0.30, 0.34, 0.43, 1)
        _LightColor ("Light pigment", Color) = (1, 0.89, 0.67, 1)
        _ValueSteps ("Value groups", Range(2, 12)) = 5
        _StepSoftness ("Value transition softness", Range(0.02, 1)) = 0.8
        _Wrap ("Light wrap", Range(0, 0.6)) = 0.2
        _Gloss ("Paint gloss", Range(0, 1)) = 0.38
        _Specular ("Raised paint highlights", Range(0, 1)) = 0.2
        _Unlit ("Unlit pigment (painted backdrops)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "OilPaintInput.hlsl"
        ENDHLSL
        Pass
        {
            Name "OilForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OilVertex
            #pragma fragment OilFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OilBrush.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float2 uv : TEXCOORD4;
                half4 color : COLOR;
                half fog : TEXCOORD5;
                half3 vertexLight : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings OilVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionOS = input.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(o.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.normalOS = input.normalOS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.color = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.vertexLight = VertexLighting(o.positionWS, o.normalWS);
                return o;
            }

            half4 OilFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 geometricNormal = normalize(i.normalWS);
                float3 normalOS = normalize(i.normalOS);
                OilSurface paint = OilSampleSurface(i.positionOS, normalOS);
                float2 weaveUV = i.uv * 420;
                float weaveFade = 1 - smoothstep(0.2, 0.8, max(length(ddx(weaveUV)), length(ddy(weaveUV))));
                float weave = sin(weaveUV.x * 6.283) * sin(weaveUV.y * 6.283) * weaveFade;
                // Object-space patterns stay attached when objects or the camera move.
                float objectScale = (length(GetObjectToWorldMatrix()._m00_m10_m20) +
                    length(GetObjectToWorldMatrix()._m01_m11_m21) + length(GetObjectToWorldMatrix()._m02_m12_m22)) / 3;
                float height = (paint.height + weave * _Canvas * 0.04) * _Impasto * 0.045 * objectScale / _BrushScale;
                float3 normal = _BakedBrush > 0.5 ? OilBakedNormal(normalOS, paint.gradientOS) : OilReliefNormal(i.positionWS, geometricNormal, height);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                albedo *= lerp(half3(1, 1, 1), i.color.rgb, _VertexColor);
                // Pigments are mixed as opaque paint: light dabs contain cream, dark dabs contain violet.
                // Multiplying the base color alone produces an embossed monochrome surface.
                half3 lightDab = lerp(albedo, _LightColor.rgb, 0.55);
                half3 darkDab = albedo * 0.48 + _ShadowColor.rgb * 0.05;
                albedo = lerp(albedo, lightDab, saturate(paint.pigment * _PaintVariation * 2.2));
                albedo = lerp(albedo, darkDab, saturate(-paint.pigment * _PaintVariation * 1.7));
                half3 warmDab = albedo * half3(1.08, 0.98, 0.86) + half3(0.10, 0.045, 0.015);
                half3 coolDab = albedo * half3(0.88, 0.94, 1.06) + _ShadowColor.rgb * 0.10;
                albedo = lerp(albedo, warmDab, saturate(paint.temperature * _TemperatureVariation * 1.8));
                albedo = lerp(albedo, coolDab, saturate(-paint.temperature * _TemperatureVariation * 1.8));
                albedo = max(albedo, 0);
                // Mix a little white pigment into the local color, keeping rich ochres and earths.
                albedo = lerp(albedo, sqrt(saturate(albedo)) * half3(1.0, 0.98, 0.96), _Pastel * 0.4);
                half3 chalk = lerp(albedo, half3(0.9, 0.85, 0.78), 0.35);
                albedo = lerp(albedo, chalk, saturate((paint.dry - 0.3) * 1.8) * _DryBrush);

                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(screenUV, 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light main = GetMainLight(shadowCoord);
                // Large forms use the geometric normal; the paint layer has its own small relief shadows.
                float lightValue = saturate((dot(geometricNormal, main.direction) + _Wrap) / (1 + _Wrap));
                lightValue = OilValues(saturate(lightValue + paint.pigment * _PaintVariation * 0.45));
                lightValue *= main.shadowAttenuation * main.distanceAttenuation;
                half3 shadowPigment = albedo * _ShadowColor.rgb * 0.50 + _ShadowColor.rgb * _Pastel * 0.12;
                half3 color = lerp(shadowPigment, albedo * _LightColor.rgb * main.color, lightValue);
                color += albedo * SampleSH(geometricNormal) * 0.38;
                float3 view = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                float spec = pow(saturate(dot(normal, SafeNormalize(main.direction + view))), lerp(12, 120, _Gloss));
                color += main.color * _LightColor.rgb * spec * _Specular * lightValue * lerp(0.4, 1.3, paint.height);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        color += albedo * light.color * OilValues(saturate(dot(normal, light.direction))) *
                            light.distanceAttenuation * light.shadowAttenuation;
                    }
                    #endif
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        color += albedo * light.color * OilValues(saturate(dot(normal, light.direction))) *
                            light.distanceAttenuation * light.shadowAttenuation;
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    color += albedo * i.vertexLight;
                #endif
                color = lerp(color, albedo, _Unlit);
                // Raking light across the actual surface exposes raised edges even on painted backdrops.
                // The fixed component represents the painting's studio light, not a screen-space overlay.
                float3 rake = SafeNormalize(main.direction + float3(-0.45, 0.6, -0.3));
                float relief = dot(normal, rake) - dot(geometricNormal, rake);
                color *= 1 + relief * 0.45;
                color += max(0, relief - 0.06) * _Specular * _LightColor.rgb * (0.25 + albedo * 0.45);
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
