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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Card.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float _Top;
            // How far the eye looks down from above, 0 on foot (Atmosphere).
            float _Overhead;
            // The bare broad-leaved trees, painted when winter first comes (Scenery/Weather.cs).
            TEXTURE2D_ARRAY(_Bare);
            float _HasBare;

            CardOut Vert(CardIn v)
            {
                float above = Above();
                if (_Top < .5)
                {
                    // From above they stand upright and square to the eye; the boughs below give them depth.
                    CardIn card = v;
                    card.data.y = v.data.y * (1. - above);
                    CardOut side = Stand(card, 0, .55 * (1. - above), .006, .7);
                    side.data = v.data;
                    return side;
                }
                // Flat rings of boughs, only for looking down on.
                CardOut o;
                float3 foot = TransformObjectToWorld(v.foot.xyz);
                float grow = Grown(v.data.z), s, c;
                sincos(v.data.y * 7., s, c);
                float2 off = float2(v.offset.x * c - v.offset.y * s, v.offset.x * s + v.offset.y * c) * grow;
                float droop = length(v.offset) * .6; // the middle is higher than the tips: a cone
                o.w = foot + float3(off.x, -droop * grow, off.y);
                o.cs = TransformWorldToHClip(o.w);
                o.uv = v.uv;
                o.color = v.color;
                o.data = v.data;
                o.foot = foot;
                o.fog = 0;
                o.ground = 0;
#ifdef WILDBRUSH_PHONE
                o.fog = HazeOver(o.w);
#endif
                // Not by Above(): on foot that keeps the share by which the front is painted, and the rings lay before the feet.
                if (_Overhead < .02 || distance(foot, _WorldSpaceCameraPos) > 170.) o.cs = float4(0, 0, 0, 0);
                return o;
            }

            float4 Frag(CardOut i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv, i.data.x);
                float3 c = t.rgb / max(t.a, .01) * i.color.rgb;
                float3 view = normalize(i.w - _WorldSpaceCameraPos);
                float a = Coverage(t.a, .42);
                float above = Above();
                // No two trees quite the same colour from above, and now and then a rusty one.
                float kind = frac(i.data.y * 13.73 + i.data.x * .37);
                float3 hue = lerp(float3(.85, .95, 1.15), float3(1.45, 1.3, .85), frac(kind * 7.31));
                if (kind > .93) hue = float3(2.3, 1.05, .8);
                // A strong tint (snow; told by the card's alpha) keeps the light and dark, not the hues.
                hue = lerp(dot(hue, float3(.3, .55, .15)).xxx, hue, i.color.a);
                c *= lerp(float3(1, 1, 1), hue * 1.12, above);
                // The season. Slices 0 to 9 are pines (Textures.PineLooks), the rest are broad-leaved.
                if (SeasonAny())
                {
                    float own = frac(i.data.y * 7.13 + i.data.x * .61);
                    if (i.data.x > 9.5)
                    {
                        float4 turned = SeasonLeafTree(t.rgb / max(t.a, .01), a, i.uv, own, i.foot, above);
                        c = turned.rgb * i.color.rgb * lerp(float3(1, 1, 1), lerp(float3(1, 1, 1), hue * 1.12, .25), above);
                        a = turned.a;
                        if (_HasBare > .5 && _Top < .5)
                        {
                            float4 bare = SAMPLE_TEXTURE2D_ARRAY(_Bare, sampler_Pictures, i.uv, i.data.x - 10.);
                            float4 stands = SeasonBare(c, a, bare, i.foot, above);
                            c = stands.rgb;
                            a = stands.a;
                        }
                    }
                    else
                    {
                        float over = SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv + float2(0, _Top < .5 ? .007 : .03), i.data.x).a
                            * SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv + float2(0, _Top < .5 ? .018 : .06), i.data.x).a;
                        c = SeasonPine(c, i.uv, over, own, i.foot, above);
                    }
                }
                if (_Top < .5)
                {
                    c *= lerp(.62, 1.12, smoothstep(.0, .8, i.uv.y));
                    c = lerp(c, c * float3(.55, .62, .95), smoothstep(.45, 1., i.uv.x) * .5);
                    float rim = smoothstep(.5, .1, i.uv.x) * smoothstep(-.1, -.9, AirX(view) + .1);
                    c += float3(.32, .13, .06) * rim * .55;
                    float tips = smoothstep(.25, .95, i.uv.y) * above;
                    c += float3(.02, .07, .06) * tips;
                    c += float3(.36, .20, .07) * smoothstep(.55, .12, i.uv.x) * above * (.35 + .65 * tips);
                    // The moon's edge down one side of the trunk and on the top of the crown.
                    c += (c + .04) * _LookMoon.rgb * (smoothstep(.5, .1, i.uv.x) + smoothstep(.5, 1., i.uv.y)) * 1.5;
                    // A fire near by warms the trunk.
                    c = WetOver(c, i.w, float3(0, 0, 0));
                    c = Held(c, Firelight(c, i.w, float3(0, 0, 0)), i.w);
                }
                else
                {
                    a *= smoothstep(.16, .42, -view.y);
                    float2 from = i.uv - .5;
                    float s, co;
                    sincos(i.data.y * 7., s, co);
                    float2 out2 = float2(from.x * co - from.y * s, from.x * s + from.y * co);
                    float r = saturate(length(from) * 2.);
                    float side = dot(out2 / max(length(out2), 1e-4), float2(-.95, .31));
                    c *= lerp(.72, 1.4, r) * lerp(.72, 1.12, saturate(side * .5 + .5));
                    c += (float3(.01, .06, .05) + float3(.34, .19, .06) * saturate(side)) * r * r;
                }
                // Snow is white: the painted pine under it is teal, and the tint alone leaves it mint.
                float white = dot(c, float3(.3, .55, .15));
                c = lerp(lerp(c, white * float3(1.05, 1.08, 1.13), .93), c, i.color.a);
                clip(a - .02);
                c = RowMist(c, i.w, _Top < .5 ? smoothstep(.6, .05, i.uv.y) : .25);
#ifdef WILDBRUSH_PHONE
                return float4(Lit(c) * i.fog.a + i.fog.rgb, a);
#else
                return float4(Fogged(c, i.w), a);
#endif
            }
            ENDHLSL
        }
    }
}
