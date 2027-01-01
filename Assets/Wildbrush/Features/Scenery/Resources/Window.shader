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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            TEXTURE2D(_Picture);
            SAMPLER(sampler_Picture);

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float2 uv : TEXCOORD1; float3 n : TEXCOORD2; };

            V Vert(float4 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                o.uv = uv;
                o.n = TransformObjectToWorldNormal(n);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                // Lit from outside; from inside the room it is clear glass onto the real forest.
                clip(dot(i.n, _WorldSpaceCameraPos - i.w));
                float3 pane = SAMPLE_TEXTURE2D(_Picture, sampler_Picture, i.uv).rgb;
                // After dark the lamps inside show through.
                float3 warm = float3(1., .66, .30) * (.55 + .8 * dot(pane, float3(.3, .55, .15)));
                // In winter the rooms glow by day too.
                // On foot they glow warmer still in the evening and at night (_WindowWarm, Look.cs).
                return float4(Hazed(lerp(Lit(pane), warm * (1. + .5 * _WindowWarm), saturate(max(_Lamplight * .9, SeasonWeights().y * .55) + _WindowWarm)), i.w), 1);
            }
            ENDHLSL
        }
    }
}
