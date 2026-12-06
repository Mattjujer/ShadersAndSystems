#ifndef SAS_WATER_WAVES_INCLUDED
#define SAS_WATER_WAVES_INCLUDED

// Shared by surface shading, underwater intersection and WaterSurface.HeightAt (CPU).
void WaterWave(float2 p, float2 direction, float frequency, float amplitude, float phase,
    inout float height, inout float2 slope)
{
    float s, c;
    sincos(dot(p, direction) * frequency + phase, s, c);
    height += amplitude * s;
    slope += amplitude * frequency * c * direction;
}

void WaterWaves(float2 p, float heightScale, float wavelength, float time,
    out float height, out float2 slope)
{
    height = 0;
    slope = 0;
    float k = TWO_PI / max(wavelength, 0.5);
    WaterWave(p, float2(0.8, 0.6), k, heightScale, time * 1.2, height, slope);
    WaterWave(p, float2(-0.6, 0.8), k * 1.87, heightScale * 0.4, time * 1.65, height, slope);
    WaterWave(p, float2(0.28, -0.96), k * 3.1, heightScale * 0.2, time * 2.1, height, slope);
}
#endif
