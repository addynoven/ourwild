Shader "Wildbrush/Tree"
{
    Properties { _Pictures ("Pictures", 2DArray) = "" {} _Top ("Seen from above", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Card.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float _Top;

            CardOut Vert(CardIn v)
            {
                if (_Top < .5) return Stand(v, 0, .55, .006, .7);
                // Flat rings of boughs, only for looking down on.
                CardOut o;
                float3 foot = TransformObjectToWorld(v.foot.xyz);
                float grow = Grown(v.data.z), s, c;
                sincos(v.data.y * 7., s, c);
                float2 off = float2(v.offset.x * c - v.offset.y * s, v.offset.x * s + v.offset.y * c) * grow;
                float droop = length(v.offset) * .25;
                o.w = foot + float3(off.x, -droop * grow, off.y);
                o.cs = TransformWorldToHClip(o.w);
                o.uv = v.uv;
                o.color = v.color;
                o.data = v.data;
                return o;
            }

            float4 Frag(CardOut i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv, i.data.x);
                float3 c = t.rgb / max(t.a, .01) * i.color.rgb;
                float3 view = normalize(i.w - _WorldSpaceCameraPos);
                float a = Coverage(t.a, .42);
                if (_Top < .5)
                {
                    c *= lerp(.62, 1.12, smoothstep(.0, .8, i.uv.y));
                    c = lerp(c, c * float3(.55, .62, .95), smoothstep(.45, 1., i.uv.x) * .5);
                    float rim = smoothstep(.5, .1, i.uv.x) * smoothstep(-.1, -.9, AirX(view) + .1);
                    c += float3(.32, .13, .06) * rim * .55;
                }
                else
                {
                    a *= smoothstep(.68, .95, -view.y);
                    c *= lerp(.72, 1.15, smoothstep(.9, .1, i.uv.x + (1 - i.uv.y) * .3));
                }
                clip(a - .02);
                return float4(Fogged(c, i.w), a);
            }
            ENDHLSL
        }
    }
}
