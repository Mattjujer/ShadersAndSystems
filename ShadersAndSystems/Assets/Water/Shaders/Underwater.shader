Shader "Hidden/ShadersAndSystems/Underwater"
{
    Properties
    {
        [NoScaleOffset] _WaterPattern ("Water detail pattern", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Underwater absorption"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "WaterWaves.hlsl"
            #include "WaterRipples.hlsl"
            #include "WaterPatterns.hlsl"

            float4 _WaterBoundsMin, _WaterBoundsMax, _WaterWaves, _WaterAbsorption, _WaterScatter;
            float _WaterBrightness, _WaterNearClip;
            float4 _WaterCaustics;
            float4 _InteractionRipples[24], _InteractionShapes[24], _RippleBounds, _RippleSettings;
            int _InteractionRippleCount;

            half3 Caustics(float3 receiver, float3 normal, float2 uv)
            {
                float belowSurface = _WaterBoundsMax.y - receiver.y;
                bool inVolume = all(receiver.xz > _WaterBoundsMin.xz) && all(receiver.xz < _WaterBoundsMax.xz) &&
                    belowSurface > 0.05 && receiver.y > _WaterBoundsMin.y;
                if (!inVolume || _WaterCaustics.x <= 0 || _MainLightPosition.y <= 0.02) return 0;

                // Trace a single refracted sunlight direction to the surface, without ray marching.
                float3 sunlight = -refract(-normalize(_MainLightPosition.xyz), float3(0, 1, 0), 1 / 1.333);
                float2 surfacePoint = receiver.xz + sunlight.xz * belowSurface / max(sunlight.y, 0.1);
                float waveHeight;
                float2 slope;
                WaterWaves(surfacePoint, _WaterWaves.x, _WaterWaves.y, _WaterWaves.z, waveHeight, slope);
                float2 projectedUV = (surfacePoint + slope * min(belowSurface, 12) * 0.22) * _WaterCaustics.y;
                float time = _WaterWaves.z * _WaterCaustics.z;
                // Two reads: a slow flow field and sparse, soft baked light foci. The lookup
                // already includes a diffuse halo, so no blur taps or contour thresholds are needed.
                half4 flow = WaterPattern(projectedUV * 0.37 + float2(0.014, 0.023) * time + 0.37);
                float2 warp = (flow.ga - 0.5) * 0.18;
                half focused = WaterPattern(projectedUV + warp + float2(-0.024, 0.018) * time).r;
                float life = smoothstep(0.25, 0.65, flow.g * 0.7 + flow.a * 0.3);
                float diffuse = focused * 0.65 * lerp(0.55, 1, life);
                // Local wave phase gives each small focus a smooth appearance/disappearance.
                // Only its soft center flashes; the surrounding light remains faint and diffuse.
                float phase = dot(surfacePoint, float2(0.8, 0.6)) * (TWO_PI / max(_WaterWaves.y, 0.5))
                    + _WaterWaves.z * 1.2 + flow.a * TWO_PI;
                float pulse = saturate(sin(phase));
                pulse *= pulse;
                pulse *= pulse;
                float glimmer = smoothstep(0.35, 0.9, focused) * pulse * 1.3;
                float pattern = diffuse + glimmer;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(uv, 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(receiver);
                #endif
                Light sun = GetMainLight(shadowCoord);
                float facingSun = saturate(dot(normal, sunlight));
                float attenuation = exp(-belowSurface * _WaterCaustics.w);
                float waveActivity = saturate(_WaterWaves.x * 8);
                return pattern * _WaterCaustics.x * attenuation * facingSun * waveActivity *
                    sun.shadowAttenuation * sun.color;
            }

            float SurfaceHeight(float2 position)
            {
                float h;
                float2 slope;
                WaterWaves(position, _WaterWaves.x, _WaterWaves.y, _WaterWaves.z, h, slope);
                float rippleHeight, foam;
                float2 rippleSlope;
                InteractionRipples(position, _InteractionRipples, _InteractionShapes, _InteractionRippleCount, _RippleBounds, _RippleSettings,
                    rippleHeight, rippleSlope, foam);
                return _WaterBoundsMax.y + h + rippleHeight;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    float nearDepth = 1;
                #else
                    float nearDepth = UNITY_NEAR_CLIP_VALUE;
                    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                #endif
                float3 nearPosition = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 endPosition = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 delta = endPosition - nearPosition;
                float maxDistance = min(length(delta), 150);
                float3 ray = normalize(delta + float3(0, 0.000001, 0));
                // Reconstruct the receiver normal from the existing depth; no normals prepass is needed.
                // Derivatives stay outside the divergent waterline/volume branches.
                float3 receiverNormal = SafeNormalize(cross(ddy(endPosition), ddx(endPosition)));
                receiverNormal *= dot(receiverNormal, -ray) >= 0 ? 1 : -1;
                float localHeight = SurfaceHeight(nearPosition.xz);
                float entryDistance = 0;
                if (nearPosition.y > localHeight)
                {
                    if (ray.y >= -0.001) return scene;
                    entryDistance = max(0, (localHeight - nearPosition.y) / ray.y);
                    // Fill the thin water segment lost when the near clip plane cuts through a wave.
                    // More distant entries are already composited by the visible front surface.
                    if (entryDistance > max(_WaterNearClip * 2, 0.15)) return scene;
                }
                float3 safeRay = float3(ray.x >= 0 ? max(ray.x, 0.00001) : min(ray.x, -0.00001),
                    ray.y >= 0 ? max(ray.y, 0.00001) : min(ray.y, -0.00001),
                    ray.z >= 0 ? max(ray.z, 0.00001) : min(ray.z, -0.00001));
                float3 boxTop = _WaterBoundsMax.xyz;
                boxTop.y += _WaterWaves.w;
                float3 a = (_WaterBoundsMin.xyz - nearPosition) / safeRay;
                float3 b = (boxTop - nearPosition) / safeRay;
                float3 enter = min(a, b);
                float3 exit = max(a, b);
                float start = max(entryDistance, max(0, max(enter.x, max(enter.y, enter.z))));
                float finish = min(maxDistance, min(exit.x, min(exit.y, exit.z)));
                if (ray.y > 0.001)
                {
                    float hit = max(0, (SurfaceHeight(nearPosition.xz) - nearPosition.y) / ray.y);
                    // Two refinements follow the same moving surface as the visible mesh.
                    hit = max(0, (SurfaceHeight((nearPosition + ray * hit).xz) - nearPosition.y) / ray.y);
                    hit = max(0, (SurfaceHeight((nearPosition + ray * hit).xz) - nearPosition.y) / ray.y);
                    finish = min(finish, hit);
                }
                float waterDistance = max(0, finish - start);
                if (waterDistance > 0)
                    scene.rgb *= 1 + Caustics(endPosition, receiverNormal, uv);
                half3 transmission = exp(-max(_WaterAbsorption.rgb, 0.001) * waterDistance);
                // Forward scattering brightens the view toward the sun without ray marching.
                float sunGlow = pow(saturate(dot(ray, _MainLightPosition.xyz)), 12) * 0.25;
                float depthBelowSurface = max(0, SurfaceHeight(nearPosition.xz) - nearPosition.y);
                float daylight = 0.55 + 0.45 * exp(-depthBelowSurface * 0.04);
                half3 scatter = _WaterScatter.rgb * (daylight + sunGlow * _MainLightColor.rgb);
                return half4(scene.rgb * _WaterBrightness * transmission + scatter * (1 - transmission), scene.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
