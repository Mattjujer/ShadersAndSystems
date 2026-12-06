#ifndef SAS_WATER_PATTERNS_INCLUDED
#define SAS_WATER_PATTERNS_INCLUDED

// Small, shared, repeatable lookup: R caustics, G foam breakup, B bubble rims, A fine breakup.
// Generated once in the editor, mipmapped and sampled in linear space.
TEXTURE2D(_WaterPattern);
SAMPLER(sampler_WaterPattern);

half4 WaterPattern(float2 uv)
{
    return SAMPLE_TEXTURE2D(_WaterPattern, sampler_WaterPattern, uv);
}

#endif
