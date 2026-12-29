Shader "Wildbrush/Water"
{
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
            #include "Air.hlsl"
            #include "Sea/Foam.hlsl"
            #include "Sea/Caustics.hlsl"
            #include "Sea/Ripples.hlsl"

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; };

            // Rings where someone or something touches the water: x, z, when it began, how strong.
            float4 _Ripples[16];
            float _RippleCount;
            // 0 on a slow machine: no net of light and no lace in the foam.
            float _WaterDetail;

            float Rings(float2 q)
            {
                float sum = 0.;
                for (int k = 0; k < (int)_RippleCount; k++)
                {
                    float age = _Now - _Ripples[k].z;
                    float d = distance(q, _Ripples[k].xy);
                    if (age < 0. || age > 3.2 || d > 4.6) continue;
                    float r = .15 + age * 1.15;
                    float line_ = smoothstep(.16, .0, abs(d - r)) + .55 * smoothstep(.12, .0, abs(d - r + .55)) * step(.55, r);
                    sum += line_ * (1. - age / 3.2) * _Ripples[k].w;
                }
                return saturate(sum);
            }

            // The sea: turquoise over the shallows with a net of light on the sand, darker out, the sky
            // lying on it, and foam that rolls in line after line. The net, the foam's lace and the rings
            // follow Shadeland's caustics, foam and ripples (MIT, see CREDITS.md), painted far simpler.
            float3 Sea(float3 river, float3 w, float3 v, float d, float shore, float above)
            {
                float2 q = w.xz;
                // From high up the strokes are larger, softer and fewer, and calmer far out.
                float wide_ = lerp(1., .34, above);
                float calm = 1. - above * (.55 + .35 * smoothstep(4., 18., shore));
                float n = fb((q * float2(.35, 1.1) + fb(q * .5 - _Now * .06) * 1.6 - float2(_Now * .09, 0)) * wide_);
                float deep = smoothstep(0., 17., shore + 5. * (fb(q * .18) - .5));
                float3 c = lerp(lerp(float3(.46, .80, .74), float3(.64, .84, .75), fb(q * .7)), float3(.10, .34, .50), deep);
                c = lerp(float3(.80, .72, .62), c, smoothstep(-.2, 2.4, shore));
                if (_WaterDetail > .5 && deep < 1.)
                {
                    float2 bend = q * 1.15 + float2(fb(q * .6 + _Now * .11), fb(q * .6 + 17. - _Now * .09)) * 2.4;
                    float net = min(abs(ns(bend) - .5), abs(ns(bend * 1.31 + 31.) - .5));
                    c += float3(.34, .32, .22) * smoothstep(.075, .0, net) * (1. - deep) * smoothstep(34., 5., d + above * 10.);
                }
                float x = AirX(v);
                float3 sky = AirAt(x, abs(v.y) + .05 + n * .18);
                c = lerp(c, sky, (lerp(.16, .38, deep) + .42 * pow(1. - abs(v.y), 4.)) * (1. - above * .75));
                c = lerp(c, float3(.05, .28, .46), smoothstep(.45, .64, fb(float2(q.x * .55 - _Now * .05, q.y * .30) * wide_ + 4.)) * .38 * deep * calm);
                c = lerp(c, float3(.85, .98, .96), smoothstep(.57, .63, n) * smoothstep(.75, .66, n) * .42 * smoothstep(90., 8., d * (1. - above)) * calm);
                c = lerp(c, float3(1., .86, .68), smoothstep(.60, .70, fb(float2(q.x * 2.0, q.y * .5) * wide_ + 11.)) * .45 * smoothstep(.45, -.15, x) * calm * (1. - above * .7));
                // Waves roll slowly in: a line every few metres, sharper as it nears the sand.
                float e = shore + 1.3 * (fb(q * float2(.55, .9)) - .5) + .4 * (ns(q * 2.7) - .5);
                float lace = _WaterDetail > .5 ? smoothstep(.28, .62, fb(q * 2.6 + float2(_Now * .05, 2.))) : .7;
                float phase = frac(e / 4.2 + _Now * .11 + ns(q * .05) * .9);
                float roll = smoothstep(.13, .02, abs(phase - .5)) * smoothstep(12., 2., e) * smoothstep(.34, .55, fb(q * .13 + 7.)) * (1. - above * .45);
                // Seen close, the edge of the foam is the swash on the sand (Ground.shader); here only its haze.
                float wash = smoothstep(.95, .2, abs(e - .5 - .35 * sin(_Now * .6 + ns(q * .08) * 7.))) * lerp(.3, 1., above);
                float foam = max(wash * (.6 + .4 * lace), roll * lace * 1.2);
                c = lerp(c, float3(1., .97, .95), saturate(foam) * .92);
                return FoamOver(CausticsOver(c, w, shore), w, shore);
            }

            V Vert(float4 p : POSITION)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float3 v = i.w - _WorldSpaceCameraPos;
                float d = length(v);
                v /= d;
                float2 q = float2(i.w.x, -i.w.z);
                float2 f1 = q - float2(0, _Now * .22), f2 = q - float2(0, _Now * .12);
                float a = fb(f1 * float2(.35, 1.1) + fb(f2 * .5) * 1.6);
                float x = AirX(v);
                float3 c = lerp(float3(.05, .33, .48), AirAt(x, abs(v.y) + .05 + a * .18),
                                .42 + .45 * pow(1. - abs(v.y), 3.));
                c = lerp(c, float3(.06, .26, .42), smoothstep(.45, .62, fb(float2(f2.x * .55, f2.y * .12) + 4.)) * .45);
                float foam = smoothstep(.57, .63, a) * smoothstep(.75, .66, a);
                float near = d - (_FogStart - 7.);
                c = lerp(c, float3(.80, .97, .95), foam * .34 * smoothstep(60., 8., near));
                c = lerp(c, float3(1., .86, .70), smoothstep(.6, .7, fb(f1 * float2(.7, 2.4) + 11.)) * .35 * smoothstep(.5, -.1, v.x));
                float above = Above();
                if (above > 0.)
                {
                    // Pale at the banks, deep in the middle, with strokes of light drifting down it.
                    float wet = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, (i.w.xz - _ShadeRect.xy) * _ShadeRect.z, 0).a;
                    float wob = fb(q * .25);
                    float3 top = lerp(float3(.30, .62, .66), float3(.07, .27, .52), smoothstep(.35, .95, wet + (wob - .5) * .35));
                    top = lerp(top, float3(.62, .76, .72), smoothstep(.55, .2, wet + (wob - .5) * .3) * .6);
                    float s = ns(float2(q.x * 1.5 + ns(q * .2) * 3., q.y * .3 - _Now * .3));
                    float s2 = ns(float2(q.x * .55 + 9. + wob * 2., q.y * .11 - _Now * .1));
                    top *= 1. + (s2 - .5) * .45;
                    top = lerp(top, float3(.78, .93, .95), smoothstep(.64, .86, s) * .5);
                    top = lerp(top, float3(.98, .76, .62), smoothstep(.3, -.9, x) * (.35 + .4 * smoothstep(.5, .8, s2)));
                    c = lerp(c, top, above);
                }
                float sea = 0.;
                if (_HasSea > .5)
                {
                    float shore = Shore(i.w.xz);
                    sea = smoothstep(-3.5, -.8, shore);
                    if (sea > 0.) c = lerp(c, Sea(c, i.w, v, d, shore, above), sea);
                }
                if (_RippleCount > .5) c = lerp(c, float3(.90, .97, .98), Rings(i.w.xz) * .55);
                c = RipplesOver(c, i.w);
                // The near shallows share the sand's foreground shade, so the waterline has no hard edge.
                if (sea > 0.) c = lerp(c, Foreground(c, i.w), sea * smoothstep(7., 0., Shore(i.w.xz)));
                float3 done = Fogged(c, i.w);
                // A broken path of light under the moon, and a warmer one under the low sun.
                float2 ahead = normalize(v.xz + float2(1e-5, 0));
                float glint = smoothstep(.62, .92, ns(float2(i.w.x * 2.1 + _Now * .5, i.w.z * 2.1 - _Now * .35)) * .7 + ns(i.w.xz * 7. + _Now) * .4);
                float open_ = smoothstep(6., 30., d) * (1. - above);
                if (_MoonDisc.w > .01)
                {
                    float path = pow(saturate(dot(ahead, normalize(_MoonDisc.xz))), 160.);
                    done += float3(.55, .66, .85) * path * (.12 + glint) * _MoonDisc.w * open_;
                }
                if (_SunDisc.w > .01)
                {
                    float path = pow(saturate(dot(ahead, normalize(_SunDisc.xz))), 90.);
                    done += float3(.50, .36, .22) * path * glint * _SunDisc.w * open_ * sea;
                }
                return float4(done, 1);
            }
            ENDHLSL
        }
    }
}
