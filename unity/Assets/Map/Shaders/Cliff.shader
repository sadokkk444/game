// The mesh encodes cliff blocks: uv.x marks the gaps and uv.y varies the block tint.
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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "MapNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Pale, _Brown, _Wet;
            float _Sea;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Cliff"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _MAP_LIGHT
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = half3(TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                half3 n = normalize(i.normalWS);
                #if defined(_MAP_LIGHT)
                    float2 stoneUV = float2(dot(p.xz, float2(0.72, 0.49)), p.y * 3.4 + 0.025 * (p.z - p.x));
                    half3 stone = MapNoise(stoneUV).rgb;
                    half seam = 1.0h - smoothstep(0.035h, 0.14h, abs(stone.g - 0.5h));
                    half layers = 1.0h - 0.16h * seam * smoothstep(0.30h, 0.64h, stone.b);
                    half strata = saturate(0.20h + 0.48h * half(i.uv.y) + 0.36h * (stone.r - 0.5h));
                #else
                    float2 stoneUV = float2(dot(p.xz, float2(1.23, 0.84)), p.y * 2.6 + 0.1 * (p.z - p.x));
                    half3 stone = MapNoise(stoneUV).rgb;
                    half seams = smoothstep(0.02h, 0.18h, abs(stone.g - 0.5h));
                    half layers = lerp(0.65h, 1.10h, seams);
                    half strata = saturate(0.20h + 0.48h * half(i.uv.y) + 0.62h * (stone.r - 0.5h));
                #endif
                half3 col = lerp(_Brown.rgb, _Pale.rgb, strata);
                col *= layers * lerp(0.38h, 1.0h, half(smoothstep(0.0, 0.55, i.uv.x)));
                half moss = smoothstep(0.64h, 0.94h, n.y + 0.24h * (stone.b - 0.5h));
                col = lerp(col, half3(0.16h, 0.20h, 0.060h), moss * 0.45h);

                half foot = half(p.y - _Sea) - 0.035h * stone.b;
                half dry = smoothstep(0.0h, 0.20h, foot);
                col *= lerp(0.33h, 1.0h, dry);
                col = lerp(_Wet.rgb, col, smoothstep(-0.01h, 0.02h, foot));

                half2 shade = MapShade(MapGroundUV(p.xz));
                #if defined(_MAP_LIGHT)
                    half direct = shade.r;
                #else
                    half grain = MapNoise(stoneUV * float2(3.1, 3.8) + float2(0.26, 0.47)).b;
                    col *= lerp(0.85h, 1.13h, grain);
                    float3 face = normalize(cross(ddy(p), ddx(p)));
                    face = dot(face, float3(n)) < 0.0 ? -face : face;
                    n = normalize(n + half3(face) * 0.8h);
                    n = MapBump(n, p, seams * 0.006h + grain * 0.00267h);
                    half direct = min(MapSunVisibility(p), shade.r);
                #endif

                Light sun = GetMainLight();
                direct *= MapCloudShadow(p, sun.direction);
                half3 lit = col * MapLighting(n, sun, 0.08h, direct, shade.g);
                lit += half3(0.014h, 0.075h, 0.105h) * (1.0h - dry) * (0.58h + 0.42h * shade.g);
                return half4(MapAir(lit, p), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapStaticShadowVertex
            #pragma fragment MapDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapStaticDepthVertex
            #pragma fragment MapDepthFragment
            ENDHLSL
        }
    }
}
