Shader "ShadersAndSystems/Water"
{
    Properties
    {
        _ShallowColor ("Shallow scattering", Color) = (0.08, 0.46, 0.40, 1)
        _DeepColor ("Deep scattering", Color) = (0.012, 0.12, 0.17, 1)
        _Absorption ("RGB absorption per metre", Vector) = (0.32, 0.085, 0.045, 0)
        _Density ("Water density", Range(0.1, 3)) = 1
        _Roughness ("Surface roughness", Range(0.04, 0.5)) = 0.23
        _ReflectionStrength ("Environment reflections", Range(0, 2)) = 1
        _Refraction ("Refraction distortion", Range(0, 0.06)) = 0.018
        _RippleStrength ("Small ripples", Range(0, 0.3)) = 0.1
        [NoScaleOffset] _WaterPattern ("Water detail pattern", 2D) = "white" {}
        _FoamWidth ("Contact foam width (metres)", Range(0.01, 1.5)) = 0.6
        _FoamStrength ("Contact foam coverage", Range(0, 1)) = 0.85
        _FoamScale ("Foam detail scale", Range(0.1, 3)) = 0.85
        _FoamSpeed ("Foam flow speed", Range(0, 2)) = 0.45
        _CausticsStrength ("Caustics intensity", Range(0, 5)) = 2.4
        _CausticsScale ("Caustics pattern scale", Range(0.03, 0.8)) = 0.16
        _CausticsSpeed ("Caustics motion", Range(0, 2)) = 0.45
        _CausticsDepthFade ("Caustics depth attenuation", Range(0.01, 0.5)) = 0.08
        _UnderwaterColor ("Underwater scattering", Color) = (0.12, 0.38, 0.44, 1)
        _UnderwaterDensity ("Underwater extinction", Range(0.2, 2)) = 0.8
        _UnderwaterBrightness ("Underwater visibility", Range(0.5, 3)) = 1.25
        _UnderwaterSkyBlur ("Sky blur through water", Range(0.05, 0.8)) = 0.38
        [HideInInspector] _WaveHeight ("Wave height", Float) = 0.22
        [HideInInspector] _WaveLength ("Wave length", Float) = 9
        [HideInInspector] _WaveSpeed ("Wave speed", Float) = 0.85
        [HideInInspector] _WaterTime ("Simulation time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Name "WaterSurface"
            Tags { "LightMode"="UniversalForwardOnly" }
            // Transmission is composited explicitly from the opaque texture, avoiding invisible undersides.
            Blend One Zero
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "WaterWaves.hlsl"
            #include "WaterPatterns.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _UnderwaterColor;
                float4 _Absorption;
                float _Density, _Roughness, _ReflectionStrength, _Refraction;
                float _RippleStrength, _FoamWidth, _FoamStrength;
                float _FoamScale, _FoamSpeed;
                float _CausticsStrength, _CausticsScale, _CausticsSpeed, _CausticsDepthFade;
                float _WaveHeight, _WaveLength, _WaveSpeed, _WaterTime;
                float _UnderwaterDensity, _UnderwaterBrightness, _UnderwaterSkyBlur;
                float4 _FoamContacts[16], _FoamContactBounds;
                int _FoamContactCount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float height;
                float2 slope;
                WaterWaves(world.xz, _WaveHeight, _WaveLength, _WaterTime * _WaveSpeed, height, slope);
                world.y += height;
                output.positionWS = world;
                output.positionCS = TransformWorldToHClip(world);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float EyeDepth(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                    raw = 1 - raw;
                    #endif
                    return lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
                }
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            half3 BlurredTransmission(float2 uv, float blur)
            {
                float2 radius = _CameraOpaqueTexture_TexelSize.xy * blur;
                half3 color = SampleSceneColor(uv) * 0.4;
                color += SampleSceneColor(saturate(uv + float2(radius.x, radius.y))) * 0.15;
                color += SampleSceneColor(saturate(uv + float2(-radius.x, radius.y))) * 0.15;
                color += SampleSceneColor(saturate(uv + float2(radius.x, -radius.y))) * 0.15;
                color += SampleSceneColor(saturate(uv - radius)) * 0.15;
                return color;
            }

            float3 SunReflection(float3 normal, float3 view, Light sun, float roughness)
            {
                // Full-float GGX avoids the mobile BRDF's hard peak clamp, which flattened glints.
                float3 halfway = SafeNormalize(view + sun.direction);
                float ndl = saturate(dot(normal, sun.direction));
                float ndv = max(saturate(dot(normal, view)), 0.001);
                float ndh = saturate(dot(normal, halfway));
                float ldh = saturate(dot(sun.direction, halfway));
                float alpha2 = roughness * roughness * roughness * roughness;
                float denominator = ndh * ndh * (alpha2 - 1) + 1;
                float distribution = alpha2 / max(PI * denominator * denominator, 0.000001);
                float gv = ndl * sqrt(ndv * ndv * (1 - alpha2) + alpha2);
                float gl = ndv * sqrt(ndl * ndl * (1 - alpha2) + alpha2);
                float visibility = 0.5 / max(gv + gl, 0.0001);
                float fresnel = 0.02037 + 0.97963 * pow(1 - ldh, 5);
                float3 radiance = distribution * visibility * fresnel * ndl * sun.color *
                    sun.shadowAttenuation * sun.distanceAttenuation;
                // A smooth shoulder keeps the sun's core round instead of clipping it into white blocks.
                return radiance / (1 + radiance / 10);
            }

            half4 WaterFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float height;
                float2 slope;
                float t = _WaterTime * _WaveSpeed;
                WaterWaves(input.positionWS.xz, _WaveHeight, _WaveLength, t, height, slope);
                // Analytic small waves: no normal textures, scrolling texture reads or CPU deformation.
                float distanceFade = 1 / (1 + distance(_WorldSpaceCameraPos, input.positionWS) * 0.025);
                float ignored = 0;
                float2 ripplePosition = input.positionWS.xz + 0.18 * float2(
                    sin(dot(input.positionWS.xz, float2(0.37, 0.21)) + t * 0.3),
                    sin(dot(input.positionWS.xz, float2(-0.19, 0.43)) - t * 0.27));
                WaterWave(ripplePosition, float2(0.96, 0.28), 5.7, _RippleStrength * 0.09 * distanceFade, t * 2.4, ignored, slope);
                WaterWave(ripplePosition, float2(-0.38, 0.925), 9.3, _RippleStrength * 0.05 * distanceFade, -t * 3.1, ignored, slope);
                WaterWave(ripplePosition, float2(0.69, -0.724), 7.13, _RippleStrength * 0.04 * distanceFade, t * 1.73, ignored, slope);
                bool above = IS_FRONT_VFACE(face, true, false);
                float3 normal = normalize(float3(-slope.x, 1, -slope.y)) * (above ? 1 : -1);
                float3 normalDx = ddx(normal);
                float3 normalDy = ddy(normal);
                float normalVariance = max(dot(normalDx, normalDx), dot(normalDy, normalDy));
                // Filter subpixel ripples through roughness instead of letting glints alias at distance.
                float filteredRoughness = pow(saturate(pow(_Roughness, 4) + min(normalVariance * 0.5, 0.08)), 0.25);
                float ndv = saturate(dot(normal, view));
                float grazing = 1 - ndv;
                float fresnel = 0.02037 + 0.97963 * grazing * grazing * grazing * grazing * grazing;
                float sinTransmitted2 = 1.333 * 1.333 * saturate(1 - ndv * ndv);
                // A rough interface softens the edge of Snell's window around the critical angle.
                if (!above) fresnel = lerp(fresnel, 1, smoothstep(0.90, 1.10, sinTransmitted2));

                float surfaceEye = -TransformWorldToView(input.positionWS).z;
                float thickness = max(0, EyeDepth(uv) - surfaceEye);
                // Foam follows the actual contact, independent of the refraction distortion.
                float contactEyeThickness = thickness;
                float2 distortedUV = clamp(uv + normal.xz * _Refraction * saturate(thickness * 0.3), 0.001, 0.999);
                // Reject refraction when it would pull foreground objects over the water.
                if (EyeDepth(distortedUV) <= surfaceEye + 0.02) distortedUV = uv;
                thickness = max(0, EyeDepth(distortedUV) - surfaceEye);
                float rayScale = distance(_WorldSpaceCameraPos, input.positionWS) / max(surfaceEye, 0.01);
                float opticalDistance = min(thickness * rayScale, 90);
                half3 background = SampleSceneColor(distortedUV);
                half3 transmission = exp(-max(_Absorption.rgb, 0.001) * _Density * opticalDistance);
                half3 scatter = lerp(_ShallowColor.rgb, _DeepColor.rgb, 1 - exp(-opticalDistance * 0.12));
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(uv, 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                scatter *= 0.45 + 0.55 * saturate(sun.direction.y) * sun.color;
                half3 body = above ? background * transmission + scatter * (1 - transmission) : background;

                float3 reflectedDirection = reflect(-view, normal);
                half3 reflection = GlossyEnvironmentReflection(reflectedDirection, input.positionWS, filteredRoughness, 1, uv);
                if (!above)
                {
                    float3 airDirection = refract(-view, normal, 1.333);
                    // At the rough critical boundary use a horizon direction rather than a zero cube lookup.
                    airDirection = SafeNormalize(airDirection + float3(0, 0.001, 0));
                    half3 sky = GlossyEnvironmentReflection(airDirection, input.positionWS, _UnderwaterSkyBlur, 1, uv);
                    sky += sun.color * pow(saturate(dot(airDirection, sun.direction)),
                        lerp(700, 32, _UnderwaterSkyBlur)) * 0.65;
                    half3 blurredScene = BlurredTransmission(distortedUV, 1 + _UnderwaterSkyBlur * 7);
                    float skyPixel = step(_ProjectionParams.z * 0.98, EyeDepth(distortedUV));
                    body = lerp(blurredScene, sky, skyPixel);
                    // Internal reflections retain underwater ambient light and the environment's detail.
                    reflection = lerp(reflection, _UnderwaterColor.rgb, 0.35);
                }
                half3 specular = above ? SunReflection(normal, view, sun, filteredRoughness) : half3(0, 0, 0);
                half3 color = lerp(body, reflection * _ReflectionStrength, fresnel) + specular;
                if (above && _FoamStrength > 0)
                {
                    // Vertical separation keeps the contact band stable as the view angle changes.
                    float verticalContact = contactEyeThickness * abs(view.y) * rayScale;
                    float margin = _FoamWidth * 1.4;
                    // Bound the work to the region containing the 16 nearest waterline contacts.
                    if (_FoamContactCount > 0 && all(input.positionWS.xz > _FoamContactBounds.xy - margin) &&
                        all(input.positionWS.xz < _FoamContactBounds.zw + margin))
                    {
                        [loop] for (int i = 0; i < _FoamContactCount; i++)
                        {
                            float2 delta = input.positionWS.xz - _FoamContacts[i].xy;
                            float radius = _FoamContacts[i].z;
                            if (all(abs(delta) < radius + margin))
                                verticalContact = min(verticalContact, max(0, length(delta) - radius));
                        }
                    }
                    // Only sample foam detail near intersections; open water skips these lookups.
                    if (verticalContact < _FoamWidth * 1.4)
                    {
                        float2 flow = float2(0.018, -0.012) * t * _FoamSpeed;
                        float2 foamUV = (input.positionWS.xz + slope * 0.18) * _FoamScale + flow;
                        half4 pattern = WaterPattern(foamUV);
                        half4 drifting = WaterPattern(foamUV * 0.73 + float2(-flow.y, flow.x) * 1.7 + 0.37);
                        float breakup = pattern.g * 0.65 + drifting.a * 0.35;
                        float wash = 0.9 + 0.18 * sin(t * 1.4 + breakup * TWO_PI + height * 3);
                        float width = _FoamWidth * lerp(0.65, 1.25, breakup) * wash;
                        float band = 1 - smoothstep(width * 0.08, width, verticalContact);
                        float patches = smoothstep(0.3, 0.68, breakup + band * 0.38);
                        float bubbles = lerp(0.55, 1, pattern.b);
                        float foam = saturate(band * patches * bubbles * _FoamStrength);
                        half3 foamLight = half3(0.28, 0.34, 0.37) + sun.color *
                            (0.45 + 0.55 * saturate(sun.direction.y)) * sun.shadowAttenuation;
                        color = lerp(color, half3(0.9, 0.97, 0.94) * foamLight, foam);
                    }
                }
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
