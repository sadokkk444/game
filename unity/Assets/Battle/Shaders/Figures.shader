// Soldiers, banners, arrows, dust and shadows, all from one picture. The blue of the picture becomes the player's colour.
Shader "Game/Battle/Figures"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sheet", 2D) = "white" {}
        // plain numbers, not colours: Unity would change colours in the linear colour space
        _Sun ("Sunlight", Vector) = (1.07, 1.0, .88, 1)
        _Haze ("Far air", Vector) = (.72, .70, .60, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always       // always in front of the field: nobody is cut off by the ground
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
                // dust and shadows as soft as in the gamma colour space: linear blending makes light things thicker, dark ones thinner
                if (i.look.w == 0) c.a = pow(saturate(c.a), lerp(.7, 1.35, saturate(light * 2)));
                c.rgb = SRGBToLinear(saturate(c.rgb));
            #endif
                return half4(c.rgb, saturate(c.a * i.look.x));
            }
            ENDHLSL
        }
    }
}
