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
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.n); half3 col = i.color.rgb;
                float leaf = smoothstep(0.75, 1, i.color.a), rock = 1 - smoothstep(0, 0.25, i.color.a);
                float near = 1 - smoothstep(0.004, 0.014, length(fwidth(i.p)));
                float tufts = noise3(i.p * 210) * 0.6 + noise3(i.p * 430) * 0.4;
                float crack = crease(i.p * float3(30, 22, 30)), grain = fbm3(i.p * 80);
                col *= lerp(1, lerp(0.60, 1.75, tufts), leaf * near);
                col *= lerp(1, lerp(0.60, 1.16, smoothstep(0.02, 0.35, crack)) * lerp(0.78, 1.22, grain), rock * near);
                n = bump(n, i.p, near * (leaf * tufts * 0.006 + rock * (crack * 0.006 + grain * 0.002)));
                return half4(col * mapLight(n, i.p, 0.35 * leaf), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
