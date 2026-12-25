// Towns, armies and heroes as pictures that face the camera, like the trees (Trees.shader): the light, the shadows and the earth under
// their feet are painted in. Here they get their owner's colour, the shadow of the passing clouds and the haze. Scripts/Towns.cs
// makes the mesh.
Shader "Map/Towns"
{
    Properties
    {
        [NoScaleOffset] _Towns ("Towns, armies and heroes, seen from the game camera", 2D) = "white" {}
        [NoScaleOffset] _OwnerParts ("What takes the owner's colour", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "IgnoreProjector"="True" }

        Pass
        {
            Name "Towns"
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

            TEXTURE2D(_Towns); SAMPLER(sampler_Towns);
            TEXTURE2D(_OwnerParts); SAMPLER(sampler_OwnerParts);
            CBUFFER_START(UnityPerMaterial)
                float4 _Towns_TexelSize;
            CBUFFER_END

            struct Attributes
            {
                float3 foot : POSITION;
                half4 owner : COLOR;
                float2 uv : TEXCOORD0;
                float3 corner : TEXCOORD1;   // right and up from the foot; 1 for soldiers
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 light : TEXCOORD1;     // the cloud's shadow, the haze, soldiers, how much is shown
                half4 dye : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(v.foot);
                // In front of the hills around it: a town is never hidden.
                float3 p = foot + UNITY_MATRIX_V[0].xyz * v.corner.x + UNITY_MATRIX_V[1].xyz * v.corner.y + UNITY_MATRIX_V[2].xyz * 4.0;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                half cover = half(SAMPLE_TEXTURE2D_LOD(_MapNoise, sampler_MapNoise, MapCloudUV(foot, half3(_MainLightPosition.xyz)), 1).a);
                o.light = half4(MapCloudTransmittance(cover) * 1.12h, MapMist(foot) * 0.44h, v.corner.z, smoothstep(0.35h, 1.0h, half(_MapSettled)));
                half grey = dot(v.owner.rgb, half3(0.30h, 0.59h, 0.11h));
                o.dye = half4(lerp(grey.xxx, v.owner.rgb, 0.95h) * 1.35h, 1);   // cloth in the sun, not plastic
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = half4(SAMPLE_TEXTURE2D_BIAS(_Towns, sampler_Towns, i.uv, -0.6));
                half own = half(SAMPLE_TEXTURE2D_BIAS(_OwnerParts, sampler_OwnerParts, i.uv, -0.6).r);
                c.rgb *= lerp(half3(1, 1, 1), i.dye.rgb, own);
                // From far away a whole company takes its owner's colour: one man is a few points then.
                float2 across = fwidth(i.uv) * _Towns_TexelSize.zw;
                half far = half(saturate((max(across.x, across.y) - 1.6) / 2.2)) * 0.55h * i.light.z;
                c.rgb = lerp(c.rgb, dot(c.rgb, half3(0.30h, 0.59h, 0.11h)) * i.dye.rgb * 1.5h, far);
                return half4(lerp(c.rgb * i.light.x, half3(0.44h, 0.63h, 0.90h), i.light.y), c.a * i.light.w);
            }
            ENDHLSL
        }
    }
}
