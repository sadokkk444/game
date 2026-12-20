// Water shader for the river (URP): turquoise water (the asset sheet's #1FA6AB), deeper in the middle,
// flowing ripples along the river, light edges where it meets the banks, and the sun's glint.
Shader "Map/River"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.122, 0.651, 0.671, 1)
        _Deep ("Deep", Color) = (0.07, 0.42, 0.55, 1)
        _Edge ("Edge", Color) = (0.80, 0.93, 0.90, 1)
        _Sky ("Sky", Color) = (0.70, 0.85, 0.95, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "River"
            Tags { "LightMode"="UniversalForward" }
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_StrategyMapTerrain); SAMPLER(sampler_StrategyMapTerrain);
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Edge, _Sky;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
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
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                // The banks of the land cut the water's real edge; "across" only says how far from the middle we are.
                float across = abs(i.uv.x - 0.5) * 2;
                float t = _Time.y * 0.5;
                float2 w = i.positionWS.xz + (float2(noise(i.positionWS.xz * 9), noise(i.positionWS.xz * 9 + 5)) - 0.5) * 0.06;
                float2 q = float2(i.uv.x * 5 + noise(w * 14) * 1.5, i.uv.y * 11 - t);
                float ripple = noise(q) * 0.5 + noise(q * float2(2.1, 2.7) + 7) * 0.3 + noise(w * 60) * 0.2;

                float2 terrainUV = i.positionWS.xz / float2(25, 14.5) + 0.5;
                float depth = i.positionWS.y - SAMPLE_TEXTURE2D(_StrategyMapTerrain, sampler_StrategyMapTerrain, terrainUV).r;
                float sandbar = 1 - smoothstep(0, 0.046, depth + 0.014 * (ripple - 0.5));
                float shallows = saturate(0.61 * sandbar + 0.52 * across + 0.36 * (noise(w * 9) - 0.5));
                half3 col = lerp(_Deep.rgb * half3(0.56, 0.64, 0.93), _Shallow.rgb * 1.39, shallows);
                float streak = abs(noise(float2(q.x * 4 + noise(w * 28), q.y * 0.58 - t)) - 0.5);
                col += half3(0.21, 0.49, 0.48) * (1 - smoothstep(0.01, 0.088, streak)) * smoothstep(0.46, 0.71, ripple);
                col = lerp(col, _Edge.rgb, (1 - smoothstep(0.001, 0.010, depth)) * (0.04 + 0.25 * ripple));
                // Narrow glints on the fast current break up the solid blue ribbon.
                col *= 0.70 + 0.60 * ripple;
                col += half3(0.07, 0.18, 0.20) * smoothstep(0.59, 0.78, ripple);
                float rapids = smoothstep(0.66, 0.82, ripple + 0.10 * noise(w * 3)) * smoothstep(0.45, 0.75, noise(float2(i.uv.y * 1.7, 3)));   // white water, only in some stretches
                col = lerp(col, _Edge.rgb, rapids * 0.65);

                float3 n = normalize(float3((ripple - 0.5) * 0.5, 1, (noise(q + 3) - 0.5) * 0.5));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 h = normalize(sun.direction + view);
                float spec = pow(saturate(dot(n, h)), 120) * 0.6;
                float fres = pow(1 - saturate(dot(n, view)), 4) * 0.3;
                float shadow = lerp(0.39, 1.0, sun.shadowAttenuation);
                col = lerp(col, _Sky.rgb, fres);
                col = col * (0.75 + 0.35 * saturate(dot(n, sun.direction))) * shadow + spec * sun.color * shadow;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
