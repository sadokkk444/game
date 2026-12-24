// A moving turquoise ribbon. The terrain cuts the water's true edge.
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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "MapNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Shallow, _Deep, _Edge, _Sky;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "River"
            Tags { "LightMode"="UniversalForward" }
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _MAP_LIGHT
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            TEXTURE2D(_StrategyMapTerrain); SAMPLER(sampler_StrategyMapTerrain);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                // The riverbed still uses the wider picking-grid mapping.
                float2 terrainUV = p.xz / float2(25.0, 14.5) + 0.5;
                float bed = SAMPLE_TEXTURE2D(_StrategyMapTerrain, sampler_StrategyMapTerrain, terrainUV).r;
                half depth = half(p.y - bed);
                half2 shade = MapShade(MapGroundUV(p.xz));
                float2 flowUV = float2(i.uv.y * 0.32 - _Time.y * 0.15, i.uv.x * 0.42);
                half3 flow = MapNoise(flowUV).rgb;
                half rapidReach = MapNoise(p.xz * 0.13 + float2(0.37, 0.82)).r;

                half across = half(abs(i.uv.x * 2.0 - 1.0));
                half sandbar = 1.0h - smoothstep(0.0h, 0.046h, depth + 0.014h * (flow.r - 0.5h));
                half shallows = saturate(0.65h * sandbar + 0.48h * across + (flow.r - 0.5h) * 0.20h);
                half3 col = lerp(_Deep.rgb * half3(0.56h, 0.64h, 0.93h), _Shallow.rgb * 1.34h, shallows);
                col *= 0.77h + 0.46h * flow.r;

                half streak = (1.0h - smoothstep(0.018h, 0.10h, abs(flow.g - 0.55h))) * smoothstep(0.42h, 0.77h, flow.r);
                col += half3(0.13h, 0.34h, 0.38h) * streak;
                half ripple = flow.r * 0.74h + flow.b * 0.26h;
                half rapids = smoothstep(0.63h, 0.81h, ripple) * smoothstep(0.44h, 0.71h, rapidReach);
                half bank = (1.0h - smoothstep(0.001h, 0.013h, depth)) * (0.04h + 0.23h * flow.g);
                col = lerp(col, _Edge.rgb, saturate(bank + rapids * 0.63h));

                half3 n = normalize(half3((flow.r - 0.5h) * 0.45h, 1.0h, (flow.g - 0.5h) * 0.41h));
                half3 view = half3(GetWorldSpaceNormalizeViewDir(p));
                half fres = 1.0h - saturate(dot(n, view));
                half reflection = fres * fres;
                col = lerp(col, _Sky.rgb, reflection * reflection * (0.13h + 0.17h * shade.g));

                Light sun = GetMainLight();
                #if defined(_MAP_LIGHT)
                    half direct = shade.r;
                #else
                    half direct = MapSunVisibility(p);
                    half3 sunView = normalize(sun.direction + view);
                    half glint = smoothstep(0.974h, 0.998h, dot(n, sunView));
                    col += sun.color * glint * glint * 0.29h;
                #endif
                half sunlit = 0.78h + 0.29h * saturate(dot(n, sun.direction));
                return half4(col * (sunlit * lerp(0.42h, 1.0h, direct)), 1);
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
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapStaticDepthVertex
            #pragma fragment MapDepthFragment
            ENDHLSL
        }
    }
}
