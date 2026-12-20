// Test water for the fantasy map (URP).
// Deep and shallow colours from the distance to the coast, foam lines along the shore,
// small moving waves, sun glints, the sky's reflection, and land shadows on the water.
Shader "Map/Water"
{
    Properties
    {
        _CoastDistance ("Coast distance (0 = shore, 1 = far)", 2D) = "white" {}
        _MapRect ("Map rect: x min, z min, width, depth", Vector) = (-16, -10, 32, 20)
        _MaxDistance ("Distance at 1 in the texture", Float) = 3
        _Deep ("Deep", Color) = (0.066, 0.306, 0.478, 1)
        _Mid ("Mid", Color) = (0.08, 0.45, 0.62, 1)
        _Shallow ("Shallow", Color) = (0.122, 0.651, 0.671, 1)
        _Foam ("Foam", Color) = (0.95, 0.97, 0.95, 1)
        _Sky ("Sky reflection", Color) = (0.62, 0.78, 0.92, 1)
        _WaveScale ("Wave scale", Float) = 2.2
        _WaveStrength ("Wave strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CoastDistance); SAMPLER(sampler_CoastDistance);
            CBUFFER_START(UnityPerMaterial)
                float4 _CoastDistance_ST;
                float4 _MapRect;
                float _MaxDistance;
                half4 _Deep, _Mid, _Shallow, _Foam, _Sky;
                float _WaveScale, _WaveStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // A random number for a lattice point, in whole-number arithmetic (#138). hash21(i + 1) asked from one cell
            // and hash21(i) from the next must be the same number to the last bit: with float arithmetic the compiler
            // may round the two a little differently, and this kind of hash turns one bit into another number, so
            // the noise had a seam on every lattice line (thin bright lines in a grid across the sea).
            float hash21(float2 p)
            {
                uint2 q = (uint2)(int2)round(p);
                uint h = q.x * 1597334677u ^ q.y * 3812015801u;
                h = (h ^ (h >> 16)) * 2246822519u;
                h ^= h >> 13;
                return h * (1.0 / 4294967295.0);
            }
            float noise(float2 p)
            {
                float2 i = floor(p), f = saturate(p - i);   // f from i itself, kept in 0..1: no seam on the lattice lines (#138)
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }
            // Height of the small waves, for the normal.
            float waves(float2 p, float t)
            {
                float h = 0;
                h += sin(dot(p, float2(0.8, 0.6)) * 3.1 + t * 1.3) * 0.50;
                h += sin(dot(p, float2(-0.5, 0.9)) * 4.7 + t * 1.7) * 0.30;
                h += sin(dot(p, float2(0.95, -0.3)) * 7.3 + t * 2.3) * 0.15;
                h += (noise(p * 3.0 + t * 0.3) - 0.5) * 0.6;
                h += (noise(p * 7.0 - t * 0.4) - 0.5) * 0.3;
                return h;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz;
                float2 uv = (p - _MapRect.xy) / _MapRect.zw;
                float d = SAMPLE_TEXTURE2D(_CoastDistance, sampler_CoastDistance, saturate(uv)).r * _MaxDistance; // world units from the shore
                if (any(uv < 0) || any(uv > 1)) d = _MaxDistance;

                // Waves: a normal from the height's slope.
                float2 q = p * _WaveScale;
                float e = 0.02;
                float h0 = waves(q, t);
                float hx = waves(q + float2(e, 0), t);
                float hz = waves(q + float2(0, e), t);
                float3 n = normalize(float3(-(hx - h0) / e * _WaveStrength * 0.1, 1, -(hz - h0) / e * _WaveStrength * 0.1));

                // Colour by depth (the distance to the shore stands in for depth).
                half3 col = lerp(_Shallow.rgb, _Mid.rgb, smoothstep(0.02, 0.55, d));
                float patches = noise(p * 0.9) * 0.5 + noise(p * 2.1 + 9) * 0.3 + noise(p * 5.3 + 4) * 0.2;   // reefs, sand and currents
                float depth = d * (0.55 + 0.9 * patches);
                col = lerp(_Shallow.rgb * (0.75 + 0.5 * patches), _Mid.rgb, smoothstep(0.02, 0.50, depth));
                col = lerp(col, _Deep.rgb * (0.82 + 0.36 * patches), smoothstep(0.35, 2.4, depth));

                // Light.
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
                float shadow = lerp(0.55, 1.0, sun.shadowAttenuation);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndl = saturate(dot(n, sun.direction));
                col *= (0.55 + 0.45 * ndl) * shadow;

                // Sky reflection at grazing angles, and sun glints.
                float fres = pow(1 - saturate(dot(n, V)), 4);
                col = lerp(col, _Sky.rgb, fres * 0.55);
                float3 H = normalize(sun.direction + V);
                float spec = pow(saturate(dot(n, H)), 500) * 0.45 * sun.shadowAttenuation;
                col += sun.color * spec;

                // Foam: white water broken by noise, thick where waves hit the rock, then torn strips further out.
                float2 w = p + (float2(noise(p * 4 + t * 0.10), noise(p * 4 + 17 - t * 0.08)) - 0.5) * 0.22;
                float lace = abs(noise(w * 17 + t * 0.12) * 2 - 1) * 0.6 + abs(noise(w * 38 - t * 0.15) * 2 - 1) * 0.4;   // thin web of bubbles
                float clumps = noise(w * 3.5 + 31);
                float surf = 1 - smoothstep(0.0, 0.10 + 0.22 * clumps, d);
                float swell = smoothstep(0.72, 1.0, sin((d + 0.10 * noise(w * 5)) * 34 + t * 1.1) * 0.5 + 0.5) * (1 - smoothstep(0.10, 0.42, d)) * smoothstep(0.45, 0.7, noise(w * 2.6 + 5));
                float foam = saturate(surf * smoothstep(0.62, 0.15, lace - 0.45 * surf) + swell * smoothstep(0.42, 0.10, lace) * 0.8);
                col = lerp(col, _Foam.rgb * (0.75 + 0.25 * shadow), foam);

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
