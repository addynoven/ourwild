Shader "Wildbrush/Window"
{
    Properties { _Picture ("Picture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Air.hlsl"

            TEXTURE2D(_Picture);
            SAMPLER(sampler_Picture);

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; };

            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.uv = uv;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                return float4(Fogged(SAMPLE_TEXTURE2D(_Picture, sampler_Picture, i.uv).rgb, i.w), 1);
            }
            ENDHLSL
        }
    }
}
