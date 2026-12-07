Shader "ShadersAndSystems/Water Toon"
{
    Properties
    {
        _ShallowColor ("Shallow turquoise", Color) = (0.18, 0.83, 0.85, 1)
        _MiddleColor ("Mid-depth blue", Color) = (0.035, 0.55, 0.76, 1)
        _DeepColor ("Deep blue", Color) = (0.025, 0.25, 0.52, 1)
        _CrestColor ("Wave crest color", Color) = (0.54, 0.94, 0.96, 1)
        _CrestStrength ("Graphic wave crests", Range(0, 1)) = 0.5
        _SurfaceGlintStrength ("Illustrated surface glints", Range(0, 1)) = 0.85
        _ContactRimStrength ("Graphic contact rim", Range(0, 1)) = 0.85
        _DepthBlend ("Soft depth transitions", Range(0, 1)) = 0.8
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
                float _SurfaceGlintStrength, _ContactRimStrength, _DepthBlend;
                float _FoamWidth, _FoamStrength, _FoamScale, _FoamSpeed, _WakeFoamStrength;
                float _ShoreFoamWidth, _ShoreFoamStrength;
                float _CausticsStrength, _CausticsScale, _CausticsSpeed, _CausticsDepthFade;
                float _UnderwaterDensity, _UnderwaterBrightness, _UnderwaterSkyBlur, _Density;
                float _WaveHeight, _WaveLength, _WaveSpeed, _WaterTime;
                float4 _FoamContacts[16], _FoamContactBounds;
                float4 _FoamContactLocalX[16], _FoamContactLocalY[16], _FoamContactLocalZ[16], _FoamContactVertical[16];
                int _FoamContactCount;
                float4 _InteractionRipples[24], _InteractionShapes[24], _RippleBounds, _RippleSettings;
                int _InteractionRippleCount;
            CBUFFER_END
            #include "WaterContacts.hlsl"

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
                float shoreAA = clamp(fwidth(shoreDistance),0.01,0.08);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(uv, 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half3 color;
                if (above)
                {
                    // Keep the authored palette, with softer joins between depth bands.
                    // Vertical receivers do not paint bright turquoise columns below pillars.
                    float colorDepth = depth+_DepthBlend*(1-shoreReceiver)*1.25;
                    float shallowBlend = smoothstep(lerp(1.05,0.65,_DepthBlend),lerp(1.55,2.25,_DepthBlend),colorDepth);
                    color = lerp(_ShallowColor.rgb,_MiddleColor.rgb,shallowBlend);
                    color = lerp(color,_DeepColor.rgb,smoothstep(lerp(4.6,3.7,_DepthBlend),lerp(5.4,6.4,_DepthBlend),colorDepth));
                    float lightingBand = smoothstep(0.55, 0.62, saturate(dot(normal, sun.direction)));
                    color *= (0.88 + lightingBand * 0.12) * lerp(0.76, 1, sun.shadowAttenuation);
                    color = lerp(color, SampleSceneColor(uv) * _ShallowColor.rgb,
                        _Transparency / (1 + depth * 0.6));
                    float2 windPosition = float2(dot(input.positionWS.xz, float2(0.94, 0.342)),
                        dot(input.positionWS.xz, float2(-0.342, 0.94)));
                    float3 broad = ReflectionNoise(windPosition * 0.115 + float2(0.027, -0.019) * time);
                    // The broad analytic field softly varies the environment normal. Individual
                    // white accents below replace the dense, hairline reflection contours.
                    float2 windSlope = float2(dot(slope,float2(0.94,0.342)),dot(slope,float2(-0.342,0.94)));
                    float distant = smoothstep(18,90,distance(_WorldSpaceCameraPos,input.positionWS));
                    float2 reflectionSlope = windSlope*lerp(0.85,0.5,distant)+broad.yz*0.045;
                    float3 reflectionNormal = normalize(float3(-reflectionSlope.x*0.94+reflectionSlope.y*0.342,
                        1,-reflectionSlope.x*0.342-reflectionSlope.y*0.94));
                    half3 environment = GlossyEnvironmentReflection(reflect(-view, reflectionNormal), input.positionWS,
                        lerp(0.36, 0.52, distant), 1, uv);
                    float reflectionFresnel = pow(1 - saturate(dot(reflectionNormal, view)), 3);
                    color = lerp(color, environment, _ReflectionStrength * (0.2 + 0.8 * reflectionFresnel));

                    // Sparse, irregularly placed ellipses in unwrapped world space. Each point
                    // has its own position, length and lifetime, without repeating a texture tile.
                    float2 sparklePosition = windPosition*0.6+broad.yz*0.055+float2(0.014,-0.009)*time;
                    float4 scatter = ReflectionHash(floor(sparklePosition)*float2(19,31)+float2(2047,-811));
                    float2 centre = lerp(0.12,0.88,scatter.xy);
                    float2 local = frac(sparklePosition)-centre;
                    local.x += local.y*lerp(-0.45,0.45,scatter.w);
                    float2 radius = float2(lerp(0.045,0.095,scatter.z),lerp(0.014,0.027,scatter.w));
                    float ellipse = length(local/radius);
                    // Differentiate the continuous coordinates, not the cell-local distance:
                    // neighbour cells have different centres and must not draw bright seams.
                    float sparkleAA = max(0.06,0.6*max(length(ddx(sparklePosition)/radius),length(ddy(sparklePosition)/radius)));
                    float glintShape = (1-smoothstep(max(0,1-sparkleAA),1+sparkleAA,ellipse))
                        /max(1,sparkleAA);
                    float life = smoothstep(-0.25,0.5,sin(time*0.6+scatter.w*TWO_PI));
                    float selection = step(0.86,scatter.z);
                    float glint = glintShape*life*selection*_SurfaceGlintStrength;
                    float highlight = dot(reflect(-sun.direction,reflectionNormal),view);
                    float sunEnvelope = smoothstep(0.9,0.995,highlight);
                    glint *= lerp(0.75,1,sunEnvelope)*(1-smoothstep(40,95,distance(_WorldSpaceCameraPos,input.positionWS)));
                    float crest = smoothstep(0.4,0.75,height/max(_WaveHeight*1.6,0.01)+(broad.x-0.5)*0.35);
                    color = lerp(color,_CrestColor.rgb,glint*crest*_CrestStrength*0.35);
                    color = lerp(color,half3(0.94,0.99,0.98),saturate(glint)*sun.shadowAttenuation*saturate(sun.distanceAttenuation));

                    float contact = lerp(depth,10000,step(0.5,shoreReceiver));
                    float margin = _FoamWidth*1.9;
                    float objectReach = max(margin,_ShoreFoamWidth*1.8);
                    float objectDistance, objectReceiver, analyticReceiver;
                    WaterObjectContacts(input.positionWS,receiver,objectReach,objectDistance,objectReceiver,analyticReceiver);
                    // Depth-only meshes use their rendered tangent plane, never a bounding circle.
                    if (analyticReceiver>0.5) contact=objectDistance;
                    else if (objectReceiver>0.5) contact=shoreDistance;
                    if (objectDistance<objectReach) contact=objectDistance;
                    float objectZone=max(objectReceiver,1-smoothstep(objectReach*0.8,objectReach,objectDistance));
                    shoreReceiver*=1-objectZone;
                    // Bound antialiasing before branching: a jump in depth/contact identity must
                    // not widen the white rim into a second screen-space aura.
                    float contactAA=clamp(fwidth(contact),0.002,max(0.002,min(_FoamWidth*0.15,0.04)));
                    float foam = 0, contactUnderlay = 0;
                    if (contact < margin && _FoamStrength > 0)
                    {
                        half4 pattern = WaterPattern(input.positionWS.xz * _FoamScale + float2(0.018, -0.012) * time * _FoamSpeed);
                        float wave = sin(dot(input.positionWS.xz,float2(0.8,0.6))*(TWO_PI/max(_WaveLength,0.5))+time*1.2);
                        float jagged = (pattern.g-0.5)*_FoamWidth*0.25;
                        float rimWidth = _FoamWidth*lerp(0.22,0.38,pattern.a)*lerp(0.9,1.1,wave*0.5+0.5);
                        float edgeAA = contactAA;
                        float rim = 1-smoothstep(rimWidth-edgeAA,rimWidth+edgeAA,contact+jagged);
                        float outer = 1-smoothstep(_FoamWidth*0.35,_FoamWidth*1.25,contact);
                        float flecks = smoothstep(0.64,0.75,pattern.g*0.65+pattern.a*0.35)*outer;
                        foam = saturate(max(rim*_ContactRimStrength,flecks*0.45)*_FoamStrength);
                        contactUnderlay = (1-smoothstep(_FoamWidth*0.35,_FoamWidth*1.9,contact))
                            *_ContactRimStrength*0.22;

                    }
                    float shoreFoam = 0, shoreUnderlay = 0;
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
                        float movingRim = frontBand*lerp(0.5,0.95,incoming)*_ContactRimStrength;
                        shoreFoam = max(movingRim,flecks*smoothstep(0.025,0.18,coverage)*0.72)
                            *reach*shoreReceiver*_ShoreFoamStrength*saturate(_WaveHeight*10);
                        shoreUnderlay = (1-smoothstep(0,_ShoreFoamWidth*1.2,shoreDistance))
                            *shoreReceiver*_ContactRimStrength*0.16;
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
                    // A restrained, palette-derived underlay separates the white rim from the
                    // water, like a painted contact shadow; it needs no extra scene samples.
                    color = lerp(color,lerp(_MiddleColor.rgb,_DeepColor.rgb,0.25),max(contactUnderlay,shoreUnderlay));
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
