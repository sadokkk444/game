// The small map of a player's own lands (Scripts/SmallMap.cs): the picture of the island cut out along their lands, their colour on the edge,
// and the land the camera looks at lit up.
Shader "Map/Small"
{
    Properties
    {
        [NoScaleOffset] _Photo ("The island from far away", 2D) = "black" {}
        [NoScaleOffset] _Mask ("The player's lands (red) and the one looked at (green), softened", 2D) = "black" {}
        _Area ("The part of the mask that the picture shows", Vector) = (0, 0, 1, 1)
        _Owner ("The player's colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Small"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Photo); SAMPLER(sampler_Photo);
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                float4 _Area;
                half4 _Owner;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = float4(v.uv * 2.0 - 1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                    o.positionCS.y = -o.positionCS.y;
                #endif
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 c = half3(SAMPLE_TEXTURE2D(_Photo, sampler_Photo, i.uv).rgb);
                half2 mask = half2(SAMPLE_TEXTURE2D(_Mask, sampler_Mask, _Area.xy + i.uv * _Area.zw).rg);
                // From far away the ground is dark on a dark panel: a little more light.
                c = saturate(c * 1.25h + 0.01h);
                c = lerp(c, half3(1.0h, 0.84h, 0.46h), smoothstep(0.35h, 0.65h, mask.g) * 0.30h);
                half cover = smoothstep(0.42h, 0.56h, mask.r);
                c = lerp(_Owner.rgb, c, smoothstep(0.66h, 0.82h, mask.r));
                return half4(c, cover);
            }
            ENDHLSL
        }
    }
}
