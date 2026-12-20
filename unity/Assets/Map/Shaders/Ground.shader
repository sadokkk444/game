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
            TEXTURE2D(_StrategyMapContact); SAMPLER(sampler_StrategyMapContact);
            TEXTURE2D(_StrategyMapTerrain); SAMPLER(sampler_StrategyMapTerrain);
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

                // A palette for each biome. Keep the painted tracks visible through the grass.
                float3 p = i.p;
                float3 relief = normalize(i.n);
                // Break up the projected ground on steep rock faces with world-space facets.
                float3 face = normalize(cross(ddy(p), ddx(p)));
                if (dot(face, relief) < 0) face = -face;
                relief = normalize(lerp(relief, face, 0.43 * smoothstep(0.10, 0.6, 1 - relief.y)));
                n = normalize(lerp(n, relief, 0.27 + 0.42 * k.r));
                float brush = fbm3(p * float3(4.4, 8, 7.7));
                float sunPatch = smoothstep(0.35, 0.67, brush);
                float grass = saturate(k.g * 1.2);
                half3 meadow = lerp(half3(0.48, 0.72, 1.06), half3(1.04, 1.03, 0.72), sunPatch);
                col = lerp(col, col * meadow + half3(0.002, 0.012, 0.013), grass);
                float sand = saturate(1 - dot(k, float3(1, 1, 1)));
                float dune = sin(dot(p.xz, float2(25, 42)) + 10 * brush + 3 * sin(p.z * 9));
                col *= 1 + sand * ((brush - 0.43) * 0.46 + 0.057 * dune);
                float ridge = crease(p * float3(6, 10, 6));
                float crag = saturate(k.r + 1.8 * (1 - relief.y));
                col *= 1 + crag * (smoothstep(0.06, 0.44, ridge) * 0.40 - 0.22);
                n = bump(n, p, crag * ridge * 0.035 + brush * 0.009 + dune * sand * 0.0013);

                // Detail finer than the painted ground; it fades out where a pixel covers more than the detail's size.
                float px = length(fwidth(i.p));
                float near = (1 - smoothstep(0.006, 0.02, px)) * (1 - unity_OrthoParams.w * smoothstep(3.0, 4.5, unity_OrthoParams.y));
                // The overview already resolves the painted relief. Skip subpixel procedural noise.
                if (unity_OrthoParams.w == 0 || unity_OrthoParams.y < 4.5)
                {
                    float rock = crease(i.p * float3(26, 34, 26)), grain = fbm3(i.p * 60), blades = noise3(i.p * float3(170, 60, 170));
                    float h = rock * 0.007 * k.r + grain * 0.0022 * (1 - k.b) + blades * 0.0012 * k.g + fbm3(i.p * 14) * 0.006 * k.b;
                    n = bump(n, i.p, h * near);
                    half3 d = col * lerp(0.62, 1.28, rock) * k.r + col * lerp(0.70, 1.30, blades * 0.6 + grain * 0.4) * k.g + col * k.b;
                    col = lerp(col, d + col * lerp(0.86, 1.14, grain) * saturate(1 - k.r - k.g - k.b), near);
                }
                half shade = SAMPLE_TEXTURE2D(_StrategyMapContact, sampler_StrategyMapContact, uv).r;
                // Keep detail on bright snow and give the lee side a cool sky tint.
                half3 lit = col * mapLight(n, i.p, 0.05 + 0.25 * k.b);
                float sky = saturate(0.9 * dot(n, GetMainLight().direction) + 0.14);
                half3 ice = half3(0.044, 0.135, 0.34) + lit * half3(0.22, 0.42, 0.79);
                half3 snow = lerp(ice, lit * half3(0.64, 0.77, 0.97), smoothstep(0.15, 0.74, sky));
                float drift = smoothstep(0.26, 0.78, k.b + 0.29 * (brush - 0.48));
                snow *= 0.84 + 0.28 * brush;
                lit = lerp(lit, snow, drift);
                lit += half3(0.012, 0.025, 0.052) * crag * (1 - sky);
                float cavity = SAMPLE_TEXTURE2D(_StrategyMapTerrain, sampler_StrategyMapTerrain, p.xz / float2(25, 14.5) + 0.5).g;
                lit *= 1 - cavity * half3(0.63, 0.53, 0.35);
                half scree = k.r * (1 - smoothstep(0.40, 0.68, i.p.y));
                lit *= 1 - saturate(shade + 0.26 * scree) * half3(0.74, 0.68, 0.57);
                return half4(mapAir(lit, i.p), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
