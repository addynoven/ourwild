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
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"
            #include "Cave.hlsl"
            // Depth, the bottom, the sky on it, foam and ripples.
            #include "Sea/Foam.hlsl"

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; };

            // Rings where someone or something touches the water: x, z, when it began, how strong.
            float4 _Ripples[16];
            float _RippleCount;
            // The sea's grid (Land/CoastView.SeaMesh): cells of one size near the eye, then rings that grow.
            #define SEA_CORE 56.
            #define SEA_GROWTH 1.18
            #define SEA_REACH 9.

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

            // Rain on the water: a ring in every cell, each in its own time, two sizes of them.
            float RainRings(float2 p, float d)
            {
                float sum = 0.;
                for (int k = 0; k < 2; k++)
                {
                    float2 g = p * (k == 0 ? 1.3 : .8) + k * 17.3;
                    float h = Hash21(int2(floor(g)) + int2(k * 31, 7));
                    float t = frac(_Now * (.7 + .3 * h) + h * 11.);
                    float2 mid = float2(.3 + .4 * h, .3 + .4 * frac(h * 7.3));
                    sum += smoothstep(.035, .0, abs(distance(frac(g), mid) - (.04 + .24 * t))) * (1. - t);
                }
                return saturate(sum) * smoothstep(50., 12., d);
            }

            V Vert(float4 p : POSITION, float2 grid : TEXCOORD0)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                // A plain sheet stays where it is; the sea's grid follows the eye.
                if (grid.x > .5)
                {
                    float level = o.w.y;
                    float3 eye = _WorldSpaceCameraPos;
                    // Cells double as the eye climbs, and the grid moves in whole cells: corners stay put on the water.
                    float cell = .28 * exp2(max(0., floor(log2(max(eye.y - level, 1.) / 5.) + .5)));
                    float2 ahead = -UNITY_MATRIX_V[2].xz;
                    float2 middle = floor((eye.xz + ahead * cell * 26.) / cell + .5) * cell;
                    float2 a = abs(p.xz), over = max(a - SEA_CORE, 0.);
                    float2 xz = middle + sign(p.xz) * (min(a, SEA_CORE) + (pow(SEA_GROWTH, over) - 1.) * SEA_REACH) * cell;
                    // A little past where the land of this world dissolves: 330 m in a small one, and every lake of a large one.
                    float reach = max(_LandEnd.y + 12., 330.);
                    xz = clamp(xz, -reach, reach);
                    float local_ = cell * pow(SEA_GROWTH, max(over.x, over.y));
                    float far = smoothstep(150., 40., distance(xz, eye.xz));
                    float rise = _Quality > .5 ? SeaHeight(xz, _Now, far * smoothstep(3.2, 1.2, local_), smoothstep(1.4, .4, local_)) : 0.;
                    o.w = float3(xz.x, level + rise, xz.y);
                }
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
                // On foot a lake lies calmer (Look.cs): smaller, weaker pale patches, more of the sky and the far trees on it.
                float calm = _LookWater.x * (_HasSea > .5 ? 1. - smoothstep(-3.5, -.8, Shore(i.w.xz)) : 1.);
                float3 sky = AirAt(x, abs(v.y) + .05 + a * .18);
                if (_LookWater.y > 0.)
                    sky = lerp(sky, SkyColor(normalize(float3(v.x, abs(v.y) + .03 + a * .10, v.z))) * float3(.86, .90, .96), _LookWater.y);
                float3 c = lerp(float3(.05, .33, .48), sky,
                                saturate(.42 + .3 * _LookWater.y + .45 * pow(1. - abs(v.y), 3.)));
                c = lerp(c, float3(.06, .26, .42), smoothstep(.45, .62, fb(float2(f2.x * .55, f2.y * .12) + 4.)) * .45);
                float foam = smoothstep(.57 + .05 * calm, .63 + .04 * calm, a) * smoothstep(.75, .66 + .04 * calm, a) * (1. - .6 * calm);
                float near = d - (_FogStart - 7.);
                c = lerp(c, float3(.80, .97, .95), foam * .34 * smoothstep(60., 8., near));
                c = lerp(c, float3(1., .86, .70), smoothstep(.6, .7, fb(f1 * float2(.7, 2.4) + 11.)) * .35 * smoothstep(.5, -.1, v.x));
                float above = Above();
                if (above > 0.)
                {
                    // Pale at the banks, deep in the middle, with strokes of light drifting down it.
                    float wet = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, WindowUv(i.w.xz), 0).a * InWindow(WindowUv(i.w.xz));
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
                // Soft banks: rivers run clear and thin over a pale bed at their edges, with the net of light on it.
                float bank = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, WindowUv(i.w.xz), 0).a * InWindow(WindowUv(i.w.xz));
                float shallow = smoothstep(.62, .22, bank + (fb(q * .8) - .5) * .3) * (1. - above);
                if (shallow > 0.)
                {
                    float3 bed = lerp(float3(.38, .34, .38), float3(.58, .48, .44), fb(i.w.xz * 1.3));
                    c = lerp(c, bed, shallow * .45 * (1. - .6 * calm)) + CausticsAt(i.w.xz, .35, d) * shallow * .6 * (1. - .6 * calm);
                }
                // The bank's own shadow on the water under it.
                if (_LookWater.z > 0.)
                    c = lerp(c, c * float3(.30, .36, .50), smoothstep(.34, .10, bank + (fb(q * .8) - .5) * .12) * _LookWater.z * (1. - above));
                float sea = 0.;
                if (_HasSea > .5)
                {
                    float shore = Shore(i.w.xz);
                    sea = smoothstep(-3.5, -.8, shore);
                    if (sea > 0.) c = lerp(c, SeaColor(c, i.w, v, d, shore, above), sea);
                }
                float iced = SeasonIceShare(i.w, sea);
                c = SeasonIce(c, i.w, bank, sea, AirAt(x, abs(v.y) + .12));
                float3 ice = c;
                // The slowest machines keep the plain rings; the others get the real ripples.
                if (_RippleCount > .5 && _Quality < .5) c = lerp(c, float3(.90, .97, .98), Rings(i.w.xz) * .55);
                if (_Quality > .5) c = RipplesOver(c, i.w);
#ifndef WILDBRUSH_PHONE
                if (_Weather.x > 0.) c = lerp(c, float3(.86, .93, .96), RainRings(i.w.xz, d) * _Weather.x * _RainLook.z);
#endif
                // From above at night the water holds a little of the moon, most where it mirrors it.
                if (MoonHigh() > 0.)
                {
                    float glint = pow(saturate(dot(float3(v.x, -v.y, v.z), _MoonDisc.xyz)), 6.);
                    c += float3(.35, .45, .70) * ((.10 + .30 * glint * (.4 + a)) * MoonHigh() * (1. - iced));
                }
                // No rings on ice, neither a step's nor the rain's.
                c = lerp(c, ice, iced);
                // The near shallows share the sand's foreground shade, so the waterline has no hard edge.
                if (sea > 0.) c = lerp(c, Foreground(c, i.w), sea * smoothstep(7., 0., Shore(i.w.xz)));
                float3 done = Fogged(c, i.w);
                // Nor the glints of open water.
                done = lerp(SeaShine(done, i.w, v, d, above, sea, Shore(i.w.xz)), done, iced);
#ifdef WILDBRUSH_PC
                {
                    // Strong turquoise with thin broken pale streaks, and sparkle towards the light.
                    float3 from = normalize(_WorldSpaceCameraPos - i.w);
                    float slant = pow(1. - saturate(from.y), 4.);
                    float3 body = lerp(float3(.14, .30, .56), float3(.13, .64, .70), smoothstep(.3, .7, fb(i.w.xz * .06)));
                    body = lerp(body, Air(float3(-from.x, from.y, -from.z)), slant * .5);
                    float2 ahead = normalize(-from.xz + float2(1e-4, 0.));
                    float2 way = normalize(-UNITY_MATRIX_V[2].xz + float2(1e-4, 0.));
                    float2 q = float2(dot(i.w.xz, float2(way.y, -way.x)), dot(i.w.xz, way));
                    float streak = smoothstep(.70, .80, ns(float2(q.x * .32 + ns(i.w.xz * .2) * 2., q.y * 2.3 + _Now * .25)))
                        * smoothstep(.38, .6, ns(i.w.xz * .55 + 9.));
                    float towards = saturate(-AirX(float3(ahead.x, 0., ahead.y)) / .9);
                    float spark = step(.90, ns(i.w.xz * 6. + _Now * 1.3)) * step(.6, ns(i.w.xz * 2.1 - _Now)) * towards * towards;
                    body += streak * float3(.34, .36, .34) + spark * float3(.9, .72, .45);
                    body *= lerp(1., .28, _Night) * (1. - .35 * _Weather.x);
                    done = lerp(done, body, .86 * (1. - iced) * smoothstep(.05, .3, bank));
                }
#endif
                done = CavedWater(done, i.w);
                return float4(done, 1);
            }
            ENDHLSL
        }
    }
}
