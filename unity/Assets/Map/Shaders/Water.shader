// Open water for the fantasy map (URP).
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
            #pragma target 3.5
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
                float4 _Wakes[6];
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

            // Wind-driven cloud banks at the outer edge of the sea. Use several rotated
            // octaves and sample towards the sun to light the edges of the billows.
            float billows(float2 p)
            {
                const float2x2 turn = float2x2(1.61, -1.24, 1.24, 1.61);
                float density = 0, weight = 0.52;
                [unroll] for (int j = 0; j < 6; ++j)
                {
                    density += weight * noise(p);
                    p = mul(turn, p) + 5.43;
                    weight *= 0.51;
                }
                return density;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz;
                float2 uv = (p - _MapRect.xy) / _MapRect.zw;
                float d = SAMPLE_TEXTURE2D(_CoastDistance, sampler_CoastDistance, saturate(uv)).r * _MaxDistance; // world units from the shore
                if (any(uv < 0) || any(uv > 1)) d = _MaxDistance;

                // Waves: a normal from the height's slope.
                float wind = noise(p * 0.62 + t * 0.04);
                float2 q = p * _WaveScale + float2(wind, noise(p * 0.95 - t * 0.025)) * 1.14;
                float e = 0.02;
                float h0 = waves(q, t);
                float hx = waves(q + float2(e, 0), t);
                float hz = waves(q + float2(0, e), t);
                float3 n = normalize(float3(-(hx - h0) / e * _WaveStrength * 0.1, 1, -(hz - h0) / e * _WaveStrength * 0.1));

                // Colour by depth (the distance to the shore stands in for depth).
                float patches = noise(p * 0.9) * 0.5 + noise(p * 2.1 + 9) * 0.3 + noise(p * 5.3 + 4) * 0.2;   // reefs, sand and currents
                float depth = d * (0.54 + 0.96 * patches);
                float2 current = p * float2(9, 19) + float2(t * 0.18, h0 * 0.7);
                float chop = noise(current) * 0.48 + noise(current * 2.23 - t * 0.4) * 0.32
                           + noise(current * 4.1 + t * 0.54) * 0.20;
                half3 lagoon = _Shallow.rgb * half3(0.8, 1.23, 1.11) * (0.52 + 0.94 * patches);
                half3 col = lerp(lagoon, _Mid.rgb * half3(0.96, 0.76, 0.84), smoothstep(0.045, 0.46, depth));
                half3 deep = _Deep.rgb * half3(0.92, 0.57, 0.66) * (0.53 + 0.9 * patches);
                col = lerp(col, deep, smoothstep(0.18, 1.69, depth));
                col *= 0.59 + 0.78 * chop;
                col *= lerp(half3(0.31, 0.38, 0.56), 1, smoothstep(0.035, 0.205, d));
                float caustic = abs(noise(current * 1.4 + h0 * 0.23) - 0.5);
                col += half3(0.04, 0.20, 0.13) * (1 - smoothstep(0.01, 0.075, caustic)) * (1 - smoothstep(0.14, 0.55, depth));
                // Reuse the animated wave slopes for ripples and scattered silver crests.
                half ripple = saturate(n.z * 4.3 + h0 * 0.35);
                col *= 0.81 + 0.52 * ripple;
                // Wind tears the crests into short bright strokes, with smaller flecks along their edges.
                float lip = abs(chop - 0.57 + n.z * 0.22);
                float crest = (1 - smoothstep(0.01, 0.085, lip)) * smoothstep(0.28, 0.76, ripple + 0.33 * (patches - 0.45));
                col += half3(0.18, 0.29, 0.36) * crest * smoothstep(0.16, 0.74, wind);
                col += half3(0.94, 1.12, 1.21) * smoothstep(0.69, 0.85, chop) * ripple;
                col += half3(0.19, 0.31, 0.39) * smoothstep(0.66, 1.0, ripple) * smoothstep(0.38, 0.76, patches);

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
                float mist = smoothstep(3.3, 10.5, distance(_WorldSpaceCameraPos, i.positionWS)) * (1 - unity_OrthoParams.w);
                col = lerp(col, half3(0.44, 0.63, 0.90), mist * 0.44);
                float3 H = normalize(sun.direction + V);
                float spec = pow(saturate(dot(n, H)), 500) * 0.45 * sun.shadowAttenuation;
                col += sun.color * spec;

                // Foam: white water broken by noise, thick where waves hit the rock, then torn strips further out.
                // Skip the foam noise in open water.
                if (d < 0.42)
                {
                    float2 w = p + (float2(noise(p * 4 + t * 0.10), noise(p * 4 + 17 - t * 0.08)) - 0.5) * 0.22;
                    float lace = abs(noise(w * 17 + t * 0.12) * 2 - 1) * 0.6 + abs(noise(w * 38 - t * 0.15) * 2 - 1) * 0.4;   // thin web of bubbles
                    float clumps = noise(w * 3.5 + 31);
                    float surf = 1 - smoothstep(0.0, 0.06 + 0.18 * clumps, d);
                    float swell = smoothstep(0.72, 1.0, sin((d + 0.10 * noise(w * 5)) * 34 + t * 1.1) * 0.5 + 0.5) * (1 - smoothstep(0.10, 0.42, d)) * smoothstep(0.45, 0.7, noise(w * 2.6 + 5));
                    float curl = abs(d - 0.074 - 0.042 * noise(w * 14 - t * 0.32) - 0.025 * sin(16 * clumps + t));
                    float breaker = (1 - smoothstep(0.005, 0.029, curl)) * (1 - smoothstep(0.32, 0.72, lace));
                    float foam = saturate(surf * (1 - smoothstep(0.12, 0.54, lace - 0.12 * surf))
                               + swell * (1 - smoothstep(0.15, 0.48, lace)) + breaker);
                    col = lerp(col, _Foam.rgb * (0.83 + 0.5 * shadow), foam);
                }

                // Moving froth in the wake of each hull. The bow cuts a thin line which
                // spreads, breaks and fades behind the stern.
                [unroll] for (int ship = 0; ship < 6; ship++)
                {
                    float4 route = _Wakes[ship];
                    float2 delta = p - route.xy;
                    if (dot(delta, delta) > 1.3 || dot(route.zw, route.zw) < 0.01) continue;
                    float aft = 0.345 - dot(delta, route.zw);
                    float side = abs(dot(delta, float2(-route.w, route.z)));
                    float wake = side - 0.235 * aft - 0.028 - (chop - 0.5) * (0.055 + aft * 0.13);
                    float wash = (1 - smoothstep(0.006, 0.037 + 0.073 * max(0, aft), abs(wake)))
                               * smoothstep(-0.06, 0.13, aft) * (1 - smoothstep(0.32, 1.03, aft));
                    col = lerp(col, _Foam.rgb, wash * smoothstep(0.18, 0.72, chop));
                }

                // Leave a clear channel around the coast and ships. Fade this layer as the player zooms in.
                float2 edge = abs((p - float2(1.3, 0.50)) / float2(10.67, 7.72));
                float frame = smoothstep(1.035, 1.39, length(edge));
                float cover = frame * smoothstep(0.78, 2.04, d) * unity_OrthoParams.w * smoothstep(4, 5.8, unity_OrthoParams.y);
                if (cover > 0.001)
                {
                    float2 cloudUV = p * 1.45 + float2(0.028, -0.011) * t;
                    float profile = billows(cloudUV);
                    float sunward = billows(cloudUV - float2(0.16, 0.083));
                    float vapor = profile + cover * 0.49;
                    half3 silver = lerp(half3(0.16, 0.25, 0.39), half3(1.38, 1.26, 1.16),
                        saturate((profile - sunward) * 3.2 + 0.38 + (profile - 0.5)));
                    col = lerp(col, silver, smoothstep(0.53, 0.88, vapor) * smoothstep(0, 0.43, cover));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
