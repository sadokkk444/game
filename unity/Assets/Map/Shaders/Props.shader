// Trees and rocks (URP): vertex colours; colour alpha says what it is: 1 leaves and needles, 0 rock (between: trunks).
Shader "Map/Props"
{
    Properties
    {
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Props"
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float4 color : COLOR; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.p = TransformObjectToWorld(v.positionOS.xyz);
                // The alpha flag pins trunks, snow and stone. A smooth travelling gust
                // moves neighbouring crowns together by at most a few millimetres.
                float phase = dot(o.p.xz, float2(1.8, 1.1)) - _Time.y * 1.65;
                float gust = sin(phase + o.p.y * 4.0) * saturate(v.color.a * 2.0 - 1.0);
                o.p.xz += float2(0.0032, 0.0013) * gust;
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.n); half3 col = i.color.rgb;
                float leaf = smoothstep(0.75, 1, i.color.a), rock = 1 - smoothstep(0, 0.25, i.color.a);
                float near = (1 - smoothstep(0.004, 0.014, length(fwidth(i.p)))) * (1 - unity_OrthoParams.w * smoothstep(3.0, 4.5, unity_OrthoParams.y));
                // The overview already resolves the painted relief. Skip subpixel procedural noise.
                if (unity_OrthoParams.w == 0 || unity_OrthoParams.y < 4.5)
                {
                    float tufts = noise3(i.p * 210) * 0.6 + noise3(i.p * 430) * 0.4;
                    float crack = crease(i.p * float3(30, 22, 30)), grain = fbm3(i.p * 80);
                    col *= lerp(1, lerp(0.60, 1.75, tufts), leaf * near);
                    col *= lerp(1, lerp(0.60, 1.16, smoothstep(0.02, 0.35, crack)) * lerp(0.78, 1.22, grain), rock * near);
                    n = bump(n, i.p, near * (leaf * tufts * 0.006 + rock * (crack * 0.006 + grain * 0.002)));
                }
                // A little light through the needles separates the crowns from the forest floor.
                float crown = smoothstep(-0.28, 0.95, n.y);
                col *= lerp(half3(0.63, 0.82, 1.02), half3(1.52, 1.27, 0.89), crown) * leaf + (1 - leaf);
                Light sun = GetMainLight();
                float rim = pow(1 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.p))), 3);
                half3 lit = col * mapLight(n, i.p, 0.24 * leaf);
                lit += half3(0.18, 0.17, 0.036) * leaf * rim * saturate(dot(n, sun.direction) + 0.1);
                lit += half3(0.023, 0.035, 0.034) * rock * saturate(1 - n.y);
                return half4(mapAir(lit, i.p), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
