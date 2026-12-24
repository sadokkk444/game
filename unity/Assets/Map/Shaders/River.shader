// Wave lips travel downstream along the river ribbon. The terrain cuts the water's true edge.
Shader "Map/River"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.122, 0.431, 0.478, 1)
        _Deep ("Deep", Color) = (0.059, 0.286, 0.412, 1)
        _Edge ("Edge", Color) = (0.80, 0.93, 0.90, 1)
        _Sky ("Sky", Color) = (0.70, 0.85, 0.95, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }

        HLSLINCLUDE
        // URP 17.3 checks LOW first. Cap soft shadow filtering at four comparisons
        // on water, including the dynamically selected _SHADOWS_SOFT variant.
        #if defined(_SHADOWS_SOFT) || defined(_SHADOWS_SOFT_MEDIUM) || defined(_SHADOWS_SOFT_HIGH)
            #define _SHADOWS_SOFT_LOW 1
        #endif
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

            TEXTURE2D(_MapWaves); SAMPLER(sampler_MapWaves);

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
                // UV.y is distance along the channel. The cross-current layer
                // stays in world space so bends don't stretch both wave trains.
                float t = _Time.y;
                float2 flowUV = float2(i.uv.x * 0.059, i.uv.y * 0.38 + frac(-t * 0.046));
                float2 crossUV = float2(0.36 * p.x - 0.24 * p.z, 0.36 * p.z + 0.24 * p.x)
                               + frac(t * float2(-0.011, 0.022));
                // At map scale the channel is only a few pixels across.
                half farView = half(unity_OrthoParams.w * smoothstep(3.0, 5.8, unity_OrthoParams.y));
                half detail = 1.0h - 0.65h * farView;
                half4 w = half4(SAMPLE_TEXTURE2D_BIAS(_MapWaves, sampler_MapWaves, flowUV, 0.65h * farView));
                half4 v = half4(SAMPLE_TEXTURE2D_BIAS(_MapWaves, sampler_MapWaves, crossUV, 0.65h * farView));
                half height = w.a - 0.5h + 0.68h * (v.a - 0.5h);
                half face = w.g - 0.5h + 0.64h * (v.g - 0.5h) + 0.32h * (w.r - v.r);

                half across = half(abs(i.uv.x * 2.0 - 1.0));
                half bar = 1.0h - smoothstep(0.0h, 0.043h, depth + 0.016h * height);
                half shallows = saturate(0.72h * bar + 0.38h * across * across + 0.19h * height);
                // Blue-green light scattered by snowmelt, strongest in the deep channel.
                half3 col = lerp(_Deep.rgb, _Shallow.rgb, shallows);
                col += half3(0.005h, 0.058h, 0.053h) * (1.0h - 0.26h * shallows);
                col *= max(0.5h, 1.0h + detail * (0.55h * face + 0.62h * height));
                half crest = w.b * saturate(0.43h + 1.7h * (v.a - 0.5h))
                           + v.b * saturate(0.30h + 1.45h * (w.a - 0.5h));
                half glint = saturate(crest + 0.45h * face - 0.23h);
                col += _Sky.rgb * detail * (0.12h * crest + 0.42h * glint * glint);

                half lace = saturate(w.b + v.b + 0.65h * face + 0.35h * abs(w.r - v.r));
                half bank = 1.0h - smoothstep(0.001h, 0.015h, depth + 0.009h * height);
                half rapids = bar * crest * 0.58h;
                col = lerp(col, _Edge.rgb, saturate(bank * 0.045h + detail * (bank * 0.32h * lace + rapids)));

                #if defined(_MAP_LIGHT)
                    half direct = MapShade(MapGroundUV(p.xz)).r;
                #else
                    half direct = MapSunVisibility(p);
                #endif
                return half4(col * lerp(0.48h, 1.0h, direct), 1);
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
