// Northern lights: soft green curtains that sway, added onto the night sky. The land stands in front of them.
Shader "Wildbrush/StoryAurora"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END

            struct A { float4 at : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };

            V Vert(A a)
            {
                V o;
                float3 at = a.at.xyz;
                at.y += .035 * sin(a.uv.x * 11. + _Time.y * .22) + .02 * sin(a.uv.x * 27. - _Time.y * .31);
                o.cs = TransformObjectToHClip(at);
                o.uv = a.uv;
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float u = i.uv.x, v = i.uv.y, t = _Time.y;
                float folds = .55 + .3 * sin(u * 43. + t * .35 + sin(u * 13. - t * .2) * 2.) + .15 * sin(u * 117. - t * .5);
                // Bright low down, fading upwards; the ends of each curtain fade out too.
                float height = smoothstep(0., .12, v) * pow(saturate(1. - v), 1.6);
                float ends = smoothstep(0., .15, frac(u)) * smoothstep(0., .15, 1. - frac(u));
                half3 colour = lerp(half3(.25, .95, .6), half3(.55, .4, .9), saturate(v * 1.4));
                return half4(colour, saturate(folds * height * ends * _Strength * .75));
            }
            ENDHLSL
        }
    }
}
