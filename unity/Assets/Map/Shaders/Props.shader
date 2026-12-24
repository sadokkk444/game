// Props use vertex colours. Alpha flags leaves (1), trunks (between) and stone (0).
Shader "Map/Props"
{
    Properties
    {
        _Tint ("Instance tint", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "MapNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
        CBUFFER_END

        #if defined(UNITY_INSTANCING_ENABLED)
        UNITY_INSTANCING_BUFFER_START(MapProps)
            UNITY_DEFINE_INSTANCED_PROP(half4, _Tint)
        UNITY_INSTANCING_BUFFER_END(MapProps)
        #endif

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 PropPositionWS(Attributes v)
        {
            float3 p = TransformObjectToWorld(v.positionOS.xyz);
            float phase = dot(p.xz, float2(1.8, 1.1)) + p.y * 4.0 - _Time.y * 1.65;
            float gust = sin(phase) * saturate(float(v.color.a) * 2.0 - 1.0);
            p.xz += float2(0.0032, 0.0013) * gust;
            return p;
        }

        MapDepthVaryings propShadowVertex(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            MapDepthVaryings o;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 p = PropPositionWS(v);
            float3 n = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = MapShadowPosition(p, n, MapCasterDirection(p));
            return o;
        }

        MapDepthVaryings propDepthVertex(Attributes v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            MapDepthVaryings o;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionCS = TransformWorldToHClip(PropPositionWS(v));
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Props"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAP_LIGHT
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                #if defined(_MAP_LIGHT)
                    half3 lit : TEXCOORD1;
                #else
                    half3 normalWS : TEXCOORD1;
                    half4 color : COLOR;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 CrownTint(half up, half leaf)
            {
                half crown = smoothstep(-0.28h, 0.91h, up);
                half3 foliage = lerp(half3(0.56h, 0.75h, 0.93h), half3(1.38h, 1.23h, 0.88h), crown);
                return lerp(half3(1, 1, 1), foliage, leaf);
            }

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = PropPositionWS(v);
                half3 n = half3(TransformObjectToWorldNormal(v.normalOS));
                #if defined(UNITY_INSTANCING_ENABLED)
                    half3 col = v.color.rgb * UNITY_ACCESS_INSTANCED_PROP(MapProps, _Tint).rgb;
                #else
                    half3 col = v.color.rgb * _Tint.rgb;
                #endif
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                #if defined(_MAP_LIGHT)
                    Light sun = GetMainLight();
                    half2 shade = half2(SAMPLE_TEXTURE2D_LOD(_MapShade, sampler_MapShade, MapGroundUV(p.xz), 0).rg);
                    half cover = half(SAMPLE_TEXTURE2D_LOD(_MapNoise, sampler_MapNoise, MapCloudUV(p, sun.direction), 1).a);
                    half direct = lerp(0.5h, 1.0h, shade.r) * MapCloudTransmittance(cover);
                    half leaf = smoothstep(0.75h, 1.0h, v.color.a);
                    half3 light = MapLightingWithSkyFloor(n, sun, 0.24h * leaf, direct, shade.g, half3(0.75h, 0.75h, 0.75h));
                    half crownSun = leaf * saturate(dot(n, sun.direction)) * direct;
                    o.lit = col * CrownTint(n.y, leaf) * light * (1.0h + 0.18h * crownSun);
                #else
                    o.normalWS = n;
                    o.color = half4(col, v.color.a);
                #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                #if defined(_MAP_LIGHT)
                    half3 lit = i.lit;
                #else
                    float3 p = i.positionWS;
                    half3 n = normalize(i.normalWS);
                    half leaf = smoothstep(0.75h, 1.0h, i.color.a);
                    half rock = 1.0h - smoothstep(0.0h, 0.25h, i.color.a);
                    half3 col = i.color.rgb * CrownTint(n.y, leaf);
                    float2 stoneUV = p.xz * float2(3.6, 3.2) + p.y * float2(1.5, 2.7);
                    float2 stoneDx = ddx(stoneUV);
                    float2 stoneDy = ddy(stoneUV);
                    // The texture touches stone only. Mesh normals shape the crowns.
                    if (rock > 0.01h)
                    {
                        half2 stone = half2(SAMPLE_TEXTURE2D_GRAD(_MapNoise, sampler_MapNoise, stoneUV, stoneDx, stoneDy).rb);
                        col *= 1.0h + (dot(stone, half2(0.72h, 0.28h)) - 0.5h) * rock * 0.22h;
                    }
                    Light sun = GetMainLight();
                    half sky = MapShade(MapGroundUV(p.xz)).g;
                    half direct = MapSunVisibility(p) * MapCloudShadow(p, sun.direction);
                    half3 lit = col * MapLightingWithSkyFloor(n, sun, 0.24h * leaf, direct, sky, half3(0.75h, 0.75h, 0.75h));
                    half rim = 1.0h - saturate(dot(n, half3(GetWorldSpaceNormalizeViewDir(p))));
                    lit += half3(0.10h, 0.10h, 0.023h) * (leaf * rim * rim * direct * saturate(dot(n, sun.direction) + 0.15h));
                #endif
                return half4(MapAir(lit, i.positionWS), 1);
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
            #pragma vertex propShadowVertex
            #pragma fragment MapDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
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
            #pragma vertex propDepthVertex
            #pragma fragment MapDepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
