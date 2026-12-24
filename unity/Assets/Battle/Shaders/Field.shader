// The painted battlefield, thrown onto the ground and the far wall from where it was painted.
Shader "Game/Battle/Field"
{
    Properties { [NoScaleOffset] _MainTex ("Painting", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4x4 _Painted;
            struct Out { float4 at : SV_POSITION; float3 paint : TEXCOORD0; };
            Out vert(float4 at : POSITION)
            {
                Out o;
                float3 world = TransformObjectToWorld(at.xyz);
                o.at = TransformWorldToHClip(world);
                float4 p = mul(_Painted, float4(world, 1));
                o.paint = float3(p.xy * .5 + p.w * .5, p.w);
                return o;
            }
            half4 frag(Out i) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.paint.xy / i.paint.z).rgb, 1);
            }
            ENDHLSL
        }
    }
}
