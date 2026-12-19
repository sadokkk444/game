// Shared by the map's shaders: 3D noise, and the light (sun, shadow, sky).
#ifndef MAP_NOISE_INCLUDED
#define MAP_NOISE_INCLUDED

float hash31(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
float noise3(float3 p)
{
    float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(hash31(i), hash31(i + float3(1,0,0)), f.x), lerp(hash31(i + float3(0,1,0)), hash31(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(hash31(i + float3(0,0,1)), hash31(i + float3(1,0,1)), f.x), lerp(hash31(i + float3(0,1,1)), hash31(i + float3(1,1,1)), f.x), f.y), f.z);
}
float fbm3(float3 p)
{
    float3x3 t = float3x3(0.00, 1.62, 1.22, -1.62, 0.73, -0.97, -1.22, -0.97, 1.30);      // turned and doubled each time
    float s = noise3(p) * 0.5; p = mul(t, p) + 7.1; s += noise3(p) * 0.27; p = mul(t, p) + 3.7; s += noise3(p) * 0.15; p = mul(t, p) + 1.9;
    return s + noise3(p) * 0.08;
}
// Broken rock: sharp creases where the noise crosses its middle.
// Each size is turned and bent, so the noise's own square grid never shows.
float3 turn(float3 p) { return float3(dot(p, float3(0.00, 0.80, 0.60)), dot(p, float3(-0.80, 0.36, -0.48)), dot(p, float3(-0.60, -0.48, 0.64))); }
float crease(float3 p)
{
    p = turn(p); p += (float3(noise3(p * 0.7), noise3(p * 0.7 + 11), noise3(p * 0.7 + 23)) - 0.5) * 1.6;
    float a = abs(noise3(p) * 2 - 1); p = turn(p) * 2.2 + 5;
    float b = abs(noise3(p) * 2 - 1); p = turn(p) * 2.1 + 9;
    return a * 0.6 + b * 0.3 + abs(noise3(p) * 2 - 1) * 0.15;
}

// Tilts a normal by a height h (world units) that is only known per pixel.
float3 bump(float3 n, float3 p, float h)
{
    float3 dx = ddx(p), dy = ddy(p);
    float3 r1 = cross(dy, n), r2 = cross(n, dx);
    float det = dot(dx, r1);
    float3 g = sign(det) * (ddx(h) * r1 + ddy(h) * r2);
    return normalize(max(abs(det), 1e-9) * n - clamp(g, -1.2 * abs(det), 1.2 * abs(det)));
}

half3 mapLight(float3 n, float3 p, float wrap)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(p));
    float d = saturate((dot(n, sun.direction) + wrap) / (1 + wrap));
    return sun.color * d * sun.shadowAttenuation + SampleSH(n);
}
#endif
