// The land (URP): the painted ground, its fine relief from a normal map, and close-up detail by what the ground is
// made of (ground-kinds.jpg: red rock, green plants, blue snow).
Shader "Map/Ground"
{
    Properties
    {
        _Ground ("Painted ground", 2D) = "white" {}
        _Relief ("Normal map, in the world's axes", 2D) = "white" {}
        _Kinds ("Rock, plants, snow", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Ground"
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

            TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_Kinds); SAMPLER(sampler_Kinds);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 uv = float2((i.p.x * 40 + 480) / 960, (i.p.z * 40 + 270) / 540);
                half3 col = SAMPLE_TEXTURE2D(_Ground, sampler_Ground, uv).rgb;
                float3 n = normalize(SAMPLE_TEXTURE2D(_Relief, sampler_Relief, uv).xyz * 2 - 1);
                half3 k = SAMPLE_TEXTURE2D(_Kinds, sampler_Kinds, uv).rgb;

                // Detail finer than the painted ground; it fades out where a pixel covers more than the detail's size.
                float px = length(fwidth(i.p));
                float near = 1 - smoothstep(0.006, 0.02, px);
                float rock = crease(i.p * float3(26, 34, 26)), grain = fbm3(i.p * 60), blades = noise3(i.p * float3(170, 60, 170));
                float h = rock * 0.007 * k.r + grain * 0.0022 * (1 - k.b) + blades * 0.0012 * k.g + fbm3(i.p * 14) * 0.006 * k.b;
                n = bump(n, i.p, h * near);
                half3 d = col * lerp(0.62, 1.28, rock) * k.r + col * lerp(0.70, 1.30, blades * 0.6 + grain * 0.4) * k.g + col * k.b;
                col = lerp(col, d + col * lerp(0.86, 1.14, grain) * saturate(1 - k.r - k.g - k.b), near);

                half3 light = mapLight(n, i.p, 0.05 + 0.25 * k.b);
                return half4(col * light, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
