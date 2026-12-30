// after Shadeland (MIT), water/spray.js
// Splashes on rock, droplets off the breaking roll, the wet patch a splash leaves and the foam that
// runs back down it. Land/Spray.cs lists the places; all the moving is here.
Shader "Wildbrush/Spray"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            // Paint over what is there; colours come already multiplied by their cover.
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE
            #include "../Air.hlsl"
            #include "Swash.hlsl"

            float4 _SprayLamp; // lighthouse x, z, the way of its beam
            float _Beacon;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 corner : TEXCOORD0; float4 seed : TEXCOORD1; float4 rest : TEXCOORD2; };
            struct V
            {
                float4 cs : SV_POSITION;
                float3 w : TEXCOORD0;
                float4 q : TEXCOORD1; // on the shape, and kind
                float4 look : TEXCOORD2; // seed, age, height (m), cover
            };

            float SprayLate(float2 p, float off, float n)
            {
                return (ns(p / 6. + float2(n * 13.1, n * 5.7)) - .5) * 1.8 * smoothstep(0., 3.5, off) / SEA_PACE;
            }

            // The same as SeaSurface.Strike in World/SeaSurface.cs: x the wave, y seconds since, z power.
            float3 SprayHit(float2 p, float off, float exposure)
            {
                float phase = SeaClock(p, _Now) + off / SEA_PACE;
                float n = floor(phase);
                float late = SprayLate(p, off, n);
                if (phase < n + late) { n -= 1.; late = SprayLate(p, off, n); }
                else if (phase >= n + 1. + SprayLate(p, off, n + 1.)) { n += 1.; late = SprayLate(p, off, n); }
                float power = min(SeaStrength(n) * exposure, 1.15) * smoothstep(.1, .6, exposure)
                    * lerp(.5, 1., smoothstep(.36, .60, ns(p / 13. + float2(n * 3.7, n * 9.2))));
                return float3(n, (phase - n - late) * SEA_PERIOD, power);
            }

            float Dice(float a, float b) { return ns(float2(floor(a), floor(b))); }

            // As a point, but with the depth of one a little nearer, so ledges do not slice the shapes.
            float4 Toward(float3 p, float bias)
            {
                float4 c = TransformWorldToHClip(p);
                float4 near_ = TransformWorldToHClip(p + normalize(_WorldSpaceCameraPos - p) * bias);
                c.z = near_.z / near_.w * c.w;
                return c;
            }

            // One drop: a quad facing the eye, its tail drawn out against the way it flies.
            V Speck(A a, float3 p, float3 velocity, float radius, float cover)
            {
                V o;
                float3 eye = _WorldSpaceCameraPos - p;
                float d = max(length(eye), 1e-3);
                eye /= d;
                float3 flying = velocity - eye * dot(velocity, eye);
                float speed = length(flying);
                float3 along = speed > 1e-3 ? flying / speed : float3(0., 1., 0.);
                float3 across = normalize(cross(along, eye));
                // Never thinner than a pixel or so: fainter instead, so that nothing sparkles.
                float wide = max(radius, d * .0012);
                float tail = min(speed * .025 / wide, 4.);
                float2 q = float2(a.corner.x * 1.3, a.corner.y > 0. ? 1.3 : -(1.3 + tail));
                float3 at = p + (across * q.x + along * q.y) * wide;
                o.cs = Toward(at, .45);
                o.w = at;
                o.q = float4(q, a.corner.z, tail);
                o.look = float4(0., 0., 0., cover * saturate(radius / wide));
                return o;
            }

            V Vert(A a)
            {
                V o;
                o.cs = float4(0., 0., -2., 1.); // nothing to draw
                o.w = a.p.xyz;
                o.q = float4(0., 0., a.corner.z, 0.);
                o.look = float4(0., 0., 0., 0.);
                float kind = a.corner.z, number = a.corner.w;
                float2 n = a.n.xz, side = float2(-n.y, n.x), foot = a.p.xz;
                float3 right = normalize(cross(-UNITY_MATRIX_V[2].xyz, float3(0., 1., 0.)));

                if (kind > 3.5)
                {
                    // Thrown off the crest line while it runs the last three metres to the beach.
                    float exposure = a.rest.y;
                    float phase = SeaClock(foot, _Now), k = floor(phase + .5), seconds = (phase - k) * SEA_PERIOD;
                    float h1 = Dice(number * 3. + k * 11., a.seed.x * 977.), h2 = Dice(a.seed.x * 613. + k, number * 5.), h3 = Dice(k * 7. + number, a.seed.x * 331.);
                    float off = 3. * h1, born = -off / 2.5, age = seconds - born;
                    float open = smoothstep(.4, .85, exposure) * step(h3, .7);
                    if (age < 0. || age > .9 || open < .02) return o;
                    float2 xz = foot + n * off + side * (h2 - .5) * 3.4;
                    float3 v = float3(-n.x * 1.6, 1.1 + 1.7 * h3, -n.y * 1.6);
                    float3 p = float3(xz.x, -.78 + .3, xz.y) + v * age - float3(0., 4.9 * age * age, 0.);
                    return Speck(a, p, v - float3(0., 9.8 * age, 0.), lerp(.018, .045, h2 * h2), open * smoothstep(0., .06, age));
                }

                float3 hit = SprayHit(foot - (kind > 2.5 ? float2(0., 0.) : foot - a.rest.zw), a.seed.y, a.rest.y);
                float k = hit.x, power = hit.z;
                // One of each stretch takes the blow and throws the tall fan; the rest run low, a little later.
                float away = abs(a.seed.z - floor(Dice(k, a.rest.x) * a.seed.w));
                float age = hit.y - .12 * min(away, 3.);
                float tall = a.n.y * lerp(.7, 1., power) * (away < .5 ? 1. : lerp(.35, .65, Dice(k, a.seed.x * 57.)));
                float apex = .45 + .1 * sqrt(max(tall, 0.));
                if (power < .22 || tall < .12) return o;
                // Slow machines see only the tall ones.
                if (_Quality < 1.5 && away >= .5) return o;

                if (kind > 2.5)
                {
                    float h1 = Dice(number * 3. + k * 11., a.seed.x * 977.), h2 = Dice(a.seed.x * 613. + k, number * 5.), h3 = Dice(k * 7. + number, a.seed.x * 331.);
                    float t = age - apex * (.28 + .45 * h1);
                    // Low splashes only spit a few.
                    if (t <= 0. || number >= 5. + 45. * saturate(tall - .25)) return o;
                    float lead = floor(number / 5.), rank = number - lead * 5.;
                    float d1 = Dice(lead * 9. + k * 3., a.seed.x * 271.), d2 = Dice(a.seed.x * 149. + k, lead * 13.), d3 = Dice(k + lead * 17., a.seed.x * 83.);
                    // The pull that lets the sheet reach its height in `apex` seconds, so drops and sheet fly together.
                    float top = tall * lerp(.55, 1.3, d1) * (1. - rank * .11) * (.85 + .3 * h2), pull = 2. * tall / (apex * apex);
                    float up = sqrt(2. * pull * top), flight = 2. * up / pull;
                    if (t > flight * 1.05) return o;
                    float2 out_ = (n * (.25 + .9 * d3) + side * ((d2 - .5) * 1.3 + (h3 - .5) * .4)) * tall / apex;
                    float3 v = float3(out_.x, up, out_.y);
                    float3 p = float3(foot.x + n.x * .3, -.78, foot.y + n.y * .3) + v * t - float3(0., .5 * pull * t * t, 0.);
                    p.xz += side * (h1 - .5) * .6;
                    float radius = lerp(.022, .09, h2 * h2 * h2) * (1. - .45 * t / flight);
                    return Speck(a, p, v - float3(0., pull * t, 0.), radius, smoothstep(.06, .2, t) * (1. - smoothstep(.85, 1.05, t / flight)));
                }

                float x = a.corner.x, y = a.corner.y;
                float level = -.78 + max(0., SeaHeight(foot, _Now, 1., 1.));
                if (kind > 1.5)
                {
                    // The wet patch: it stays a while on the rock, drying from the top down.
                    float since = age - apex * .6;
                    if (since <= 0.) return o;
                    float high = tall * .75;
                    float3 p = float3(foot.x + n.x * .1, -.78 + lerp(-.15, high, y), foot.y + n.y * .1);
                    o.w = p;
                    o.q = float4(x, y, kind, high);
                    o.look = float4(a.seed.x + k * .37, since, tall, 1.);
                    o.cs = Toward(p, .4);
                    return o;
                }

                if (kind > .5)
                {
                    // It spreads outward as the water falls back into the sea, and thins away.
                    float since = age - apex * 1.3;
                    if (since <= 0. || since > 3.2) return o;
                    float reach = (.35 + .5 * tall) * (1. + .35 * since);
                    float2 xz = foot + n * (y * reach - .1) + side * x * .25 * since;
                    float3 p = float3(xz.x, -.78 + SeaHeight(xz, _Now, 1., 1.) + .06, xz.y);
                    o.w = p;
                    o.q = float4(x, y, kind, reach);
                    o.look = float4(a.seed.x * 9. + k * .37, since, tall, 1.);
                    o.cs = Toward(p, .4);
                    return o;
                }

                float t = (age - number * .16) / apex;
                tall *= number < .5 ? 1. : .6;
                if (t <= 0. || t >= 2.2 || tall < .12) return o;
                float up_ = lerp(-.45 / tall, 1.26, y);
                // The fan opens toward both sides of the picture on its way up, so it does not vanish seen along the coast.
                float2 xz = foot + n * (.08 + .2 * number) + right.xz * x * .3 * tall * saturate(up_);
                float3 p2 = float3(xz.x, level, xz.y) + normalize(float3(n.x * .3, 1., n.y * .3)) * up_ * tall;
                o.w = p2;
                o.q = float4(dot(xz - a.rest.zw, right.xz) / tall, up_, kind, x);
                o.look = float4(Dice(k + number * 17., a.seed.x * 63.) * 7. + a.seed.x, t, tall, 1.);
                o.cs = Toward(p2, .45);
                return o;
            }

            // How high the untorn water stands at x: tongues of uneven height on a broad body.
            float Tongues(float x, float s, float ends)
            {
                float rise = max(SeaNet(float2(x * .5 + s, s * .37), .5).b - .4, 0.) * 2.6;
                float tip = SeaNet(float2(x * .95 - s, s * .61), .95).a;
                return (.38 + min(rise, 1.) * (.3 + .4 * smoothstep(.35, .7, tip))) * saturate(1.1 - x * x * 1.4) * saturate(4. - 4. * ends * ends) - .06;
            }

            // Drops thrown off the edge, one to a cell of `size` metres: x cover, y its sunlit side.
            float2 Spatter(float2 p, float size, float busy, float px)
            {
                float2 g = p / size, id = floor(g);
                float h = Hash21(int2(id)), h2 = Hash21(int2(id) + int2(31, 57));
                float2 v = g - id - .5 - (float2(h, h2) - .5) * .36;
                float radius = .3 * smoothstep(0., .5, busy - h2) * (.35 + .65 * h);
                float cover = saturate((radius - length(v * float2(1.1, .75))) * size / px + .5) * step(.02, radius);
                return float2(cover, saturate((radius * .9 - length(v - float2(-.55, .83) * radius * .4)) * size / px + .5));
            }

            float4 Frag(V i) : SV_Target
            {
                float3 v = i.w - _WorldSpaceCameraPos;
                float d = length(v);
                v /= d;
                SeaLook(d);
                float kind = i.q.z, seed = i.look.x, t = i.look.y, tall = i.look.z;
                float3 white = float3(.985, .975, .96), shade = float3(.74, .82, .93);
                float3 c = white;
                float cover = 0.;
                float px = max(d * .0012, .004);

                if (kind > 2.5)
                {
                    // A round head with a tail; lit toward the sun.
                    float2 q = i.q.xy;
                    float back = max(-q.y, 0.), tail = i.q.w, taper = 1. - back / (1. + tail);
                    float r = q.y > 0. ? length(q) - 1. : length(float2(q.x, back / (1. + tail))) - 1. + .35 * (1. - taper) * tail * abs(q.x);
                    cover = smoothstep(.25, -.25, r) * i.look.w;
                    c = lerp(shade, white, smoothstep(-.1, .1, .9 - length(q - float2(-.3, .45))));
                }
                else if (kind > 1.5)
                {
                    float x = i.q.x, y = i.q.y, high = i.q.w;
                    float2 p = float2(x * 3.2 + seed * 7., y * high);
                    float ragged = SeaNet(p * .31, .31).b;
                    float edge = saturate(1.6 - x * x * 1.9) * smoothstep(.0, .25, y + .1);
                    // Dark where the water was; the top dries first.
                    float wet = smoothstep(.02, .2, edge * (1. - smoothstep(.3, 1., y + (ragged - .5) * 1.3 + t * .16))) * (1. - smoothstep(1.6, 4.4, t));
                    // Foam running back down in rivulets that split.
                    float2 flow = float2(x * 2.1 + seed, (y * high + t * .7) * .22);
                    float line_ = SeaNet(flow, 1.).r;
                    float run = smoothstep(.13, .03, line_) * smoothstep(.40, .60, SeaNet(flow * float2(.6, 2.3), 1.4).a)
                        * smoothstep(0., .25, t) * (1. - smoothstep(1.0, 2.2, t)) * edge * (1. - smoothstep(.45, .85, y));
                    float a_ = wet * .34;
                    float3 foam_ = Fogged(lerp(float3(.80, .87, .94), white, .5), i.w);
                    float3 dark = Fogged(float3(.13, .12, .22), i.w);
                    return float4(dark * a_ * (1. - run * .8) + foam_ * run * .8, a_ + run * .8 - a_ * run * .8);
                }
                else if (kind > .5)
                {
                    float x = i.q.x, y = i.q.y, age = t / 3.2;
                    float2 p = i.w.xz;
                    float2 bend = float2(ns(p * 2.3 + seed), ns(p * 2.3 + seed + 7.)) - .5;
                    float2 net = SeaNet(p * .55 + bend * .3 + (ns(p * 6.) - .5) * .05 + seed, .55).rg * .5;
                    float patch_ = SeaNet(p * .31 - seed, .31).b;
                    // Thick against the rock, lace further out, torn to nothing at the end.
                    float body = smoothstep(.2, -.2, y - .34 + age * .3 - (patch_ - .5) * .9);
                    float lace = saturate((.075 * (1. - y) * (1. - age) - net.x) * .55 / px + .5) * step(.001, 1. - age);
                    float edge = smoothstep(1., .65, abs(x) + (patch_ - .5) * .6) * smoothstep(1., .7, y + (patch_ - .5) * .5);
                    cover = max(body, lace) * edge * smoothstep(0., .25, t) * (1. - smoothstep(.45, 1., age)) * .6;
                    c = lerp(shade, white, smoothstep(.35, .6, SeaNet(p * 1.6 + seed, 1.6).a));
                }
                else
                {
                    // All water flies its own parabola: it rises out of the sea, slows, spreads and falls back.
                    float u = t - 1.;
                    float2 q = float2(i.q.x / (1. + .3 * u), (i.q.y + u * u) / (1. + .5 * u));
                    q.x /= 1. + .35 * max(q.y, 0.);
                    float2 p = q * tall;
                    p += (SeaNet(p * .14 + seed, .14).ba - .5) * .5 * saturate(p.y);
                    float loose = smoothstep(.9, 2., t);
                    float inside_ = (Tongues(q.x, seed * .13, i.q.w) - q.y) * tall * .5 - loose * tall * .22;
                    // Fingers on the edge and finer ones on those, all drawn out along the flight.
                    inside_ += (SeaNet(p * float2(1.1, .38) + seed, 1.1).b - .5) * .32 + (SeaNet(p * float2(3.4, 1.2) - seed, 3.4).a - .5) * .11;
                    // It is thrown apart into threads, more of them as it falls.
                    float holes = SeaNet(p * float2(.75, .33) - seed * 1.7, .75).b * .6 + SeaNet(p * float2(2.3, .9) + seed, 2.3).a * .4;
                    float open = smoothstep(.02, .4, i.q.y + loose * .4);
                    inside_ = min(inside_, (holes - lerp(.10, .39, open)) * .5);
                    // A ragged fringe joins it to the sea from the first moment to the last.
                    float hem = (.1 + .25 * SeaNet(float2(i.q.x * tall * .2 + seed, seed), .2).a) * smoothstep(0., .25, t) * smoothstep(2., 1.2, t)
                        * saturate(1.3 - i.q.x * i.q.x) * saturate(4. - 4. * i.q.w * i.q.w) - i.q.y * tall;
                    inside_ = max(inside_, hem);
                    cover = saturate(inside_ / max(px * 2., .025) + .5);
                    float busy = smoothstep(.40, .66, SeaNet(p * .4 + seed, .4).b) * saturate(1. + inside_ * 3.) * (.4 + .6 * loose + .4);
                    float2 drop = Spatter(p + seed * 3., .085, busy, px);
                    float2 speck = Spatter(p.yx + seed * 5., .036, busy, px);
                    // Broad blue-grey planes away from the sun, broken by strokes along the flight.
                    float relief = (SeaNet(p * float2(1.7, .45) - seed * 3., 1.7).a - .47) * 1.6 + (SeaNet(p * float2(4., 1.1), 4.).b - .5) * .8 - q.x * _SunWay.x * .2;
                    c = lerp(white, float3(.87, .915, .96), smoothstep(.06, .14, relief));
                    c = lerp(c, shade, smoothstep(.28, .36, relief));
                    float bead = max(drop.x, speck.x);
                    c = lerp(c, lerp(shade, white, max(drop.y, speck.y)), bead * (1. - cover));
                    cover = max(cover, bead);
                    // A soft white heart, so the fan still reads as one from far off, where the threads blur away.
                    float heart = saturate(1. - q.x * q.x * 1.8) * smoothstep(1.1, .35, q.y) * smoothstep(-.05, .1, i.q.y)
                        * smoothstep(0., .25, t) * (1. - smoothstep(1.1, 2., t)) * (.5 + .5 * smoothstep(8., 20., d)) * .8;
                    c = lerp(c, white, heart * (1. - cover));
                    cover = max(cover, heart * (.7 + .6 * holes));
                    // The lowest hand's breadth breaks up in dry strokes over the foam on the sea.
                    cover *= smoothstep(-.02, .08, i.q.y * tall - .02 + (holes - .47) * .5) * (1. - smoothstep(1.7, 2.2, t)) * .95;
                }
                if (cover < .01) discard;
                // Pale rose by evening, blue-white at night: the colour of the low sky lies on it.
                float3 sky = AirAt(AirX(v), .12);
                c = lerp(c, sky * 1.08, .28);
                c = Fogged(c, i.w);
                // The lighthouse's beam lights it as it passes.
                if (_Beacon > .01 && dot(_SprayLamp.zw, _SprayLamp.zw) > .5)
                {
                    float2 from = i.w.xz - _SprayLamp.xy;
                    float away = length(from);
                    float along = abs(dot(from / max(away, 1.), _SprayLamp.zw));
                    c = lerp(c, float3(1., .92, .72), _Beacon * pow(saturate(along), 60.) * saturate(1. - away / 46.) * .8);
                }
                return float4(c * cover, cover);
            }
            ENDHLSL
        }
    }
}
