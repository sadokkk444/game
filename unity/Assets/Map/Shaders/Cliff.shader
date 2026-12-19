// Test shader for the coast cliffs (URP): layered rock with cracks, a lighter top edge,
// and a dark wet band at the water line. Colours from the asset sheet (cliff #6E6B66, rock #8B6F4E).
Shader "Map/Cliff"
{
    Properties
    {
        _Stone ("Stone", Color) = (0.60, 0.48, 0.34, 1)
        _Tan ("Tan", Color) = (0.80, 0.68, 0.50, 1)
        _Wet ("Wet", Color) = (0.16, 0.17, 0.18, 1)
        _Sea ("Sea level", Float) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Cliff"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Stone, _Tan, _Wet;
                float _Sea;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            // A random number for a lattice point, in whole-number arithmetic so that hash21(i + 1) from one cell and
            // hash21(i) from the next are the same number to the last bit: no seams on the lattice lines (#138, see Water).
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
                // f from i itself, kept in 0..1: the compiler may work p out twice with different rounding, and
                // floor(p) and frac(p) of two such values put a seam on every lattice line (#138).
                float2 i = floor(p), f = saturate(p - i);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float3 n = normalize(i.normalWS);
                // Position along the wall: the horizontal direction plus height.
                float along = p.x * 0.7 + p.z * 0.7 + p.x * p.z * 0.05;
                float strata = noise(float2(along * 3.0, p.y * 38.0 + noise(float2(along * 6.0, 0)) * 2.0));
                float cracks = smoothstep(0.78, 0.95, noise(float2(along * 28.0, p.y * 4.0)));
                float blocks = noise(float2(along * 10.0, p.y * 14.0));

                half3 col = lerp(_Stone.rgb, _Tan.rgb, smoothstep(0.3, 0.8, strata) * 0.8);
                col *= 0.8 + 0.35 * blocks;
                col *= 1 - cracks * 0.55;
                float columns = noise(float2(along * 55.0, p.y * 2.5));                     // rock columns, like the reference cliffs
                col *= 0.72 + 0.45 * smoothstep(0.2, 0.8, columns);
                float top = smoothstep(0.0, 0.05, p.y - (_Sea + 0.12));                   // lighter, sunlit upper rock
                col = lerp(col, col * 1.15, top);
                float wet = 1 - smoothstep(0.0, 0.02, p.y - _Sea);                       // the dark wet band
                col = lerp(col, _Wet.rgb, wet * 0.85);

                // Bumps: tilt the normal with the strata and blocks so the light catches ledges.
                float3 up = float3(0, 1, 0);
                n = normalize(n + up * (strata - 0.5) * 0.9 + cross(n, up) * (blocks - 0.5) * 0.6);

                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float lam = saturate(dot(n, sun.direction) * 0.8 + 0.2);
                float3 light = sun.color * lam * lerp(0.5, 1.0, sun.shadowAttenuation) + SampleSH(n) * 1.25 + 0.12;
                return half4(col * light, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
