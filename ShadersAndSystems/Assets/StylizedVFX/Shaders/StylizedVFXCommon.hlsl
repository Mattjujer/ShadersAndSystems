#ifndef SHADERS_AND_SYSTEMS_STYLIZED_VFX_COMMON_INCLUDED
#define SHADERS_AND_SYSTEMS_STYLIZED_VFX_COMMON_INCLUDED

#include "Assets/StylizedLook/Shaders/StylizedLook.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

float VfxHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float VfxNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(VfxHash(i), VfxHash(i + float2(1, 0)), f.x),
                lerp(VfxHash(i + float2(0, 1)), VfxHash(i + float2(1, 1)), f.x), f.y);
}

float VfxFbm(float2 p) { return VfxNoise(p) * 0.65 + VfxNoise(p * 2.13 + 7.1) * 0.35; }

// 0 where the effect touches opaque geometry, 1 once it is `distance` metres in front of it.
float VfxDepthFade(float4 positionCS, float3 positionWS, float distance)
{
    if (distance <= 0.001) return 1;
    float2 uv = GetNormalizedScreenSpaceUV(positionCS);
    float sceneDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
    float depth = -TransformWorldToView(positionWS).z;
    return saturate((sceneDepth - depth) / distance);
}

// Fades effects out as the camera gets close, so cards and particles never pop through the lens.
float VfxCameraFade(float3 positionWS, float start, float end)
{
    if (end <= 0.001) return 1;
    return saturate((distance(positionWS, _WorldSpaceCameraPos) - start) / max(end - start, 0.001));
}

#endif
