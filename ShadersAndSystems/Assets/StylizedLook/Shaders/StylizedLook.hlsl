#ifndef SHADERS_AND_SYSTEMS_STYLIZED_LOOK_INCLUDED
#define SHADERS_AND_SYSTEMS_STYLIZED_LOOK_INCLUDED

// Global "look" driven by StylizedLookController. Any shader can include this file
// to share the same ramp, colored shadows, rim, fog and outline settings.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_LookRamp); SAMPLER(sampler_LookRamp);
half4 _LookShadowColor;
float4 _LookShadowParams;      // x cast shadow strength
half4 _LookAmbientSky, _LookAmbientEquator, _LookAmbientGround;
half4 _LookRimColor;
float4 _LookRimParams;         // x width, y softness, z lit-side only
half4 _LookSpecColor;
float4 _LookSpecParams;        // x N.H threshold, y softness
half4 _LookFogNear, _LookFogFar;
float4 _LookFogParams;         // x start, y end, z max opacity, w curve
half4 _LookHeightFogColor;
float4 _LookHeightFogParams;   // x base height, y falloff, z opacity, w start distance
half4 _LookOutlineColor;
float4 _LookOutlineParams;     // x width px @1080p, y albedo mix, z fade start, w fade end
float4 _LookPractical;         // rgb color, w intensity
float _LookDebugView;          // 0 off, 1 lighting, 2 values, 3 ramp, 4 albedo

// The controller always writes a fog end > 0. Without one, materials still render with defaults.
bool LookReady() { return _LookFogParams.y > 0; }

half3 LookRamp(float t)
{
    if (!LookReady()) return smoothstep(0.47, 0.5, t).xxx;
    return SAMPLE_TEXTURE2D_LOD(_LookRamp, sampler_LookRamp, float2(t, 0.5), 0).rgb;
}

half3 LookShadowColor() { return LookReady() ? _LookShadowColor.rgb : half3(0.45, 0.45, 0.6); }

half3 LookAmbient(float3 normalWS)
{
    if (!LookReady()) return SampleSH(normalWS);
    float up = saturate(normalWS.y), down = saturate(-normalWS.y);
    return _LookAmbientSky.rgb * up + _LookAmbientGround.rgb * down + _LookAmbientEquator.rgb * (1 - up - down);
}

half3 LookApplyFog(half3 color, float3 positionWS)
{
    if (!LookReady()) return color;
    float distanceToCamera = distance(positionWS, _WorldSpaceCameraPos);
    float d = saturate((distanceToCamera - _LookFogParams.x) / (_LookFogParams.y - _LookFogParams.x));
    d = pow(d, max(_LookFogParams.w, 0.05));
    half3 fogColor = lerp(_LookFogNear.rgb, _LookFogFar.rgb, d);
    color = lerp(color, fogColor, d * _LookFogParams.z);

    float height = saturate((_LookHeightFogParams.x + _LookHeightFogParams.y - positionWS.y) / max(_LookHeightFogParams.y, 0.01));
    float reach = saturate(distanceToCamera / max(_LookHeightFogParams.w, 0.01));
    color = lerp(color, _LookHeightFogColor.rgb, height * height * reach * _LookHeightFogParams.z);
    return color;
}

// Distance fog opacity only (0..1). Additive effects fade by this instead of mixing in fog color.
float LookFogAmount(float3 positionWS)
{
    if (!LookReady()) return 0;
    float d = saturate((distance(positionWS, _WorldSpaceCameraPos) - _LookFogParams.x) / (_LookFogParams.y - _LookFogParams.x));
    return pow(d, max(_LookFogParams.w, 0.05)) * _LookFogParams.z;
}

half3 LookDebugValue(half3 color)
{
    if (_LookDebugView > 1.5 && _LookDebugView < 2.5) return dot(color, half3(0.2126, 0.7152, 0.0722)).xxx;
    return color;
}

#endif
