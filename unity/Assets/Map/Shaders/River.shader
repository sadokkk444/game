// Test shader for the river (URP): turquoise water (the asset sheet's #1FA6AB), deeper in the middle,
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float across = abs(i.uv.x - 0.5) * 2;                       // 0 in the middle, 1 at the banks
                float t = _Time.y * 0.6;
                float2 q = float2(i.uv.x * 3, i.uv.y * 18 - t);
                float ripple = noise(q) * 0.6 + noise(q * 2.3 + 7) * 0.4;

                half3 col = lerp(_Deep.rgb, _Shallow.rgb, smoothstep(0.1, 0.9, across));
                col += smoothstep(0.62, 0.8, ripple) * 0.12;                // light streaks on the current
                col = lerp(col, _Edge.rgb, smoothstep(0.72, 0.95, across + (ripple - 0.5) * 0.2) * 0.7);

                float3 n = normalize(float3((ripple - 0.5) * 0.5, 1, (noise(q + 3) - 0.5) * 0.5));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 h = normalize(sun.direction + view);
                float spec = pow(saturate(dot(n, h)), 120) * 0.6;
                float fres = pow(1 - saturate(dot(n, view)), 4) * 0.3;
                float shadow = lerp(0.6, 1.0, sun.shadowAttenuation);
                col = lerp(col, _Sky.rgb, fres);
                col = col * (0.75 + 0.35 * saturate(dot(n, sun.direction))) * shadow + spec * sun.color * shadow;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
