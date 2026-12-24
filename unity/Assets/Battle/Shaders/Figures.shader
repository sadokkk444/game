// Soldiers, banners, arrows, dust and shadows, all from one picture. The blue of the picture becomes the player's colour.
Shader "Game/Battle/Figures"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sheet", 2D) = "white" {}
        _Sun ("Sunlight", Color) = (1.07, 1.0, .88, 1)
        _Haze ("Far air", Color) = (.72, .70, .60, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            half4 _Sun, _Haze;
            CBUFFER_END
            struct In { float4 at : POSITION; float2 uv : TEXCOORD0; float4 look : TEXCOORD1; half4 colour : COLOR; };
            struct Out { float4 at : SV_POSITION; float2 uv : TEXCOORD0; half4 look : TEXCOORD1; half3 colour : TEXCOORD2; };
            Out vert(In i)
            {
                Out o;
                o.at = TransformObjectToHClip(i.at.xyz);
                o.uv = i.uv; o.look = i.look; o.colour = i.colour.rgb;
                return o;
            }
            half4 frag(Out i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
            #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = LinearToSRGB(c.rgb);
            #endif
                half cloth = smoothstep(.05, .2, c.b * .6 + c.g * .4 - c.r) * i.look.w;
                half light = dot(c.rgb, half3(.25, .5, .25));
                c.rgb = lerp(c.rgb, i.colour * light * 1.9 + light * light * .25, cloth);
                if (i.look.w > 0) c.rgb *= _Sun.rgb;
                c.rgb = lerp(c.rgb * i.look.y, _Haze.rgb, i.look.z);
            #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = SRGBToLinear(saturate(c.rgb));
            #endif
                return half4(c.rgb, saturate(c.a * i.look.x));
            }
            ENDHLSL
        }
    }
}
