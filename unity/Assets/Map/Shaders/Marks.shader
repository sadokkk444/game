// What the match draws on the lands (Scripts/LandMarks.cs): the borders, the owner's colour, the lands that may be chosen and the
// chosen one. It lies on the ground's own mesh, over the trees, one material per land. Data/borders.png holds how far each
// point is from the nearest border between two lands (red) and from the nearest coast (green), so every line stays sharp at any zoom.
Shader "Map/Marks"
{
    Properties
    {
        [NoScaleOffset] _Borders ("Distance to the borders and to the coast", 2D) = "white" {}
        _Owner ("The owner's colour, and how much of it", Color) = (0, 0, 0, 0)
        _Look ("Open to choose, chosen, in the background", Vector) = (0, 0, 0, 0)
        _Snow ("Under snow", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "IgnoreProjector"="True" }

        Pass
        {
            Name "Marks"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define FARTHEST 0.5   // MapBake.BorderMax: the distance that white stands for

            TEXTURE2D(_Borders); SAMPLER(sampler_Borders);
            CBUFFER_START(UnityPerMaterial)
                half4 _Owner;
                half4 _Look;
                half _Snow;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 at : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.at = p.xz;
                return o;
            }

            half4 Over(half4 under, half3 colour, half cover)
            {
                return half4(colour * cover + under.rgb * (1.0h - cover), cover + under.a * (1.0h - cover));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 far = SAMPLE_TEXTURE2D(_Borders, sampler_Borders, i.at / float2(24.0, 13.5) + 0.5).rg * FARTHEST;
                float edge = min(far.x, far.y);
                float pixel = abs(ddx(i.at.x)) + abs(ddy(i.at.x));
                half near = half(1.0 - smoothstep(0.0, 0.30, edge));
                near *= near;

                // Over bright snow a thin red looks pink: the snow gets darker first, then more of the owner's colour.
                half4 c = half4(0, 0, 0, 1) * (_Owner.a * _Snow * 0.40h);
                c = Over(c, _Owner.rgb, _Owner.a * lerp(0.30h, 0.40h, _Snow) + lerp(0.50h, 0.42h, _Snow) * near);
                c = Over(c, half3(0.010h, 0.016h, 0.030h), 0.46h * _Look.z);

                // The lands to choose from keep their owner's colour, with a white light that breathes along their edge.
                half breath = half(0.5 + 0.5 * sin(_Time.y * 3.2));
                c = Over(c, half3(1.0h, 0.95h, 0.82h), _Look.x * near * near * (0.38h + 0.34h * breath));
                c = Over(c, half3(1.0h, 0.84h, 0.40h), _Look.y * (0.13h + 0.40h * near));

                // The border itself: a light line, and a dark rim that keeps it readable on snow and sand.
                float line_ = max(0.0115, 0.85 * pixel), soft = max(pixel, 0.004);
                c = Over(c, half3(0, 0, 0), half(0.46 * (1.0 - smoothstep(line_, line_ + 0.050, far.x))));
                c = Over(c, half3(0.93h, 0.87h, 0.72h), half(0.88 * (1.0 - smoothstep(line_ - 0.5 * soft, line_ + 0.5 * soft, far.x))));

                float thick = max(0.045, 2.6 * pixel);
                c = Over(c, half3(1.0h, 0.96h, 0.80h), _Look.y * half(1.0 - smoothstep(thick - 0.5 * soft, thick + 0.5 * soft, edge)));
                return c;
            }
            ENDHLSL
        }
    }
}
