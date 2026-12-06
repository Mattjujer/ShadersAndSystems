Shader "ShadersAndSystems/Water Toon"
{
    Properties
    {
        _ShallowColor ("Shallow turquoise", Color) = (0.18, 0.83, 0.85, 1)
        _MiddleColor ("Mid-depth blue", Color) = (0.035, 0.55, 0.76, 1)
        _DeepColor ("Deep blue", Color) = (0.025, 0.25, 0.52, 1)
        _CrestColor ("Wave crest color", Color) = (0.54, 0.94, 0.96, 1)
        _CrestStrength ("Graphic wave crests", Range(0, 1)) = 0.5
        _ReflectionStrength ("Soft environment reflection", Range(0, 1)) = 0.18
        _Transparency ("Shallow transparency", Range(0, 0.5)) = 0.16
        _FoamWidth ("Contact foam width (metres)", Range(0.01, 1.5)) = 0.5
        _FoamStrength ("Contact foam coverage", Range(0, 1)) = 0.9
        _FoamScale ("Foam detail scale", Range(0.1, 3)) = 0.65
        _FoamSpeed ("Foam flow speed", Range(0, 2)) = 0.45
        _ShoreFoamWidth ("Shore wash reach (metres)", Range(0.1, 4)) = 1.3
        _ShoreFoamStrength ("Shore wash coverage", Range(0, 1)) = 0.9
        _WakeFoamStrength ("Moving object foam", Range(0, 2)) = 1.2
        [NoScaleOffset] _WaterPattern ("Water detail pattern", 2D) = "white" {}
        _CausticsStrength ("Caustics intensity", Range(0, 5)) = 0.9
        _CausticsScale ("Caustics pattern scale", Range(0.03, 0.8)) = 0.12
        _CausticsSpeed ("Caustics motion", Range(0, 2)) = 0.45
        _CausticsDepthFade ("Caustics depth attenuation", Range(0.01, 0.5)) = 0.1
        _UnderwaterColor ("Underwater scattering", Color) = (0.12, 0.43, 0.57, 1)
        _UnderwaterDensity ("Underwater extinction", Range(0.2, 2)) = 0.8
        _UnderwaterBrightness ("Underwater visibility", Range(0.5, 3)) = 1.25
        _UnderwaterSkyBlur ("Sky blur through water", Range(0.05, 0.8)) = 0.38
        _Absorption ("Underwater RGB absorption", Vector) = (0.32, 0.085, 0.045, 0)
        _Density ("Underwater density", Range(0.1, 3)) = 1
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
            Name "ToonWater"
            Tags { "LightMode"="UniversalForwardOnly" }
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
            #include "WaterRipples.hlsl"
            #include "WaterPatterns.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _MiddleColor, _DeepColor, _CrestColor, _UnderwaterColor;
                float4 _Absorption;
                float _CrestStrength, _ReflectionStrength, _Transparency;
                float _FoamWidth, _FoamStrength, _FoamScale, _FoamSpeed, _WakeFoamStrength;
                float _ShoreFoamWidth, _ShoreFoamStrength;
                float _CausticsStrength, _CausticsScale, _CausticsSpeed, _CausticsDepthFade;
                float _UnderwaterDensity, _UnderwaterBrightness, _UnderwaterSkyBlur, _Density;
                float _WaveHeight, _WaveLength, _WaveSpeed, _WaterTime;
                float4 _FoamContacts[16], _FoamContactBounds;
                int _FoamContactCount;
                float4 _InteractionRipples[24], _InteractionShapes[24], _RippleBounds, _RippleSettings;
                int _InteractionRippleCount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 waveData : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float height, rippleHeight, foam;
                float2 slope, rippleSlope;
                WaterWaves(world.xz, _WaveHeight, _WaveLength, _WaterTime * _WaveSpeed, height, slope);
                InteractionRipples(world.xz, _InteractionRipples, _InteractionShapes, _InteractionRippleCount, _RippleBounds, _RippleSettings,
                    rippleHeight, rippleSlope, foam);
                world.y += height + rippleHeight;
                output.positionWS = world;
                output.positionCS = TransformWorldToHClip(world);
                output.waveData = float2(height, ComputeFogFactor(output.positionCS.z));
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

            // Unwrapped world-space noise: every lattice corner has its own hash, with no
            // repeating texture tile. Return the value and its continuous spatial gradient.
            float4 ReflectionHash(float2 cell)
            {
                uint2 grid = (uint2)(int2)cell;
                uint4 h = uint4(grid.x, grid.x + 1u, grid.x, grid.x + 1u) * 1597334677u
                    ^ uint4(grid.y, grid.y, grid.y + 1u, grid.y + 1u) * 3812015801u;
                h ^= h >> 16;
                h *= 2246822519u;
                h ^= h >> 13;
                return float4(h & 0x00ffffffu) / 16777215.0;
            }

            float3 ReflectionNoise(float2 p)
            {
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6 - 15) + 10);
                float2 du = 30 * f * f * (f * (f - 2) + 1);
                float4 h = ReflectionHash(floor(p));
                float crossTerm = h.x - h.y - h.z + h.w;
                return float3(h.x + (h.y - h.x) * u.x + (h.z - h.x) * u.y + crossTerm * u.x * u.y,
                    du * (float2(h.y - h.x, h.z - h.x) + crossTerm * u.yx));
            }

            half4 WaterFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float height, rippleHeight, wakeFoam;
                float2 slope, rippleSlope;
                float time = _WaterTime * _WaveSpeed;
                WaterWaves(input.positionWS.xz, _WaveHeight, _WaveLength, time, height, slope);
                InteractionRipples(input.positionWS.xz, _InteractionRipples, _InteractionShapes, _InteractionRippleCount, _RippleBounds, _RippleSettings,
                    rippleHeight, rippleSlope, wakeFoam);
                slope += rippleSlope;
                bool above = IS_FRONT_VFACE(face, true, false);
                float3 normal = normalize(float3(-slope.x, 1, -slope.y)) * (above ? 1 : -1);
                float ndv = saturate(dot(normal, view));
                float surfaceEye = -TransformWorldToView(input.positionWS).z;
                float eyeGap = max(0, EyeDepth(uv) - surfaceEye);
                float rayScale = distance(_WorldSpaceCameraPos, input.positionWS) / max(surfaceEye, 0.01);
                float depth = eyeGap * abs(view.y) * rayScale;
                // Reuse opaque depth to find sloping shore receivers; no normals texture or
                // shoreline mesh is needed. Derivatives stay outside the shoreline branches.
                float3 receiver = input.positionWS - view * eyeGap * rayScale;
                float3 receiverNormal = SafeNormalize(cross(ddy(receiver), ddx(receiver)));
                float shoreReceiver = smoothstep(0.45, 0.75, abs(receiverNormal.y));
                float shoreDistance = abs(dot(input.positionWS - receiver, receiverNormal))
                    / max(length(receiverNormal.xz), 0.12);
                float shoreAA = max(fwidth(shoreDistance), 0.02);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(uv, 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half3 color;
                if (above)
                {
                    // Three deliberately readable color bands instead of physical absorption/GGX.
                    color = lerp(_ShallowColor.rgb, _MiddleColor.rgb, smoothstep(1.05, 1.55, depth));
                    color = lerp(color, _DeepColor.rgb, smoothstep(4.6, 5.4, depth));
                    float lightingBand = smoothstep(0.55, 0.62, saturate(dot(normal, sun.direction)));
                    color *= (0.88 + lightingBand * 0.12) * lerp(0.76, 1, sun.shadowAttenuation);
                    color = lerp(color, SampleSceneColor(uv) * _ShallowColor.rgb,
                        _Transparency / (1 + depth * 0.6));
                    float2 windPosition = float2(dot(input.positionWS.xz, float2(0.94, 0.342)),
                        dot(input.positionWS.xz, float2(-0.342, 0.94)));
                    float3 broad = ReflectionNoise(windPosition * 0.115 + float2(0.027, -0.019) * time);
                    // Two short, stretched ripple fields travel in different directions. Their
                    // interference reshapes and dissolves the glints instead of sliding one mask.
                    float2 detailPosition = windPosition * float2(1.65, 5.4) + broad.yz * 0.65
                        + float2(-0.18, 0.72) * time;
                    float2 crossPosition = float2(windPosition.x * 2.1 + windPosition.y * 0.35,
                        windPosition.y * 4.1 - windPosition.x * 0.55) - broad.yz * 0.45
                        + float2(0.19, -0.55) * time + float2(37.4, 16.8);
                    float3 detail = ReflectionNoise(detailPosition);
                    float3 crossing = ReflectionNoise(crossPosition);
                    float footprint = max(max(length(ddx(detailPosition)), length(ddy(detailPosition))),
                        max(length(ddx(crossPosition)), length(ddy(crossPosition))));
                    float resolvedDetail = 1 - smoothstep(0.45, 1.35, footprint);
                    float distant = smoothstep(18, 90, distance(_WorldSpaceCameraPos, input.positionWS));
                    float rippleField = detail.x * 0.7 + crossing.x * 0.3;
                    float2 rippleGradient = detail.yz * float2(1.65, 5.4) * 0.7
                        + float2(crossing.y * 2.1 - crossing.z * 0.55,
                            crossing.y * 0.35 + crossing.z * 4.1) * 0.3;
                    // Small shading ripples vary the reflected light independently of the three
                    // displacement waves. The physical surface and buoyancy keep the same waves.
                    float2 windSlope = float2(dot(slope, float2(0.94, 0.342)), dot(slope, float2(-0.342, 0.94)));
                    float2 reflectionSlope = windSlope * lerp(1, 0.55, distant)
                        + broad.yz * 0.08 + rippleGradient * float2(0.012, 0.018) * resolvedDetail;
                    float3 reflectionNormal = normalize(float3(-reflectionSlope.x * 0.94 + reflectionSlope.y * 0.342,
                        1, -reflectionSlope.x * 0.342 - reflectionSlope.y * 0.94));
                    half3 environment = GlossyEnvironmentReflection(reflect(-view, reflectionNormal), input.positionWS,
                        lerp(0.36, 0.52, distant), 1, uv);
                    float reflectionFresnel = pow(1 - saturate(dot(reflectionNormal, view)), 3);
                    color = lerp(color, environment, _ReflectionStrength * (0.2 + 0.8 * reflectionFresnel));

                    // Distance to a thin ripple contour, in metres. Dividing by the gradient
                    // prevents flat parts of the noise from swelling into large white patches.
                    float contourDistance = abs(rippleField - (0.5 + (broad.x - 0.5) * 0.12))
                        / max(length(rippleGradient), 0.35);
                    float halfWidth = lerp(0.012, 0.025, broad.x);
                    float contourAA = max(fwidth(contourDistance), 0.002);
                    float streak = (1 - smoothstep(max(0, halfWidth - contourAA), halfWidth + contourAA, contourDistance))
                        * halfWidth / (halfWidth + contourAA);
                    // Keep mostly horizontal pieces and dissolve their ends, so contour bends
                    // cannot join into long outlines or closed, map-like loops.
                    float alignment = abs(rippleGradient.y) / max(length(rippleGradient), 0.35);
                    float packet = smoothstep(0.42, 0.7, crossing.x)
                        * smoothstep(0.72, 0.94, alignment) * smoothstep(0.25, 0.85, abs(detail.z));
                    streak *= packet * resolvedDetail;

                    float crest = smoothstep(0.43, 0.72, height / max(_WaveHeight * 1.6, 0.01) + (broad.x - 0.5) * 0.7);
                    float crestWidth = halfWidth * 2.5;
                    float crestStreak = (1 - smoothstep(max(0, crestWidth - contourAA), crestWidth + contourAA, contourDistance))
                        * crestWidth / (crestWidth + contourAA);
                    color = lerp(color, _CrestColor.rgb, crest * crestStreak * packet * resolvedDetail
                        * _CrestStrength * lerp(1, 0.16, distant));

                    float highlight = dot(reflect(-sun.direction, reflectionNormal), view);
                    // Sun alignment controls brightness, while the thin contours define shape.
                    // Subpixel strokes lose energy rather than expanding into distant blobs.
                    float sunEnvelope = smoothstep(0.94, 0.992, highlight);
                    float glint = sunEnvelope * streak * lerp(0.7, 1, broad.x) * lerp(1, 0.7, distant);
                    color = lerp(color, half3(0.93, 0.99, 1), saturate(glint) * sun.shadowAttenuation * saturate(sun.distanceAttenuation));

                    // Sloping ground gets the moving wash below. Walls and explicit object
                    // footprints retain their narrow contact foam instead of a static beach rim.
                    float contact = lerp(depth, 10000, step(0.5, shoreReceiver));
                    float margin = _FoamWidth * 1.4;
                    if (_FoamContactCount > 0 && all(input.positionWS.xz > _FoamContactBounds.xy - margin) &&
                        all(input.positionWS.xz < _FoamContactBounds.zw + margin))
                    {
                        [loop] for (int i = 0; i < _FoamContactCount; i++)
                        {
                            float2 delta = input.positionWS.xz - _FoamContacts[i].xy;
                            float radius = _FoamContacts[i].z;
                            // A narrow annulus, not a filled disc under the whole footprint.
                            if (all(abs(delta) < radius + margin)) contact = min(contact, abs(length(delta) - radius));
                        }
                    }
                    float foam = 0;
                    if (contact < margin && _FoamStrength > 0)
                    {
                        half4 pattern = WaterPattern(input.positionWS.xz * _FoamScale + float2(0.018, -0.012) * time * _FoamSpeed);
                        float width = _FoamWidth * lerp(0.65, 1.2, pattern.g);
                        float band = 1 - smoothstep(width * 0.15, width, contact);
                        float wave = sin(dot(input.positionWS.xz, float2(0.8, 0.6)) * (TWO_PI / max(_WaveLength, 0.5)) + time * 1.2);
                        float coverage = band * lerp(0.42, 0.88, wave * 0.5 + 0.5);
                        float noise = pattern.g * 0.65 + pattern.a * 0.35;
                        float threshold = lerp(0.74, 0.28, coverage);
                        float aa = max(fwidth(noise), 0.025);
                        foam = smoothstep(threshold - aa, threshold + aa, noise)
                            * smoothstep(0.025, 0.18, coverage) * _FoamStrength;
                        foam *= lerp(0.85, 1, pattern.b);
                    }
                    float shoreFoam = 0;
                    if (shoreReceiver > 0 && shoreDistance < _ShoreFoamWidth * 1.25 && _ShoreFoamStrength > 0)
                    {
                        float phase = dot(input.positionWS.xz, float2(0.8, 0.6)) * (TWO_PI / max(_WaveLength, 0.5))
                            + time * 1.2;
                        float wave, rise;
                        sincos(phase, wave, rise);
                        float runUp = wave * 0.5 + 0.5;
                        float incoming = smoothstep(-0.35, 0.45, rise);
                        // The front approaches the real moving waterline on the rising wave.
                        float front = _ShoreFoamWidth * lerp(0.88, 0.08, runUp);
                        float2 washDirection = receiverNormal.xz / max(length(receiverNormal.xz), 0.12);
                        half4 wash = WaterPattern(input.positionWS.xz * _FoamScale * 1.3
                            + washDirection * wave * 0.09 + float2(0.011, -0.008) * time);
                        float brokenFront = front + (wash.g - 0.5) * _ShoreFoamWidth * 0.16;
                        float frontWidth = _ShoreFoamWidth * lerp(0.065, 0.13, wash.a);
                        float frontBand = 1 - smoothstep(frontWidth, frontWidth + shoreAA,
                            abs(shoreDistance - brokenFront));
                        float behindFront = smoothstep(brokenFront - 0.06, brokenFront + 0.1, shoreDistance);
                        float trail = behindFront * (1 - smoothstep(_ShoreFoamWidth * 0.15, _ShoreFoamWidth, shoreDistance - brokenFront));
                        // Falling water leaves less coverage: the same patches break into flecks
                        // rather than keeping an opaque white strip glued to the beach.
                        float coverage = saturate(frontBand * lerp(0.45, 1, incoming) + trail * 0.46);
                        coverage *= lerp(0.25, 1, incoming) * lerp(0.5, 1, runUp);
                        float noise = wash.g * 0.62 + wash.a * 0.38;
                        float threshold = lerp(0.76, 0.28, coverage);
                        float aa = max(fwidth(noise), 0.025);
                        float flecks = smoothstep(threshold - aa, threshold + aa, noise);
                        float reach = 1 - smoothstep(_ShoreFoamWidth, _ShoreFoamWidth * 1.2, shoreDistance);
                        shoreFoam = flecks * smoothstep(0.025, 0.18, coverage) * reach * shoreReceiver
                            * _ShoreFoamStrength * saturate(_WaveHeight * 10);
                    }
                    float wake = 0;
                    if (wakeFoam > 0.025)
                    {
                        half4 flecks = WaterPattern(input.positionWS.xz * 0.85 + float2(-0.013, 0.009) * _WaterTime);
                        float noise = flecks.g * 0.6 + flecks.a * 0.4;
                        float coverage = saturate(wakeFoam * _WakeFoamStrength);
                        // Older, weaker foam loses coverage and separates into small irregular islands.
                        float threshold = lerp(0.77, 0.28, coverage);
                        float aa = max(fwidth(noise), 0.025);
                        wake = smoothstep(threshold - aa, threshold + aa, noise) * smoothstep(0.025, 0.16, coverage);
                    }
                    color = lerp(color, half3(0.94, 0.99, 0.98), max(max(foam, shoreFoam), wake));
                }
                else
                {
                    // Keep the bright, blurred sky and underwater body from the previous iteration.
                    float3 airDirection = SafeNormalize(refract(-view, normal, 1.333) + float3(0, 0.001, 0));
                    half3 sky = GlossyEnvironmentReflection(airDirection, input.positionWS, _UnderwaterSkyBlur, 1, uv);
                    sky += sun.color * pow(saturate(dot(airDirection, sun.direction)), 100) * 0.5;
                    float2 distortion = normal.xz * 0.012;
                    half3 transmitted = SampleSceneColor(saturate(uv + distortion)) * 0.5;
                    transmitted += SampleSceneColor(saturate(uv + distortion + _CameraOpaqueTexture_TexelSize.xy * 3)) * 0.25;
                    transmitted += SampleSceneColor(saturate(uv + distortion - _CameraOpaqueTexture_TexelSize.xy * 3)) * 0.25;
                    transmitted = lerp(transmitted, sky, step(_ProjectionParams.z * 0.98, EyeDepth(uv)));
                    half3 inside = GlossyEnvironmentReflection(reflect(-view, normal), input.positionWS, 0.4, 1, uv);
                    inside = lerp(inside, _UnderwaterColor.rgb, 0.45);
                    float internalReflection = smoothstep(0.9, 1.1, 1.333 * 1.333 * (1 - ndv * ndv));
                    color = lerp(transmitted, inside, internalReflection);
                }
                return half4(MixFog(color, input.waveData.y), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
