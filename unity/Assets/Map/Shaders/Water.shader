// The coast-distance field supplies the shelf and the shore-parallel surf.
Shader "Map/Water"
{
    Properties
    {
        _CoastDistance ("Coast distance (0 = shore, 1 = far)", 2D) = "white" {}
        _MapRect ("Map rect: x min, z min, width, depth", Vector) = (-16, -10, 32, 20)
        _MaxDistance ("Distance at 1 in the texture", Float) = 3
        _Deep ("Deep", Color) = (0.051, 0.196, 0.353, 1)
        _Mid ("Mid", Color) = (0.059, 0.286, 0.412, 1)
        _Shallow ("Shallow", Color) = (0.122, 0.431, 0.478, 1)
        _Foam ("Foam", Color) = (0.922, 0.961, 0.973, 1)
        _Sky ("Sky reflection", Color) = (0.62, 0.78, 0.92, 1)
        _WaveScale ("Wave scale", Float) = 2.2
        _WaveStrength ("Wave strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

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
            float4 _MapRect;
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

            TEXTURE2D(_MapWaves); SAMPLER(sampler_MapWaves);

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

            // Rounded profile and signed light from the upper left, rotated
            // into each layer's coordinates. Both vanish at the cell boundary.
            half2 CloudPuff(float2 uv, half2 lightDir)
            {
                half2 local = half2(frac(uv) - 0.5);
                half dome = saturate(1.0h - 4.0h * dot(local, local));
                return half2(dome * dome * (2.0h - dome), dome * dot(local, lightDir));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS;
                float2 p = positionWS.xz;
                float t = _Time.y;
                float2 coastUV = (p - _MapRect.xy) / _MapRect.zw;
                half coast = half(SAMPLE_TEXTURE2D(_CoastDistance, sampler_CoastDistance, saturate(coastUV)).r);
                half d = half(_MaxDistance) * (any(coastUV < 0.0) || any(coastUV > 1.0) ? 1.0h : coast);

                // Bend the longer wave train slightly across the board. Keep UVs
                // continuous so the sampler can filter the baked lips at every zoom.
                float scale = _WaveScale / 2.2;
                float2 swell = float2(p.x * 0.98 + p.y * (0.20 + 0.011 * p.x),
                                      p.y * 0.98 - p.x * (0.20 + 0.009 * p.x));
                float2 chop = float2(0.87 * p.x - 0.49 * p.y, 0.87 * p.y + 0.49 * p.x);
                float2 swellUV = swell * (0.19 * scale) + frac(t * float2(0.004, -0.008));
                float2 chopUV = chop * (0.32 * scale) + frac(t * float2(-0.009, 0.012));
                half4 w = half4(SAMPLE_TEXTURE2D(_MapWaves, sampler_MapWaves, swellUV));
                half4 v = half4(SAMPLE_TEXTURE2D(_MapWaves, sampler_MapWaves, chopUV));

                // RG slopes, B broken lips, A height. Light each lip with the
                // other wave train so bright patches form and dissolve as they pass.
                half height = (w.a - 0.5h) + 0.68h * (v.a - 0.5h);
                half crossSlope = w.r - v.r;
                half face = (w.g - 0.5h) + 0.64h * (v.g - 0.5h) + 0.32h * crossSlope;
                half crest = w.b * saturate(0.43h + 1.7h * (v.a - 0.5h))
                           + v.b * saturate(0.30h + 1.45h * (w.a - 0.5h));
                half glint = saturate(crest + 0.45h * face - 0.23h);
                half strength = _WaveStrength / 0.35h;
                half depth = d * (1.0h + 0.8h * height);
                half3 col = lerp(_Shallow.rgb, _Mid.rgb, smoothstep(0.015h, 0.15h, depth));
                col = lerp(col, _Deep.rgb, smoothstep(0.08h, 0.42h, depth));
                col *= max(0.44h, 1.0h + strength * (0.67h * face + 0.79h * height));
                // Share the drifting cloud field with the distant glints. Keep
                // the wave faces, surf and close-up highlights at full strength.
                half farView = half(unity_OrthoParams.w * smoothstep(4.0, 5.8, unity_OrthoParams.y));
                half4 skyNoise = 0.0h;
                half sparkle = 1.0h;
                UNITY_BRANCH if (farView > 0.0h)
                {
                    float2 cloudUV = p * float2(0.19, 0.15) + frac(t * float2(-0.0021, 0.0009));
                    // The 256px tile spans at least 310 screen pixels on both axes.
                    skyNoise = half4(SAMPLE_TEXTURE2D_LOD(_MapNoise, sampler_MapNoise, cloudUV, 0));
                    half patchLight = smoothstep(0.25h, 0.49h, lerp(skyNoise.a, skyNoise.r, 0.26h));
                    sparkle -= (0.915h * farView) * (1.0h - patchLight);
                }
                col += strength * sparkle * (_Sky.rgb * (0.135h * crest)
                     + half3(0.69h, 0.78h, 0.84h) * (glint * glint));

                #if defined(_MAP_LIGHT)
                    half direct = MapShade(MapGroundUV(p)).r;
                #else
                    half direct = MapSunVisibility(positionWS);
                #endif
                direct = lerp(direct, 1.0h, smoothstep(0.10h, 0.64h, d));
                col *= lerp(0.57h, 1.0h, direct);

                // World-space footprint along the foreshortened camera axis.
                half pixelZ = half(abs(ddy(p.y)));
                half lace = saturate(w.b + v.b + 0.65h * face + 0.35h * abs(crossSlope));
                half web = saturate(1.0h - 5.0h * abs(face - 0.58h * height));
                // Measure before wrapping the phase so the seam cannot widen the surf.
                half front = 7.3h * d + 0.49h * height + 0.15h * crossSlope;
                half footprint = fwidth(front);
                half foam = 0.0h;
                UNITY_BRANCH if (d < 0.37h)
                {
                    half reach = d + 0.085h * height + 0.034h * crossSlope;
                    foam = (1.0h - smoothstep(0.018h, 0.081h, reach))
                         * saturate(0.09h + 1.95h * lace + 0.8h * web + 0.66h * height);
                    foam += (1.0h - smoothstep(0.025h, 0.165h, d)) * web * saturate(1.4h * lace + 0.15h);

                    // Positive time sends each broken front towards smaller distances.
                    half phase = half(frac(float(front) + frac(t * 0.24)));
                    half width = max(0.092h + max(0.048h, pixelZ * 5.0h), min(0.34h, footprint));
                    half breaker = 1.0h - smoothstep(0.01h, width, abs(phase - 0.5h));
                    foam += breaker * smoothstep(0.005h, 0.27h, lace)
                          * (1.0h - smoothstep(0.035h, 0.37h, d)) * 0.85h;
                }

                col = lerp(col, _Foam.rgb * lerp(0.65h, 1.0h, direct), saturate(foam));

                col = lerp(col, half3(0.33h, 0.59h, 0.92h), MapMist(positionWS) * 0.29h);
                float2 edgeUV = (p - float2(1.3, 0.50)) / float2(10.67, 7.72);
                half frame = half(smoothstep(1.02, 2.01, dot(edgeUV, edgeUV)));
                half cover = farView * smoothstep(0.125h, 0.44h, frame) * smoothstep(0.84h, 2.04h, d);
                UNITY_BRANCH if (cover > 0.001h)
                {
                    // Correct the 51-degree foreshortening before rounding the clouds.
                    half4 n = skyNoise - 0.5h;
                    float2 uv = (p - float2(1.3, 0.50)) * float2(1.0, 0.77715)
                              + t * float2(-0.011, 0.006) + float2(0.103h * n.gr + 0.035h * n.b);
                    half2 bank = CloudPuff(float2(0.72 * uv.x + 0.31 * uv.y, 0.72 * uv.y - 0.31 * uv.x),
                                           half2(-0.37h, 0.93h));
                    half2 puff = CloudPuff(1.33 * uv, half2(-0.707h, 0.707h));
                    half2 tuft = CloudPuff(float2(2.27 * uv.x - 1.1 * uv.y, 2.27 * uv.y + 1.1 * uv.x),
                                           half2(-0.945h, 0.328h));
                    half2 wisp = CloudPuff(float2(4.89 * uv.x + 2.2 * uv.y, 4.89 * uv.y - 2.2 * uv.x),
                                           half2(-0.35h, 0.94h));
                    half2 shape = bank * half2(0.33h, 1.44h) + puff * half2(0.21h, 1.16h)
                                + tuft * half2(0.135h, 0.90h) + wisp * half2(0.086h, 0.61h);
                    half mass = frame + dot(n, half4(0.18h, 0.12h, 0.118h, 0.42h)) + shape.x - 0.22h;
                    half light = 0.213h + shape.y + 0.34h * (mass - 0.55h) + 0.72h * shape.x
                               + 0.24h * n.b + 0.125h * n.r;
                    half3 vapor = lerp(half3(0.172h, 0.244h, 0.375h), half3(1.0h, 0.984h, 0.955h),
                                       smoothstep(0.06h, 0.935h, light));
                    half opacity = 0.78h * smoothstep(0.435h, 0.575h, mass)
                                 + 0.22h * smoothstep(0.255h, 0.55h, mass);
                    col = lerp(col, vapor, cover * opacity);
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
