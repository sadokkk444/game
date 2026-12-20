// Shared by the map's shaders: 3D noise, and the light (sun, shadow, sky).
#ifndef MAP_NOISE_INCLUDED
#define MAP_NOISE_INCLUDED

// A random number for a lattice point, in whole-number arithmetic (#138). hash31(i + 1) asked from one cell and
// hash31(i) from the next must be the same number to the last bit: a float hash, rounded a little differently by the
// compiler in the two places, puts a seam on every lattice line (thin lines in a grid across the map).
float hash31(float3 p)
{
    uint3 q = (uint3)(int3)round(p);
    uint h = q.x * 1597334677u ^ q.y * 3812015801u ^ q.z * 2798796415u;
    h = (h ^ (h >> 16)) * 2246822519u;
    h ^= h >> 13;
    return h * (1.0 / 4294967295.0);
}
float noise3(float3 p)
{
    float3 i = floor(p), f = saturate(p - i); f = f * f * (3 - 2 * f);   // f from i itself, kept in 0..1 (#138)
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
    // Broad banks of moving cloud shadow. Project the same pattern on the crowns and the hills.
    float3 sky = float3(p.xz + sun.direction.xz * p.y, 9.3);
    sky.xy += float2(0.031, -0.016) * _Time.y;
    float cloud = noise3(sky * 0.46) * 0.68 + noise3(sky * 1.14) * 0.32;
    float light = 1 - smoothstep(0.46, 0.81, cloud) * 0.47;
    half3 ambient = SampleSH(n) + half3(0.025, 0.047, 0.088) * (1 - d);
    half3 beam = sun.color * d * sun.shadowAttenuation * light;
    return ambient + beam;
}

// In the oblique views, distant slopes lose contrast against the sky.
half3 mapAir(half3 color, float3 p)
{
    float mist = smoothstep(3.3, 10.5, distance(_WorldSpaceCameraPos, p)) * (1 - unity_OrthoParams.w);
    return lerp(color, half3(0.44, 0.63, 0.90), mist * 0.44);
}
#endif
