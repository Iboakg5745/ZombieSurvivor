#ifndef ZOMBIE_BRUITS
#define ZOMBIE_BRUITS

// Bruits calculés, sans texture : ils cassent la répétition des matières et servent à l'usure, à la saleté et à l'eau.

float Hacher(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float Hacher(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

/// Bruit doux entre 0 et 1.
float Bruit(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hacher(i), Hacher(i + float2(1, 0)), f.x),
        lerp(Hacher(i + float2(0, 1)), Hacher(i + float2(1, 1)), f.x), f.y);
}

float Bruit(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float bas = lerp(lerp(Hacher(i), Hacher(i + float3(1, 0, 0)), f.x),
        lerp(Hacher(i + float3(0, 1, 0)), Hacher(i + float3(1, 1, 0)), f.x), f.y);
    float haut = lerp(lerp(Hacher(i + float3(0, 0, 1)), Hacher(i + float3(1, 0, 1)), f.x),
        lerp(Hacher(i + float3(0, 1, 1)), Hacher(i + float3(1, 1, 1)), f.x), f.y);
    return lerp(bas, haut, f.z);
}

/// Bruit à trois échelles, entre 0 et 1 environ.
float Nuage(float2 p)
{
    return Bruit(p) * 0.55 + Bruit(p * 2.13 + 17.3) * 0.29 + Bruit(p * 4.71 + 5.1) * 0.16;
}

/// Turbulence : des crêtes nettes, comme l'écume, la rouille et la fumée.
float Turbulence(float3 p)
{
    return abs(Bruit(p) * 2.0 - 1.0) * 0.55 + abs(Bruit(p * 2.17 + 9.2) * 2.0 - 1.0) * 0.29 + abs(Bruit(p * 4.55 + 3.7) * 2.0 - 1.0) * 0.16;
}

#endif
