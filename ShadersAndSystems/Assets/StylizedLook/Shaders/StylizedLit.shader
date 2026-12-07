Shader "ShadersAndSystems/Stylized Lit"
{
    Properties
    {
        [Header(Color)]
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _VertexColorStrength ("Vertex color", Range(0, 1)) = 0
        [Header(Toon shading)]
        _RampOffset ("Shift terminator", Range(-0.5, 0.5)) = 0
        _ShadowTint ("Material shadow tint", Color) = (1, 1, 1, 1)
        _RimMultiplier ("Rim amount", Range(0, 2)) = 1
        _SpecMultiplier ("Specular amount", Range(0, 2)) = 1
        [Header(Emission)]
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [ToggleUI] _EmissionPractical ("Emission follows practical lights", Float) = 0
        [Header(Outline)]
        _OutlineWidth ("Outline width", Range(0, 4)) = 1
        _OutlineTint ("Outline tint", Color) = (1, 1, 1, 1)
        [Enum(MeshNormals, 0, SmoothedUV3, 1)] _OutlineNormals ("Outline normal source", Float) = 0
        [Header(Rendering)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadowTint, _EmissionColor, _OutlineTint;
            half _VertexColorStrength, _RampOffset, _RimMultiplier, _SpecMultiplier, _EmissionPractical;
            half _OutlineWidth, _OutlineNormals, _Cull;
        CBUFFER_END

        half3 SurfaceAlbedo(float2 uv, half4 vertexColor)
        {
            half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
            return albedo * lerp(half3(1, 1, 1), vertexColor.rgb, _VertexColorStrength);
        }
        ENDHLSL

        Pass
        {
            Name "StylizedForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "StylizedLook.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.color = input.color;
                return o;
            }

            // Banded attenuation keeps point lights graphic instead of photographic.
            half ToonAttenuation(half attenuation) { return round(saturate(attenuation) * 4) * 0.25; }

            half4 Fragment(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 albedo = SurfaceAlbedo(i.uv, i.color);
                if (_LookDebugView > 3.5) return half4(albedo, 1);
                if (_LookDebugView > 0.5 && _LookDebugView < 1.5) albedo = 0.75;

                float3 normalWS = normalize(i.normalWS) * IS_FRONT_VFACE(facing, 1, -1);
                float3 viewWS = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float castShadow = LookReady() ? _LookShadowParams.x : 1;
                half shadow = lerp(1, mainLight.shadowAttenuation, castShadow);

                // Half-Lambert coordinate into the art-directed ramp. Cast shadows push the
                // coordinate into the dark band so they read as the same shape language.
                float rampT = saturate(dot(normalWS, mainLight.direction) * 0.5 + 0.5 + _RampOffset);
                rampT = lerp(min(rampT, 0.42), rampT, shadow);
                half3 ramp = LookRamp(rampT);
                if (_LookDebugView > 2.5 && _LookDebugView < 3.5) return half4(ramp, 1);
                half litMask = dot(ramp, 1.0 / 3.0);

                half3 lightInShadow = LookShadowColor() * _ShadowTint.rgb;
                half3 color = albedo * mainLight.color * lerp(lightInShadow, 1, ramp);
                color += albedo * LookAmbient(normalWS);

                // Rim and specular use thresholds, not falloffs, so they stay as shapes.
                float fresnel = 1 - saturate(dot(normalWS, viewWS));
                float2 rimParams = LookReady() ? _LookRimParams.xy : float2(0.28, 0.04);
                half rim = smoothstep(1 - rimParams.x - rimParams.y, 1 - rimParams.x + rimParams.y, fresnel);
                rim *= lerp(1, litMask, LookReady() ? _LookRimParams.z : 1);
                half3 rimColor = LookReady() ? _LookRimColor.rgb : half3(0.4, 0.4, 0.4);
                color += rimColor * mainLight.color * rim * _RimMultiplier * lerp(1, albedo, 0.35);

                float3 halfWS = normalize(mainLight.direction + viewWS);
                float2 specParams = LookReady() ? _LookSpecParams.xy : float2(0.995, 0.002);
                half spec = smoothstep(specParams.x - specParams.y, specParams.x + specParams.y, dot(normalWS, halfWS)) * litMask;
                color += _LookSpecColor.rgb * mainLight.color * spec * _SpecMultiplier;

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half3 lightRamp = LookRamp(saturate(dot(normalWS, light.direction) * 0.5 + 0.5));
                    half attenuation = ToonAttenuation(light.distanceAttenuation * light.shadowAttenuation);
                    color += albedo * light.color * lightRamp * attenuation;
                LIGHT_LOOP_END
                #endif

                half3 emission = _EmissionColor.rgb;
                if (_EmissionPractical > 0.5) emission *= LookReady() ? _LookPractical.rgb * _LookPractical.w : 1;
                color += emission;

                color = LookApplyFog(color, i.positionWS);
                return half4(LookDebugValue(color), 1);
            }
            ENDHLSL
        }

        // Inverted hull outline. Width is constant in screen pixels (relative to 1080p),
        // thins with distance and is colored from the surface so lines are not flat black.
        Pass
        {
            Name "StylizedOutline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "StylizedLook.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0;
                float4 smoothNormal : TEXCOORD3; half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 normalOS = _OutlineNormals > 0.5 && dot(input.smoothNormal.xyz, input.smoothNormal.xyz) > 0.01
                    ? input.smoothNormal.xyz : input.normalOS;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float4 positionCS = TransformWorldToHClip(o.positionWS);
                float3 normalCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(normalOS));
                float2 direction = normalCS.xy;
                direction *= rsqrt(max(dot(direction, direction), 1e-6));
                direction.x *= _ScreenParams.y / _ScreenParams.x;

                float4 params = LookReady() ? _LookOutlineParams : float4(1.5, 0.6, 25, 90);
                float fade = 1 - saturate((positionCS.w - params.z) / max(params.w - params.z, 0.01));
                float width = params.x * _OutlineWidth * fade * (2.0 / 1080.0);
                positionCS.xy += direction * width * positionCS.w;
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.color = input.color;
                return o;
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                half3 albedo = SurfaceAlbedo(i.uv, i.color);
                half3 lineColor = LookReady() ? _LookOutlineColor.rgb : half3(0.14, 0.12, 0.16);
                float albedoMix = LookReady() ? _LookOutlineParams.y : 0.6;
                half3 color = lerp(lineColor, albedo * 0.3 + lineColor * 0.25, albedoMix) * _OutlineTint.rgb;
                color = LookApplyFog(color, i.positionWS);
                return half4(LookDebugValue(color), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
            }
            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }
            half Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 Fragment(Varyings i) : SV_Target
            {
                float3 normalWS = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octahedral = PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5;
                    return half4(PackFloat2To888(octahedral), 0);
                #else
                    return half4(normalWS, 0);
                #endif
            }
            ENDHLSL
        }
    }
    CustomEditor "ShadersAndSystems.Look.Editor.StylizedLitShaderGUI"
}
