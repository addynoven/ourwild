// after Shadeland (MIT), water/swash.js and water/water.js
#ifndef WILDBRUSH_SEA_SWASH
#define WILDBRUSH_SEA_SWASH

// The water's file. The waves: the swell, the breakers that rise, lean and run up the sand, each
// one different, and the sand they leave wet. World/SeaSurface.cs has the same height formula;
// change both together. Also read by tools/look/sea.html, so only what GLSL can follow.

#include "Caustics.hlsl"

#define SEA_PERIOD 5.4
// Metres a crest covers in one period (2.5 m/s).
#define SEA_PACE 13.5
#define SEA_BREAKER .38
// Height a strong wave climbs above the still sea, and how steep the beach is (WorldData.Height).
#define SEA_RUNUP .22
#define SEA_SLOPE .085

// 0 to 1, how much the waves reach a spot. Far out the openness picture is not filled in.
float SeaExposure(float2 p, float shore) { return lerp(Openness(p), 1., smoothstep(10., 15., shore)); }

// Heavy (odd) and light waves take turns.
float SeaStrength(float k)
{
    float r = Hash21(int2(int(k), 91));
    return k - 2. * floor(k * .5) > .5 ? .85 + .30 * r : .45 + .40 * r * r;
}

// The wave now owning a stretch of beach, in periods. Waves come at uneven intervals, and not at
// the same moment everywhere.
float SeaClock(float2 p, float time)
{
    float beat = time / SEA_PERIOD + .20 * sin(p.x * .045 + p.y * .054) + .10 * sin(p.y * .075 - p.x * .110);
    return beat - .10 * cos(3.14159265 * (beat - .22)) - .045 * cos(2.32 * beat);
}

// Share of the full climb x periods after a front crossed the waterline: up fast, a pause, back.
float Excursion(float x)
{
    if (x < .44) return 1. - pow(max(1. - x / .44, 0.), 2.2);
    float down = 1. - pow(max(x - .50, 0.) / .36, 1.7);
    float h = saturate(.5 + (down + .35) / .3);
    return lerp(-.35, down, h) + .15 * h * (1. - h);
}

// How far wave k runs up the sand here (m along the ground).
float SeaRun(float k, float2 p, float exposure)
{
    return SEA_RUNUP / SEA_SLOPE * exposure * (.45 + .6 * SeaStrength(k)) * (.55 + .9 * ns(p / 9. + float2(k * 7.31, k * 3.17)));
}

// Metres out from the still waterline where a front of this age stands; negative up the beach.
float FrontAt(float age, float run)
{
    if (age >= 0.) return -run * Excursion(age);
    float ease = max(age + .15, 0.) / .15;
    return -age * SEA_PACE + (SEA_PACE - run * 5.) * age * ease * ease;
}

// The wave coming in: x metres out where its crest line runs, y its strength here.
float2 SeaCrest(float2 p, float exposure, float k, float x)
{
    float next = k + 1.;
    float at = FrontAt(x - 1., SeaRun(next, p, exposure));
    at += (ns(p / 6. + float2(next * 13.1, next * 5.7)) - .5) * 1.8 * smoothstep(0., 3.5, at);
    float power = min(SeaStrength(next) * exposure, 1.15) * smoothstep(.1, .6, exposure)
        * lerp(.5, 1., smoothstep(.36, .60, ns(p / 13. + float2(next * 3.7, next * 9.2))));
    return float2(at, power);
}

// Height a breaker adds (m): a hump that steepens toward the beach, stands a few metres out and
// falls into the swash at the waterline. crest.x, crest.y from SeaCrest.
float CrestLift(float shore, float2 crest)
{
    float far = clamp(17. * crest.y, 6., .92 * SEA_PACE);
    float env = smoothstep(far, far * .6, crest.x) * smoothstep(0., 1.3, crest.x);
    float d = shore - crest.x;
    float face = lerp(.7, 1.8, smoothstep(.5, 7., crest.x));
    float shape = d < 0. ? 1. - smoothstep(0., face, -d) : exp(-d / 2.2);
    return SEA_BREAKER * crest.y * env * shape;
}

// The swell of the open sea: x height, yz slope. Calm in the shallows.
float3 SeaSwell(float2 p, float shore, float exposure, float time)
{
    float amp = smoothstep(3., 15., shore) * lerp(.45, 1., exposure);
    float3 sum = float3(0., 0., 0.);
    if (amp <= 0.) return sum;
    for (int i = 0; i < 4; i++)
    {
        float4 wave = i == 0 ? float4(.80, .60, 17., .085) : i == 1 ? float4(.97, -.24, 11., .055)
            : i == 2 ? float4(.35, .94, 7.3, .035) : float4(-.55, .83, 4.6, .018);
        float k = 6.2831853 / wave.z;
        float a = dot(p, wave.xy) * k - time * sqrt(9.8 * k) * .55 + float(i) * 1.7;
        sum += float3(sin(a), wave.xy * (k * cos(a))) * wave.w;
    }
    return sum * amp;
}

// Metres the sea's surface stands above the still level. near_ fades the swell and breakers where
// the mesh is too coarse to carry them; 1 gives the true height.
float SeaHeight(float2 p, float time, float swellNear, float crestNear)
{
    if (_HasSea < .5) return 0.;
    float shore = Shore(p);
    if (shore < -1.) return 0.;
    float exposure = SeaExposure(p, shore);
    float phase = SeaClock(p, time), k = floor(phase);
    float h = SeaSwell(p, shore, exposure, time).x * swellNear;
    if (shore < 16.) h += CrestLift(shore, SeaCrest(p, exposure, k, phase - k)) * smoothstep(-.4, 1., shore) * crestNear;
    return h;
}

// The lace: threads of the net texture, w metres wide, seen with pixels px metres across.
float SeaThread(float off, float wide, float px) { return saturate((wide - off) / max(px, .015) + .5) * saturate(wide / .012); }

// Soft bubbles, one to a cell of size metres; busy 0 to 1 is how many cells have one. Gone where
// they would be smaller than a pixel.
float SeaBeads(float2 p, float size, float busy, float px)
{
    float2 g = p / size, id = floor(g);
    float h = Hash21(int2(id)), h2 = Hash21(int2(id) + int2(31, 57));
    float2 off = g - id - .5 - (float2(h, h2) - .5) * .4;
    float radius = .3 * step(h2, busy) * (.4 + .6 * h);
    float away = length(off);
    // A thin wall, brighter than what is inside it.
    float wall = .4 + .6 * smoothstep(radius * .4, radius * .85, away);
    return saturate((radius - away) * size / px + .5) * wall * step(.02, radius) * saturate(size / px * .3 - .3);
}

// One front and the lace it drags: x how much foam, y how thick it is.
float2 SeaFront(float2 p, float2 seaward, float coord, float front, float age, float k, float strength, float px)
{
    float behind = coord - front;
    float2 none = float2(0., 0.);
    if (age > 1.2 || behind < -.25 || behind > 4.5) return none;
    // The net opens while the wave climbs and is carried back with the draining water.
    float2 q = p - seaward * (front * .75);
    float4 wear = SeaNet(q * .071 + float2(k * .37, k * .61), .071);
    float lobe = (wear.b - .5) * .55 + (ns(q * 2.3) - .5) * .18;
    behind += lobe;
    if (behind < 0.) return none;
    float fresh = 1. - smoothstep(.35, 1.05, age);
    float lip = (.08 + .40 * saturate(strength) * wear.a) * (.35 + .65 * fresh);
    // Heaped here, a mere thread there.
    float heap = ns(q * 1.1 + k * 3.7) * .7 + ns(q * 3.6 - k) * .3;
    lip *= .15 + 2.8 * heap * heap * heap + .5 * heap;
    float roll = 1. - smoothstep(lip * .35, lip, behind);
    // Small holes, where the pixels are fine enough to show them.
    float holes = smoothstep(.56, .74, ns(q * 7.5 + k)) * .7 + smoothstep(.62, .78, ns(q * 17. - k)) * .5;
    roll *= 1. - saturate(holes) * saturate(1.5 - px * 18.) * smoothstep(.01, .06, behind);
    float reach = 1.3 + 1.6 * strength;
    float edge = saturate(behind / reach);
    // The edge is torn here and there, never one long stroke.
    float cover = roll * smoothstep(-.05, .2, fresh + .25 * wear.a - .1) * (.3 + .7 * smoothstep(.30, .56, ns(q * 2.1 - k * 1.3)));
    if (_Quality > .5 && edge < 1.)
    {
        // Bent out of their straight cells, or the threads read as cracks.
        float2 bend = float2(ns(q * 1.9), ns(q * 1.9 + 7.3)) - .5;
        bend = bend * .11 + (float2(ns(q * 5.5), ns(q * 5.5 + 3.1)) - .5) * .035;
        float2 net = SeaNet(q * .23 + float2(k * .19, k * .73) + (wear.ba - .5) * .09 + bend, .23).rg * .5;
        float thin = (1. - edge) * (.35 + .65 * fresh);
        float swells = .25 + 1.5 * ns(q * 2.7 + k);
        float large = SeaThread(net.x, (.115 * thin * thin + .014 * thin) * swells, px * .23);
        float small = SeaThread(net.y, .055 * (1. - smoothstep(.0, .55, edge)) * fresh, px * .3);
        // Late in its life the net tears into pieces.
        float torn = smoothstep(.30, .46, SeaNet(q * .14 - float2(k * .53, 0.), .14).b - .30 * age + .14 * (1. - edge));
        cover = max(cover, max(large, small * .8) * torn * (1. - edge * .5) * .82);
    }
    else cover = max(cover, (1. - edge) * .25 * fresh);
    // Bubbles left just behind the lip.
    float near_ = (1. - smoothstep(lip, lip + .5, behind)) * fresh;
    if (_Quality > .5 && near_ > 0.)
        cover = max(cover, max(SeaBeads(q, .12, near_ * heap * heap, px), SeaBeads(q.yx + 3.7, .065, near_ * .6, px)) * .8);
    return float2(cover, lerp(.35, 1., roll * fresh + .4 * (1. - edge)));
}

// All the foam at p, on the water or on the sand: x cover, y thickness. coord: metres out from the
// still waterline, ragged.
float2 SeaFoam(float2 p, float2 seaward, float coord, float exposure, float px, float time)
{
    float2 foam = float2(0., 0.);
    if (coord > 15. || exposure < .02) return foam;
    float phase = SeaClock(p, time), k = floor(phase), x = phase - k;
    for (int j = 0; j < 2; j++)
    {
        float index = k - float(j), age = x + float(j);
        float2 f = SeaFront(p, seaward, coord, FrontAt(age, SeaRun(index, p, exposure)), age, index,
            SeaStrength(index) * exposure, px);
        if (f.x > foam.x) foam = f;
    }
    // The wave on its way: broken dashes on the crest that close up and turn white as it breaks.
    float2 crest = SeaCrest(p, exposure, k, x);
    float d = coord - crest.x;
    if (d > -.5 && d < 2.5 && crest.x < 8.)
    {
        float rise = smoothstep(9., 4., crest.x) * saturate(crest.y * 1.3);
        float4 n = SeaNet(p * .11 + float2(k * .71, k * .29), .11);
        float dash = smoothstep(.56 - .34 * rise, .64 - .28 * rise, n.a * .6 + n.b * .4);
        float wide = .14 + .75 * rise * n.b;
        float lip = (1. - smoothstep(wide * .5, wide, abs(d - wide * .4 + (ns(p * 2.7) - .5) * .25))) * dash * smoothstep(.2, .6, rise);
        float2 net = SeaNet(p * .23 + float2(k * .41, 0.), .23).rg * .5;
        float trail = _Quality > .5 ? SeaThread(net.x, .06 * (1. - saturate(d / 2.3)), px * .23) * smoothstep(4., 1.5, crest.x) * step(0., d) * dash : 0.;
        float white = max(lip, trail * .8) * saturate(crest.y * 1.8);
        if (white > foam.x) foam = float2(white, .8);
    }
    return foam;
}

float3 SeaFoamColor(float thick)
{
    return lerp(float3(.79, .78, .84), float3(1., .97, .95), smoothstep(.15, .85, thick));
}

// The foam takes the colour of the low sky.
float3 SeaFoamLit(float thick, float3 v) { return lerp(SeaFoamColor(thick), saturate(AirAt(AirX(v), .1) * 1.2), .3); }

// The thin water at the edge, over wet sand: the same from the sea's side and the sand's, so no
// line shows between them. under: metres inside the water's edge.
float3 SeaFilm(float3 wetSand, float3 sky, float2 p, float under, float graze, float d)
{
    float3 c = lerp(wetSand, lerp(float3(.53, .60, .66), sky, .25 + .45 * graze), saturate(.18 + under * .22) * .8);
    return c + CausticsAt(p, .1 + saturate(under * .2) * .3, d) * .55;
}

// The beach's sand as the ground paints it (Air.hlsl's GroundColor).
float3 SeaSand(float2 p)
{
    float2 q = float2(p.x, -p.y);
    float3 sand = lerp(float3(.62, .48, .46), float3(.93, .73, .54), smoothstep(.25, .7, fb(q * float2(.35, .9) + 3.)));
    // At the water's edge it is the ground's darker strip.
    sand = lerp(float3(.66, .52, .50), sand, .03);
    return sand * (1. + (ns(float2(q.x * .7 + ns(q * .2) * 3., q.y * 3.)) - .5) * .16);
}

// The waves running up the sand: called in Ground.shader near the sea. Wet sand that dries behind
// each wave, the thin film, its foam and the light in it.
float3 SwashOver(float3 c, float3 w, float shore)
{
    if (_HasSea < .5 || shore > 1.5 || shore < -6. || w.y > .4) return c;
    float2 p = w.xz;
    float exposure = Openness(p);
    if (exposure < .02) return c;
    float3 v = w - _WorldSpaceCameraPos;
    float d = length(v);
    v /= max(d, 1e-4);
    SeaLook(d);
    float phase = SeaClock(p, _Now), k = floor(phase), x = phase - k;
    float run0 = SeaRun(k, p, exposure), run1 = SeaRun(k - 1., p, exposure), run2 = SeaRun(k - 2., p, exposure);
    float coord = shore + (ns(p * .55) - .5) * .55 + (ns(p * 1.9) - .5) * .18;
    // Highest reach of the last three waves, the older ones drying out.
    float top = x < .44 ? max(run0 * Excursion(x), 0.) : run0;
    float w0 = smoothstep(-.12, .12, coord + top);
    float w1 = smoothstep(-.2 - .3 * x, .2 + .3 * x, coord + run1);
    float w2 = smoothstep(-.6, .6, coord + run2);
    float wet = max(w0, max(w1 * lerp(1., .55, x), w2 * .55 * (1. - x)));
    wet = max(wet, smoothstep(-.7, .1, coord));
    // Wet sand is the beach's sand, a little darker and cooler, smooth, with the sky faintly in it.
    float3 sky = AirAt(AirX(v), abs(v.y) * .6 + .06);
    float graze = 1. - saturate(-v.y);
    c = lerp(c, lerp(lerp(SeaSand(p), float3(.82, .63, .50), .4) * float3(.91, .90, .97), sky, .14 + .28 * graze * graze), wet * .9);
    // A mirror film on the freshest sand, fading as it soaks in.
    float edge = min(min(FrontAt(x, run0), FrontAt(x + 1., run1)), FrontAt(x - 1., SeaRun(k + 1., p, exposure)));
    float under = coord - edge;
    float sheen = w0 * (1. - smoothstep(.5, .95, x)) * .5 + w1 * .2 * (1. - x);
    c = lerp(c, sky, saturate(sheen * (.25 + .75 * graze * graze)) * (1. - Above() * .7));
    // The sand right at the still waterline never dries.
    under = max(under, coord + .25);
    float film = smoothstep(-.04, .12, under);
    if (film > 0.)
    {
        c = lerp(c, SeaFilm(c, sky, p, under, graze, d), film);
    }
    float2 foam = SeaFoam(p, Seaward(p), coord, exposure, SeaPixel, _Now);
    // Only where the water has been; the foam casts a little shade under its front.
    float there = smoothstep(-.1, .1, under);
    c *= 1. - .14 * foam.x * (1. - there);
    c = lerp(c, SeaFoamLit(foam.y, v), saturate(foam.x * there) * .9);
    // What the last wave left at its highest reach: a thin, broken line of old foam and fine
    // bubbles, fading as the sand drinks it.
    float old = smoothstep(.40, .55, x) * (1. - smoothstep(.55, 1., x)) * (1. - Above());
    float left = 0.;
    if (old > 0.)
    {
        float line0 = coord + run1 + (ns(p * 1.3 + k * 5.1) - .5) * .35 + (ns(p * 5.3) - .5) * .09;
        float thread_ = saturate((.002 + .013 * ns(p * 2.3 + k) - abs(line0)) / max(SeaPixel, .008) + .5)
            * smoothstep(.48, .68, ns(p * .9 + float2(k * 3.3, k * 1.7)));
        float near_ = 1. - smoothstep(.03, .2, abs(line0));
        float beads = max(SeaBeads(p, .07, near_ * .28, SeaPixel), SeaBeads(p.yx + 5.3, .035, near_ * .35, SeaPixel));
        left = max(thread_ * .5, beads * .5) * old;
        c = lerp(c, SeaFoamLit(.6, v), left);
    }
    // The dark foreground is for the land: it must not turn wet sand and foam to night.
    float shaded = smoothstep(11., 3., d) * _NearShade * max(wet, max(foam.x * there, left));
    return c / lerp(float3(1., 1., 1.), float3(.42, .64, .84), shaded * (.6 + .25 * foam.x * there));
}

#endif
