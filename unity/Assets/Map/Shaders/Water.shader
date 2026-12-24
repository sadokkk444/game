// The coast-distance field supplies the shelf and the shore-parallel surf.
Shader "Map/Water"
{
    Properties
    {
        _CoastDistance ("Coast distance (0 = shore, 1 = far)", 2D) = "white" {}
        _MapRect ("Map rect: x min, z min, width, depth", Vector) = (-16, -10, 32, 20)
        _MaxDistance ("Distance at 1 in the texture", Float) = 3
        _Deep ("Deep", Color) = (0.075, 0.257, 0.405, 1)
        _Mid ("Mid", Color) = (0.067, 0.397, 0.544, 1)
        _Shallow ("Shallow", Color) = (0.104, 0.651, 0.626, 1)
        _Foam ("Foam", Color) = (0.86, 0.94, 0.91, 1)
        _Sky ("Sky reflection", Color) = (0.62, 0.78, 0.92, 1)
        _WaveScale ("Wave scale", Float) = 2.2
        _WaveStrength ("Wave strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "MapNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MapRect;
            float4 _Wakes[6];
            float _MaxDistance;
            half4 _Deep, _Mid, _Shallow, _Foam, _Sky;
            float _WaveScale;
            half _WaveStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _MAP_LIGHT
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            TEXTURE2D(_CoastDistance); SAMPLER(sampler_CoastDistance);

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS;
                float2 p = positionWS.xz;
                float t = _Time.y;
                float2 coastUV = (p - _MapRect.xy) / _MapRect.zw;
                half coast = half(SAMPLE_TEXTURE2D(_CoastDistance, sampler_CoastDistance, saturate(coastUV)).r);
                half d = half(_MaxDistance) * (any(coastUV < 0.0) || any(coastUV > 1.0) ? 1.0h : coast);

                float2 swellUV = p * (_WaveScale * float2(0.038, 0.055)) + t * float2(0.007, -0.004);
                float2 acrossWind = float2(p.x + 0.24 * p.y, p.y - 0.33 * p.x);
                float2 windUV = acrossWind * (_WaveScale * float2(0.083, 0.21)) - t * float2(0.017, 0.013);
                half2 swell = MapNoise(swellUV).rg - 0.5h;
                half3 wind = MapNoise(windUV).rgb;
                half2 shade = MapShade(MapGroundUV(p));

                half depth = d * (1.0h + 0.34h * swell.x);
                half3 col = lerp(_Shallow.rgb, _Mid.rgb, smoothstep(0.025h, 0.48h, depth));
                col = lerp(col, _Deep.rgb, smoothstep(0.25h, 1.65h, depth));
                col *= 0.97h + 0.34h * swell.x + 0.08h * swell.y;
                col *= lerp(0.67h, 1.0h, smoothstep(0.004h, 0.095h, d));

                half3 n = normalize(half3(swell.y * _WaveStrength * 0.34h, 1.0h, swell.x * _WaveStrength * 0.51h));
                half3 view = half3(GetWorldSpaceNormalizeViewDir(positionWS));
                half grazing = 1.0h - saturate(dot(n, view));
                half reflection = grazing * grazing;
                col = lerp(col, _Sky.rgb, reflection * reflection * (0.16h + 0.14h * shade.g));

                // The phase sets a narrow crest width. Fine grain breaks each crest into short glints.
                float phase = acrossWind.y * 5.6 - t * 0.29 + float(wind.r) * 0.26;
                float footprint = fwidth(phase);
                float profile = 1.0 - smoothstep(0.012, 0.042 + min(0.09, 0.5 * footprint),
                                                  abs(frac(phase) - 0.5));
                half glint = half(profile * (1.0 - smoothstep(0.065, 0.27, footprint)));
                glint *= smoothstep(0.78h, 0.96h, wind.b) * smoothstep(0.55h, 0.77h, wind.r);
                glint *= smoothstep(0.85h, 1.75h, d);
                col += half3(0.025h, 0.052h, 0.068h) * glint;

                #if defined(_MAP_LIGHT)
                    half direct = shade.r;
                #else
                    half direct = MapSunVisibility(positionWS);
                #endif
                direct = lerp(direct, 1.0h, smoothstep(0.10h, 0.64h, d));
                half shadow = lerp(0.57h, 1.0h, direct);
                col *= shadow;

                // Two soft contours, tied to the actual coast rather than the wave texture.
                half reach = d + (wind.r - 0.5h) * 0.046h + swell.y * 0.026h;
                half wash = 1.0h - smoothstep(0.010h, 0.058h, reach);
                half breaker = 1.0h - smoothstep(0.006h, 0.027h, abs(reach - 0.103h));
                half foam = wash * lerp(0.48h, 0.91h, wind.g) + breaker * smoothstep(0.30h, 0.64h, wind.r) * 0.57h;
                col = lerp(col, _Foam.rgb * lerp(0.59h, 1.0h, direct), saturate(foam));

                #if !defined(_MAP_LIGHT)
                    [unroll] for (int ship = 0; ship < 6; ++ship)
                    {
                        float4 route = _Wakes[ship];
                        float2 delta = p - route.xy;
                        if (dot(delta, delta) > 1.3 || dot(route.zw, route.zw) < 0.01) continue;
                        float aft = 0.345 - dot(delta, route.zw);
                        float side = abs(dot(delta, float2(-route.w, route.z)));
                        float edge = side - 0.235 * aft - 0.028 - (float(wind.b) - 0.5) * (0.055 + aft * 0.13);
                        float wake = (1.0 - smoothstep(0.006, 0.037 + 0.073 * max(0.0, aft), abs(edge)))
                                   * smoothstep(-0.06, 0.13, aft) * (1.0 - smoothstep(0.32, 1.03, aft));
                        col = lerp(col, _Foam.rgb, half(wake) * smoothstep(0.14h, 0.73h, wind.b));
                    }
                #endif

                col = lerp(col, half3(0.33h, 0.59h, 0.92h), MapMist(positionWS) * 0.29h);
                float2 edgeUV = (p - float2(1.3, 0.50)) / float2(10.67, 7.72);
                half frame = half(smoothstep(1.02, 2.01, dot(edgeUV, edgeUV)));
                half cover = frame * half(unity_OrthoParams.w * smoothstep(4.0, 5.8, unity_OrthoParams.y));
                if (cover > 0.001h)
                {
                    float2 cloudUV = p * float2(0.125, 0.17) + t * float2(0.0019, -0.00085);
                    // The fixed mip keeps the thin veil smooth across the corner mask.
                    half cloud = half(SAMPLE_TEXTURE2D_LOD(_MapNoise, sampler_MapNoise, cloudUV, 1).a);
                    cover *= smoothstep(0.84h, 2.04h, d);
                    half veil = smoothstep(0.29h, 0.84h, cloud + cover * 0.13h);
                    half sunshine = smoothstep(0.31h, 0.77h, cloud);
                    half3 vapor = lerp(half3(0.60h, 0.73h, 0.90h), half3(0.97h, 0.97h, 0.95h), sunshine);
                    col = lerp(col, vapor, cover * veil * veil * 0.86h);
                }
                return half4(col, 1);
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
