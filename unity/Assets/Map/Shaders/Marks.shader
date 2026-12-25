// What the match draws on the lands (Scripts/LandMarks.cs): the borders, the owner's colour, the lands that may be chosen and the
// chosen one. It lies on the ground's own mesh, over the trees, one material per land. Data/borders.png holds how far each
// point is from the nearest border between two lands (red), from the nearest coast (green) and from the next border (blue), so every line
// stays sharp at any zoom. While the lands are shared out, each has its owner's colour; afterwards the ground is natural, and the colour is
// only a band around all the lands of one player (#148).
Shader "Map/Marks"
{
    Properties
    {
        [NoScaleOffset] _Borders ("Distance to the borders and to the coast", 2D) = "white" {}
        [NoScaleOffset] _Fronts ("The numbers of the nearest border and of the next one", 2D) = "black" {}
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
            TEXTURE2D(_Fronts); SAMPLER(sampler_Fronts);
            float _MapSettled;       // 0 while the lands are shared out, 1 afterwards
            float4 _MapFront[32];    // four borders in each: 1 where the lands on the two sides have different owners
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

            float Border(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_Borders, sampler_Borders, uv, 0).r;
            }

            // How far it is to a border, for a line thinner than the points of the picture. Between two of them the picture never falls to 0 on the
            // border itself, and a thin line would break. The difference across the border is even, so it finds the border's place exactly; it is
            // right up to one point from it.
            float Thin(float2 uv)
            {
                float2 step_ = 1.5 / float2(2048.0, 1152.0);
                float across = Border(uv + float2(step_.x, 0)) - Border(uv - float2(step_.x, 0));
                float along = Border(uv + float2(0, step_.y)) - Border(uv - float2(0, step_.y));
                return max(abs(across), abs(along)) * 0.5 * FARTHEST;
            }

            bool Front(int number)
            {
                return _MapFront[number >> 2][number & 3] > 0.5;
            }

            half4 Over(half4 under, half3 colour, half cover)
            {
                return half4(colour * cover + under.rgb * (1.0h - cover), cover + under.a * (1.0h - cover));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.at / float2(24.0, 13.5) + 0.5;
                float3 far = SAMPLE_TEXTURE2D(_Borders, sampler_Borders, uv).rgb * FARTHEST;
                half settled = half(_MapSettled), paint = _Owner.a * (1.0h - settled), band = _Owner.a * settled;
                float edge = min(far.x, far.y);
                float pixel = abs(ddx(i.at.x)) + abs(ddy(i.at.x));
                half near = half(1.0 - smoothstep(0.0, 0.30, edge));
                near *= near;

                // Over bright snow a thin red looks pink: the snow gets darker first, then more of the owner's colour.
                half4 c = half4(0, 0, 0, 1) * (paint * _Snow * 0.40h);
                c = Over(c, _Owner.rgb, paint * lerp(0.30h, 0.40h, _Snow) + (1.0h - settled) * lerp(0.50h, 0.42h, _Snow) * near);

                // The band runs along the coast and the other players, not between two lands of one player. Where the nearest border is one of
                // those, the next one may still be near: without it the band would break at the corners.
                int2 which = int2(round(SAMPLE_TEXTURE2D(_Fronts, sampler_Fronts, uv).rg * 255.0));
                bool front = Front(which.x);
                float rim = min(far.y, min(front ? far.x : 9.0, Front(which.y) ? far.z : 9.0));
                float wide = max(0.030, 3.0 * pixel), blur = max(pixel, 0.006);
                half inside = half(1.0 - smoothstep(wide, wide + 0.10, rim));
                c = Over(c, half3(0.010h, 0.012h, 0.016h), band * 0.42h * half(1.0 - smoothstep(wide, wide + 0.030, rim)));
                c = Over(c, _Owner.rgb, band * max(0.90h * half(1.0 - smoothstep(wide - blur, wide + blur, rim)), 0.26h * inside * inside));

                c = Over(c, half3(0.010h, 0.016h, 0.030h), 0.46h * _Look.z);

                // The lands to choose from keep their owner's colour, with a white light that breathes along their edge.
                half breath = half(0.5 + 0.5 * sin(_Time.y * 3.2));
                c = Over(c, half3(1.0h, 0.95h, 0.82h), _Look.x * near * near * (0.38h + 0.34h * breath));
                c = Over(c, half3(1.0h, 0.84h, 0.40h), _Look.y * (0.13h + 0.40h * near));

                // The border itself: a light line, and a dark rim that keeps it readable on snow and sand.
                // After the split it is thinner, and between two players it is the dark line between their two bands.
                float line_ = max(lerp(0.0115, 0.0052, _MapSettled), 0.85 * pixel), soft = max(pixel, 0.004);
                c = Over(c, half3(0, 0, 0), half(lerp(0.46, front ? 0.85 : 0.22, _MapSettled) * (1.0 - smoothstep(line_, line_ + lerp(0.050, 0.012, _MapSettled), far.x))));
                float thin = far.x;
                UNITY_BRANCH
                if (_MapSettled > 0.0 && far.x < 0.02) thin = lerp(thin, min(thin, Thin(uv)), _MapSettled);
                c = Over(c, half3(0.93h, 0.87h, 0.72h), half(lerp(0.88, front ? 0.0 : 0.42, _MapSettled) * (1.0 - smoothstep(line_ - 0.5 * soft, line_ + 0.5 * soft, thin))));

                float thick = max(0.045, 2.6 * pixel);
                c = Over(c, half3(1.0h, 0.96h, 0.80h), _Look.y * half(1.0 - smoothstep(thick - 0.5 * soft, thick + 0.5 * soft, edge)));
                return c;
            }
            ENDHLSL
        }
    }
}
