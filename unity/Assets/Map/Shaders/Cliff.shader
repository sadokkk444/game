// The coast cliffs (URP): the blocks are in the mesh (uv.x: 0 in the cracks between blocks, 1 on them; uv.y: the block).
// Here: their own stone, layers, small cracks, and the dark wet foot.
Shader "Map/Cliff"
{
    Properties
    {
        _Pale ("Pale stone", Color) = (0.95, 0.76, 0.55, 1)
        _Brown ("Brown stone", Color) = (0.68, 0.50, 0.34, 1)
        _Wet ("Wet", Color) = (0.13, 0.11, 0.10, 1)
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
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MapNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Pale, _Brown, _Wet;
                float _Sea;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.uv = float2(v.uv.x, v.uv.y);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 p = i.p; float3 n = normalize(i.n);
                float3 q = p + (fbm3(p * 9) - 0.5) * 0.05;
                float layer = noise3(float3(q.x * 3, q.y * 42, q.z * 3)), cracks = crease(q * float3(15, 7, 15)), grain = fbm3(p * 55);
                half3 col = lerp(_Brown.rgb, _Pale.rgb, saturate(0.25 + 0.5 * i.uv.y + 0.5 * (layer - 0.5) + 0.5 * (fbm3(p * 5) - 0.5)));
                col *= lerp(0.55, 1.12, smoothstep(0.02, 0.30, cracks)) * lerp(0.80, 1.20, grain);
                col *= lerp(0.38, 1, smoothstep(0.0, 0.55, i.uv.x));                            // dark between the blocks
                col = lerp(col, half3(0.36, 0.38, 0.16) * lerp(0.7, 1.2, grain), smoothstep(0.62, 0.9, n.y + 0.35 * (grain - 0.5)) * 0.45);  // grass on the ledges
                float foot = p.y - _Sea - 0.035 * noise3(p * 12);
                col *= lerp(0.33, 1, smoothstep(0.0, 0.20, foot));
                col = lerp(_Wet.rgb, col, smoothstep(-0.01, 0.02, foot));
                float3 f = normalize(cross(ddy(p), ddx(p))); n = normalize(n + 1.1 * (dot(f, n) < 0 ? -f : f));   // the block's own flat faces
                n = bump(n, p, cracks * 0.012 + layer * 0.004 + grain * 0.003);
                half3 lit = col * mapLight(n, p, 0.08);
                float wet = 1 - smoothstep(0, 0.15, foot);
                lit += half3(0.014, 0.092, 0.116) * wet * (0.6 + layer);
                lit *= lerp(half3(0.72, 0.76, 0.89), half3(1.08, 1.0, 0.91), smoothstep(0.01, 0.31, foot));
                return half4(mapAir(lit, p), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
