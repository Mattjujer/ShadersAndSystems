#ifndef OIL_BRUSH_INCLUDED
#define OIL_BRUSH_INCLUDED

float3 OilHash(float2 p)
{
    float3 h = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    h += dot(h, h.yxz + 33.33);
    return frac((h.xxy + h.yzz) * h.zyx);
}

// Irregular overlapping dabs, with individual pigment, angle and bristle ridges.
// Smooth weighted overlaps avoid the hard outlines of a Voronoi mosaic.
float3 OilDabs(float2 p)
{
    float2 cell = floor(p);
    float footprint = max(length(ddx(p)), length(ddy(p)));
    float ridgeVisibility = 1 - smoothstep(0.03, 0.24, footprint);
    float3 paint = 0;
    float weightSum = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 id = cell + float2(x, y);
        float3 seed = OilHash(id);
        float2 delta = p - (id + 0.5 + (seed.xy - 0.5) * 0.65);
        float angle = radians(_BrushAngle) + (seed.z - 0.5) * _AngleVariation * 2.4;
        float s, c; sincos(angle, s, c);
        float2 q = float2(c * delta.x + s * delta.y, -s * delta.x + c * delta.y);
        q.x /= _BrushLength;
        q.y += sin(q.x * 3.0 + seed.x * 6.28) * 0.09;
        float d = dot(q, q * float2(1.8, 5.0));
        float weight = exp2(-d * 5.5);
        float body = exp2(-d * 1.7);
        float fibers = sin(q.y * 48 + sin(q.x * 7 + seed.y * 20) * 1.4);
        float height = body * (0.7 + fibers * 0.16 * _Bristles * ridgeVisibility);
        paint += float3(height, seed.x * 2 - 1, seed.z * 2 - 1) * weight;
        weightSum += weight;
    }
    paint /= max(weightSum, 0.00001);
    // Broad pigment settles to its average when the dabs become sub-pixel.
    paint.yz *= 1 - smoothstep(0.4, 1.5, footprint);
    return paint;
}

float3 OilTriplanar(float3 positionOS, float3 normalOS)
{
    float3 weights = pow(abs(normalOS), 6);
    weights /= max(dot(weights, 1), 0.0001);
    float3 p = positionOS * _BrushScale;
    return OilDabs(p.zy + 19.7) * weights.x + OilDabs(p.xz + 7.3) * weights.y + OilDabs(p.xy) * weights.z;
}

struct OilSurface
{
    float height;
    float pigment;
    float temperature;
    float dry;
    float3 gradientOS;
};

float4 OilBrushPlane(float2 position, out float2 gradient)
{
    float s, c; sincos(radians(_BrushAngle), s, c);
    float2 p = float2(c * position.x + s * position.y, -s * position.x + c * position.y);
    p.x /= _BrushLength;
    p += float2(sin(p.y * 0.9), sin(p.x * 0.7 + 2)) * _AngleVariation * 0.08;
    float2 uv = p * 0.125;
    float4 pigment = SAMPLE_TEXTURE2D(_BrushMap, sampler_BrushMap, uv);
    float4 slopes = SAMPLE_TEXTURE2D(_BrushRelief, sampler_BrushRelief, uv) * 4 - 2;
    // A second smaller layer breaks repeated outlines and gives the loaded strokes a dry scumble.
    float4 detail = SAMPLE_TEXTURE2D(_BrushMap, sampler_BrushMap, uv * 2.13 + float2(0.37, 0.19));
    float4 detailSlopes = SAMPLE_TEXTURE2D(_BrushRelief, sampler_BrushRelief, uv * 2.13 + float2(0.37, 0.19)) * 4 - 2;
    float2 g = (slopes.rg + slopes.ba * _Bristles) * 0.85 +
        (detailSlopes.rg + detailSlopes.ba * _Bristles) * 0.3;
    g.x /= _BrushLength;
    gradient = float2(c * g.x - s * g.y, s * g.x + c * g.y);
    return lerp(pigment, detail, 0.22);
}

OilSurface OilSampleSurface(float3 positionOS, float3 normalOS)
{
    OilSurface o = (OilSurface)0;
    if (_BakedBrush < 0.5)
    {
        float3 dab = OilTriplanar(positionOS, normalOS);
        o.height = dab.x; o.pigment = dab.y; o.temperature = dab.z; o.dry = dab.x;
        return o;
    }
    float3 weights = pow(abs(normalOS), 5);
    weights /= max(dot(weights, 1), 0.0001);
    float3 p = positionOS * _BrushScale;
    float2 gx, gy, gz;
    float4 x = OilBrushPlane(p.zy + 19.7, gx);
    float4 y = OilBrushPlane(p.xz + 7.3, gy);
    float4 z = OilBrushPlane(p.xy, gz);
    float4 paint = x * weights.x + y * weights.y + z * weights.z;
    o.height = paint.r; o.pigment = paint.g * 2 - 1; o.temperature = paint.b * 2 - 1; o.dry = paint.a;
    o.gradientOS = float3(0, gx.y, gx.x) * weights.x + float3(gy.x, 0, gy.y) * weights.y + float3(gz.x, gz.y, 0) * weights.z;
    o.gradientOS -= normalOS * dot(o.gradientOS, normalOS);
    return o;
}

float3 OilBakedNormal(float3 normalOS, float3 gradientOS)
{
    // A gradient is a covector: the inverse transpose keeps paint correct under non-uniform scale.
    float3 baseNormal = TransformObjectToWorldNormal(normalOS, false);
    float3 gradient = TransformObjectToWorldNormal(gradientOS, false) * _Impasto;
    gradient /= max(length(baseNormal), 0.0001);
    gradient *= min(1, 1.6 / max(length(gradient), 0.0001));
    return normalize(normalize(baseNormal) - gradient);
}

// Surface gradient perturbation works without tangents or UV seams.
float3 OilReliefNormal(float3 positionWS, float3 normalWS, float height)
{
    float3 dpdx = ddx(positionWS), dpdy = ddy(positionWS);
    float3 r1 = cross(dpdy, normalWS), r2 = cross(normalWS, dpdx);
    float determinant = dot(dpdx, r1);
    float3 gradient = (ddx(height) * r1 + ddy(height) * r2) *
        (determinant < 0 ? -1 : 1) / max(abs(determinant), 0.000001);
    // Cap extreme grazing-angle derivatives so ridges cannot flip the surface.
    gradient *= min(1, 1.5 / max(length(gradient), 0.0001));
    return normalize(normalWS - gradient);
}

float OilValues(float value)
{
    float scaled = saturate(value) * _ValueSteps;
    float edge = smoothstep(0.5 - _StepSoftness * 0.49, 0.5 + _StepSoftness * 0.49, frac(scaled));
    return (floor(scaled) + edge) / _ValueSteps;
}
#endif
