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
                    xz = clamp(xz, -330., 330.);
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
                // Soft banks: rivers run clear and thin over a pale bed at their edges, with the net of light on it.
                float bank = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, (i.w.xz - _ShadeRect.xy) * _ShadeRect.z, 0).a;
                float shallow = smoothstep(.62, .22, bank + (fb(q * .8) - .5) * .3) * (1. - above);
                if (shallow > 0.)
                {
                    float3 bed = lerp(float3(.38, .34, .38), float3(.58, .48, .44), fb(i.w.xz * 1.3));
                    c = lerp(c, bed, shallow * .45) + CausticsAt(i.w.xz, .35, d) * shallow * .6;
                }
                float sea = 0.;
                if (_HasSea > .5)
                {
                    float shore = Shore(i.w.xz);
                    sea = smoothstep(-3.5, -.8, shore);
                    if (sea > 0.) c = lerp(c, SeaColor(c, i.w, v, d, shore, above), sea);
                }
                // The slowest machines keep the plain rings; the others get the real ripples.
                if (_RippleCount > .5 && _Quality < .5) c = lerp(c, float3(.90, .97, .98), Rings(i.w.xz) * .55);
                if (_Quality > .5) c = RipplesOver(c, i.w);
                // The near shallows share the sand's foreground shade, so the waterline has no hard edge.
                if (sea > 0.) c = lerp(c, Foreground(c, i.w), sea * smoothstep(7., 0., Shore(i.w.xz)));
                float3 done = Fogged(c, i.w);
                // A broken path of light under the moon, and a warmer one under the low sun.
                float2 ahead = normalize(v.xz + float2(1e-5, 0));
                float glint = smoothstep(.62, .92, ns(float2(i.w.x * 2.1 + _Now * .5, i.w.z * 2.1 - _Now * .35)) * .7 + ns(i.w.xz * 7. + _Now) * .4);
                float open_ = smoothstep(6., 30., d) * (1. - above);
                // Near the eye the low sun and the moon lie on the water itself, broken by its waves.
                float3 bent = RippleAt(i.w.xz);
                float2 rough = bent.yz + (SEA_TEX(_SeaNet, i.w.xz * .29 + _Now * .013).ba
                    + SEA_TEX(_SeaNet, i.w.xz * .17 - _Now * .009).ab - 1.) * .13;
                float3 mirrored = reflect(v, normalize(float3(-rough.x, 1., -rough.y)));
                float near_ = (1. - smoothstep(20., 60., d)) * (1. - above) * step(.5, _Quality);
                if (_MoonDisc.w > .01)
                {
                    float path = pow(saturate(dot(ahead, normalize(_MoonDisc.xz))), 160.);
                    done += float3(.55, .66, .85) * path * (.12 + glint) * _MoonDisc.w * open_;
                    done += float3(.70, .80, 1.) * pow(saturate(dot(mirrored, normalize(_MoonDisc.xyz))), 260.) * _MoonDisc.w * near_;
                }
                if (_SunDisc.w > .01)
                {
                    float path = pow(saturate(dot(ahead, normalize(_SunDisc.xz))), 90.);
                    done += float3(.50, .36, .22) * path * glint * _SunDisc.w * open_ * sea;
                    done += float3(.70, .50, .30) * pow(saturate(dot(mirrored, normalize(_SunDisc.xyz))), 220.) * _SunDisc.w * near_;
                }
                return float4(done, 1);
            }
            ENDHLSL
        }
    }
}
