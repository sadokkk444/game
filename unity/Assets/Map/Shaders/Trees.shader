// The trees and stones as pictures that face the camera (Scripts/PropField.cs). Their light is painted in; here they only get
// the shadow of the passing clouds, the haze and a little wind.
Shader "Map/Trees"
{
    Properties
    {
        [NoScaleOffset] _Trees ("Trees and stones, seen from the game camera", 2D) = "white" {}
        _Gain ("Brightness", Range(0.5, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "Trees"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define _MAP_LIGHT 1   // nothing here reads the shadow map
            #include "MapNoise.hlsl"

            TEXTURE2D(_Trees); SAMPLER(sampler_Trees);
            CBUFFER_START(UnityPerMaterial)
                half _Gain;
            CBUFFER_END

            struct Attributes
            {
                float3 foot : POSITION;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                float4 corner : TEXCOORD1;   // right and up from the foot, how far the picture reaches below it, sway
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 light : TEXCOORD1;     // and the haze
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(v.foot);
                // No tree where a town stands: it shrinks to nothing as the towns come in.
                float clear = SAMPLE_TEXTURE2D_LOD(_MapClear, sampler_MapClear, MapGroundUV(foot.xz), 0).r;
                v.corner.xyz *= 1.0 - saturate(_MapSettled * 1.6) * step(0.5, clear);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz, back = UNITY_MATRIX_V[2].xyz;
                float gust = sin(dot(foot.xz, float2(1.8, 1.1)) - _Time.y * 1.65) * 0.0028 * v.corner.w;
                // Pulled towards the camera, the picture looks the same but lies in front of the ground at its foot, and its top
                // is as near as the top of a standing tree.
                float high = saturate(back.y), flat = max(up.y, 0.2);
                float pull = 1.25 * v.corner.z / max(high * flat, 0.2) + max(v.corner.y, 0.0) * high / flat;
                float3 p = foot + right * (v.corner.x + gust) + up * v.corner.y + back * pull;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                half cover = half(SAMPLE_TEXTURE2D_LOD(_MapNoise, sampler_MapNoise, MapCloudUV(foot, half3(_MainLightPosition.xyz)), 1).a);
                o.light = half4(v.tint.rgb * (1.25h * _Gain * MapCloudTransmittance(cover)), MapMist(foot) * 0.44h);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 picture = half4(SAMPLE_TEXTURE2D(_Trees, sampler_Trees, i.uv));
                return half4(lerp(picture.rgb * i.light.rgb, half3(0.44h, 0.63h, 0.90h), i.light.a), picture.a);
            }
            ENDHLSL
        }
    }
}
