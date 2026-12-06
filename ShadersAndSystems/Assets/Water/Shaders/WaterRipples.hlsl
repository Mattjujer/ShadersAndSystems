#ifndef SAS_WATER_RIPPLES_INCLUDED
#define SAS_WATER_RIPPLES_INCLUDED

// Same compact pulse as WaterSurface.HeightAt; one fixed pool, no simulation textures.
void InteractionRipples(float2 p, float4 ripples[24], float4 shapes[24], int count, float4 bounds, float4 settings,
    out float height, out float2 slope, out float foam)
{
    height = 0; slope = 0; foam = 0;
    if (count == 0 || any(p < bounds.xy) || any(p > bounds.zw)) return;
    [loop] for (int i = 0; i < count; i++)
    {
        float age = settings.z - ripples[i].z;
        float2 delta = p - ripples[i].xy;
        if (shapes[i].z > 0)
        {
            float speed = length(shapes[i].xy);
            float2 direction = shapes[i].xy / speed;
            float2 across = float2(-direction.y, direction.x);
            float along = dot(delta, direction);
            float localAge = max(0, age - clamp(along, -shapes[i].z, shapes[i].z) / speed);
            if (localAge >= settings.y) continue;
            float side = dot(delta, across);
            float widthWake = 0.16 + localAge * 0.07;
            float end = max(0, abs(along) - shapes[i].z);
            float qWake = (abs(side) - shapes[i].w - localAge * settings.w) / widthWake;
            if (end > widthWake * 2.5 || abs(qWake) > 2.5) continue;
            float fadeWake = saturate(1 - localAge / settings.y);
            float cap = exp(-2 * end * end / (widthWake * widthWake));
            float energy = ripples[i].w * fadeWake * fadeWake * saturate(localAge * 6);
            float gaussian = exp(-1.5 * qWake * qWake);
            float pulse = energy * (1 - qWake * qWake) * gaussian;
            height += pulse * cap;
            float derivative = energy * gaussian * qWake * (3 * qWake * qWake - 5) / widthWake;
            slope += derivative * cap * (across * (side >= 0 ? 1 : -1) + direction * ((settings.w + qWake * 0.07) / speed));
            if (end > 0) slope += direction * (pulse * cap * -4 * end / (widthWake * widthWake) * sign(along));
            // The arms spread with age; the material breaks up their fading coverage into foam flecks.
            foam = max(foam, gaussian * cap * fadeWake * saturate(localAge * 6) * saturate(ripples[i].w * 14));
            continue;
        }
        float radius = 0.15 + age * settings.x;
        float width = 0.4 + age * 0.12;
        if (any(abs(delta) > radius + width * 2.5)) continue;
        float r = length(delta);
        float q = (r - radius) / width;
        if (abs(q) > 2.5) continue;
        float fade = saturate(1 - age / settings.y);
        float energy = ripples[i].w * fade * fade * saturate(age * 8);
        float gaussian = exp(-1.5 * q * q);
        height += energy * (1 - q * q) * gaussian;
        slope += energy * gaussian * q * (3 * q * q - 5) / width * delta / max(r, 0.001);
        foam = max(foam, gaussian * fade * fade * saturate(age * 8) * saturate(ripples[i].w * 12));
    }
}
#endif
