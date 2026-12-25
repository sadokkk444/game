// _MapNoise is a seamless linear RGBA tile.
// R: broad tonal variation. G: independent directional variation.
// B: fine brush grain. A: soft cloud density baked from several scales.
#ifndef MAP_NOISE_INCLUDED
#define MAP_NOISE_INCLUDED

TEXTURE2D(_MapNoise); SAMPLER(sampler_MapNoise);
TEXTURE2D(_MapBiomes); SAMPLER(sampler_MapBiomes);
TEXTURE2D(_MapShade); SAMPLER(sampler_MapShade);
// The ground cleared for the towns that are shown (Scripts/Towns.cs). R: 0.5 on the edge, more inside. G: the same, with the shade
// that the trees there used to throw.
TEXTURE2D(_MapClear); SAMPLER(sampler_MapClear);
float _MapSettled;   // 0 while the lands are shared out, 1 when the towns stand on them (Scripts/LandMarks.cs)

float2 MapGroundUV(float2 xz)
{
    return xz / float2(24.0, 13.5) + 0.5;
}

half4 MapNoise(float2 uv)
{
    return half4(SAMPLE_TEXTURE2D(_MapNoise, sampler_MapNoise, uv));
}

half2 MapShade(float2 uv)
{
    return half2(SAMPLE_TEXTURE2D(_MapShade, sampler_MapShade, uv).rg);
}

#if !defined(_MAP_LIGHT)
half MapSunVisibility(float3 positionWS)
{
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float4 coord = ComputeScreenPos(TransformWorldToHClip(positionWS));
    #else
        float4 coord = TransformWorldToShadowCoord(positionWS);
    #endif
    return GetMainLight(coord).shadowAttenuation;
}

// Height relief on close views of the rock. Use float for the world-space derivatives.
half3 MapBump(half3 normalWS, float3 positionWS, half height)
{
    float3 n = float3(normalWS);
    float3 dx = ddx(positionWS);
    float3 dy = ddy(positionWS);
    float3 x = cross(dy, n);
    float3 y = cross(n, dx);
    float det = dot(dx, x);
    float limit = max(abs(det), 1e-9);
    float3 gradient = sign(det) * (ddx(float(height)) * x + ddy(float(height)) * y);
    return half3(normalize(limit * n - clamp(gradient, -limit, limit)));
}
#endif

float2 MapCloudUV(float3 positionWS, half3 sunDirection)
{
    float2 uv = (positionWS.xz + float2(sunDirection.xz) * positionWS.y) * 0.043;
    return uv + float2(0.00057, -0.00031) * _Time.y;
}

half MapCloudTransmittance(half cover)
{
    return 1.0h - 0.235h * smoothstep(0.45h, 0.81h, cover);
}

half MapCloudShadow(float3 positionWS, half3 sunDirection)
{
    return MapCloudTransmittance(MapNoise(MapCloudUV(positionWS, sunDirection)).a);
}

half3 MapLightingWithSkyFloor(half3 normalWS, Light sun, half wrap, half direct, half sky, half3 skyFloor)
{
    half diffuse = saturate((dot(normalWS, sun.direction) + wrap) / (1.0h + wrap));
    half3 ambient = SampleSH(normalWS) + half3(0.025h, 0.047h, 0.088h) * (1.0h - diffuse);
    ambient *= lerp(skyFloor, half3(1, 1, 1), sky);
    return ambient + sun.color * (diffuse * direct);
}

half3 MapLighting(half3 normalWS, Light sun, half wrap, half direct, half sky)
{
    return MapLightingWithSkyFloor(normalWS, sun, wrap, direct, sky, half3(0.48h, 0.55h, 0.68h));
}

half MapMist(float3 positionWS)
{
    float fade = smoothstep(3.3, 10.5, distance(_WorldSpaceCameraPos, positionWS));
    return half(fade * (1.0 - unity_OrthoParams.w));
}

half3 MapAir(half3 color, float3 positionWS)
{
    return lerp(color, half3(0.44h, 0.63h, 0.90h), MapMist(positionWS) * 0.44h);
}

float4 MapShadowPosition(float3 positionWS, float3 normalWS, float3 lightDirection)
{
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
    #if UNITY_REVERSED_Z
        positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
    #else
        positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
    #endif
    return positionCS;
}

// URP supplies these for the light currently rendering a shadow map.
float3 _LightDirection;
float3 _LightPosition;

float3 MapCasterDirection(float3 positionWS)
{
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        return normalize(_LightPosition - positionWS);
    #else
        return _LightDirection;
    #endif
}

struct MapDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

struct MapDepthVaryings
{
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_OUTPUT_STEREO
};

MapDepthVaryings MapStaticShadowVertex(MapDepthAttributes v)
{
    MapDepthVaryings o;
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.positionCS = MapShadowPosition(positionWS, normalWS, MapCasterDirection(positionWS));
    return o;
}

MapDepthVaryings MapStaticDepthVertex(MapDepthAttributes v)
{
    MapDepthVaryings o;
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
    return o;
}

float MapDepthFragment(MapDepthVaryings i) : SV_Target
{
    return i.positionCS.z;
}

#endif
