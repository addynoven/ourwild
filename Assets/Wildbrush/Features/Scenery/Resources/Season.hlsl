#ifndef WILDBRUSH_SEASON
#define WILDBRUSH_SEASON

// The four seasons' colours. Summer is the look there always was: with no other season about, every function
// here returns what it was given, to the last bit. Needs ns, fb, _Season, _SeasonBlend, _LightDir.
// Keep to what GLSL also reads with a few defines (no mul, casts or arrays): tools/look/seasons.html draws
// with this very file.

// The whole world's share of autumn, winter and spring; what is left is summer. _SeasonBlend (Seasons.cs's
// glide, w = 1) wins over the plain number _Season.
float3 SeasonWeights()
{
    if (_SeasonBlend.w > .5) return _SeasonBlend.xyz;
    float t = _Season - floor(_Season / 4.) * 4.;
    float3 to = float3(saturate(1. - abs(t - 1.)), saturate(1. - abs(t - 2.)), saturate(1. - abs(t - 3.)));
    return to;
}

// The same at one spot: a change runs over the land in ragged fronts, each place turning a little later
// than its neighbour.
float3 SeasonAt(float2 p)
{
    float3 whole = SeasonWeights();
    if (whole.x + whole.y + whole.z <= 0.) return float3(0., 0., 0.);
    float lag = (ns(p * .035 + float2(5., 9.)) * .7 + ns(p * .23) * .3) * .7;
    float3 here = smoothstep(lag, lag + .3, whole);
    return here / max(here.x + here.y + here.z, 1.);
}

// False all summer: the plants' extra work is skipped whole.
bool SeasonAny()
{
    float3 s = SeasonWeights();
    return s.x + s.y + s.z > 0.;
}

float SeasonTone(float3 c) { return dot(c, float3(.3, .55, .15)); }

// Deeper colour and darker darks away from summer, so the near land does not go pale.
float3 SeasonGrade(float3 c)
{
    float3 s = SeasonWeights();
    float any_ = saturate(s.x + s.y + s.z);
    if (any_ <= 0.) return c;
    float3 rich = lerp(float3(1., 1., 1.) * SeasonTone(c), c, 1. + .30 * s.x + .24 * s.y + .22 * s.z);
    rich = saturate(rich);
    return lerp(c, lerp(rich, rich * rich * (3. - 2. * rich), .30), any_);
}

// Fallen leaves and petals: one to a little cell, turned and shaped by its own number. rgb and how much.
float4 SeasonLitter(float2 p, float size, float share, float3 a, float3 b, float3 d)
{
    float2 q = p / size + float2(ns(p * 2.1), ns(p * 2.1 + 17.)) * .8;
    float2 cell = floor(q), at = q - cell - .5;
    float own = ns(cell * 7.31 + .5), pick = ns(cell * 3.17 + 41.5);
    float turn = own * 19.;
    float2 r = float2(at.x * cos(turn) - at.y * sin(turn), at.x * sin(turn) + at.y * cos(turn));
    float leaf = smoothstep(.46, .30, length(r * float2(1., 1.9)));
    float there = leaf * step(pick, share) * saturate(1.6 - fwidth(p.x) / size * 2.2);
    float3 c = own < .4 ? a : own < .7 ? b : d;
    return float4(c * (.82 + .36 * pick), there);
}

// The ground and the grass that takes its colour from it. shade: r woods, g golden meadow, b stony; inland:
// metres from the sea.
float3 SeasonGround(float3 c, float2 w, float3 shade, float inland)
{
    float3 s = SeasonAt(w);
    if (s.x + s.y + s.z <= 0.) return c;
    float2 p = float2(w.x, -w.y);
    // Only what grows changes: sand, rock and the gold of the low sun keep their colour.
    float green = smoothstep(-.02, .10, c.g - c.r) * smoothstep(1., 5., inland);
    float grows = smoothstep(1., 5., inland) * (1. - shade.b);
    float broad = fb(p * .11 + 27.), fine = fb(p * .9 + 3.), tone = SeasonTone(c);
    if (s.x > 0.)
    {
        float3 fall = lerp(float3(.42, .16, .06), float3(.66, .42, .08), smoothstep(.32, .68, broad));
        fall = lerp(fall, float3(.17, .15, .07), smoothstep(.56, .28, fine));
        fall = lerp(fall, float3(.36, .06, .08), smoothstep(.60, .78, fb(p * .23 + 61.)) * .7);
        c = lerp(c, fall * (.55 + tone * 1.6), s.x * green * .92);
        c = lerp(c, c * float3(1.25, .86, .55), s.x * grows * (1. - green) * .5);
        // Leaves lie thick under the trees and thin out in the open.
        float share = grows * max(smoothstep(.12, .55, shade.r) * .85, smoothstep(.52, .75, broad) * .28);
        float4 leaf = SeasonLitter(w, .13, share, float3(.78, .20, .05), float3(.90, .55, .07), float3(.45, .07, .09));
        c = lerp(c, leaf.rgb, leaf.a * s.x);
    }
    if (s.z > 0.)
    {
        float3 fresh = lerp(float3(.14, .38, .14), float3(.50, .66, .14), smoothstep(.30, .70, broad));
        fresh = lerp(fresh, float3(.07, .24, .16), smoothstep(.54, .30, fine));
        c = lerp(c, fresh * (.62 + tone * 1.4), s.z * green * .88);
        float share = grows * smoothstep(.46, .70, fb(p * .21 + 13.)) * .55;
        float4 bloom = SeasonLitter(w, .11, share, float3(.98, .95, .90), float3(.98, .80, .16), float3(.95, .46, .66));
        c = lerp(c, bloom.rgb, bloom.a * s.z);
    }
    if (s.y > 0.)
    {
        // Under and between the snow: dead straw and dark wet earth.
        float3 dead = lerp(float3(.22, .17, .17), float3(.56, .41, .20), smoothstep(.35, .65, fine));
        c = lerp(c, dead, s.y * grows * .85);
    }
    return c;
}

// The colour of snow: warm white where the sun lies on it, deep blue where it does not.
float3 SeasonSnowColour(float3 w, float3 n)
{
    float drift = fb(w.xz * .23 + 71.), lit = dot(n, _LightDir.xyz) - _LightDir.y;
    float3 c = lerp(float3(.36, .50, .84), float3(.90, .90, .95), saturate(.62 + lit * 2.6 + (drift - .5) * 1.7));
    c = lerp(c, float3(1., .90, .82), saturate(lit * 3.) * .6);
    c *= .93 + .14 * fb(w.xz * float2(1.7, 3.1));
    return c;
}

// How much snow lies here: on what faces up, ragged at its edges, none under water.
float SeasonSnowCover(float3 w, float up, float winter)
{
    if (winter <= 0.) return 0.;
    float ragged = (fb(w.xz * 1.1 + 5.) - .5) * .42 + (ns(w.xz * 6.) - .5) * .12;
    return winter * smoothstep(.52, .80, up + ragged) * smoothstep(-.74, -.56, w.y + ragged * .25);
}

// Snow laid over any solid thing. up: the y of its face's way out.
float3 SeasonSnow(float3 c, float3 w, float3 n, float up)
{
    float cover = SeasonSnowCover(w, up, SeasonAt(w.xz).y);
    return cover > 0. ? lerp(c, SeasonSnowColour(w, n), cover) : c;
}

// Snow on the land itself, after its own shading; wet sand by the sea stays bare.
float3 SeasonSnowGround(float3 c, float3 w, float3 n, float up, float woods, float inland)
{
    float winter = SeasonAt(w.xz).y * smoothstep(.2, 2.6, inland + (ns(w.xz * .8) - .5) * 2.);
    float cover = SeasonSnowCover(w, up, winter);
    if (cover <= 0.) return c;
    float3 snow = SeasonSnowColour(w, n) * lerp(float3(1., 1., 1.), float3(.52, .62, .92), woods);
    // Straw and stones look through where it lies thin.
    float thin = smoothstep(.66, .80, ns(w.xz * 2.7 + 9.)) * .6;
    return lerp(c, snow, cover * (1. - thin * (1. - woods)));
}

// The colour a leaf turns to. own: 0 to 1, one number a tree or bush; light: the summer leaf's brightness.
float3 SeasonAutumnLeaf(float own, float light)
{
    float3 hue = own < .28 ? float3(.98, .66, .08) : own < .52 ? float3(.92, .36, .04)
        : own < .76 ? float3(.70, .17, .05) : float3(.50, .05, .13);
    return hue * (.10 + light * 1.55);
}

// A broad-leaved tree's painted card. bark and branches are kept; its leaves turn. a: coverage, returned
// lower in winter where only fine twigs stay. uv: on the picture; above: seen from above.
float4 SeasonLeafTree(float3 c, float a, float2 uv, float own, float3 foot, float above)
{
    float3 s = SeasonAt(foot.xz);
    if (s.x + s.y + s.z <= 0.) return float4(c, a);
    // Leaves are greener than blue, or gold; the trunk and boughs are not.
    float leaf = max(smoothstep(.03, .10, c.g - c.b), smoothstep(.03, .09, c.g - c.r));
    float light = SeasonTone(c);
    float clump = ns(uv * float2(9., 20.) + own * 37.);
    float3 done = c;
    if (s.x > 0.)
    {
        float3 fall = SeasonAutumnLeaf(frac(own + (clump - .5) * .22), light);
        done = lerp(done, fall, s.x * leaf);
        // Some have already let go.
        a *= 1. - s.x * leaf * step(clump, .24 * step(.5, frac(own * 5.3)));
    }
    if (s.z > 0.)
    {
        float3 fresh = float3(.62, .90, .24) * (.12 + light * 1.5);
        float flowering = step(.62, frac(own * 3.7));
        float3 petal = frac(own * 11.3) < .5 ? float3(1., .72, .82) : float3(1., .95, .93);
        float bloom = flowering * smoothstep(.36, .52, clump);
        fresh = lerp(fresh, petal * (.45 + light * 1.1), bloom);
        done = lerp(done, fresh, s.z * leaf);
    }
    if (s.y > 0.)
    {
        // Twigs: the ridges of a stretched noise, fine and crooked.
        float2 q = uv * float2(30., 62.) + float2(ns(uv * 13.) * 2.5, 0.);
        float twig = smoothstep(.085, .03, abs(ns(q + float2(q.y * .45, 0.)) - .5));
        twig = max(twig, smoothstep(.07, .02, abs(ns(q * float2(.6, .45) - float2(q.y * .4, 0.) + 19.) - .5)));
        float keep = lerp(1., twig, s.y * leaf * (1. - above * .55));
        float3 wood = lerp(float3(.17, .12, .20), float3(.40, .28, .28), saturate(light * 1.6));
        float frost = smoothstep(.60, .76, ns(uv * float2(34., 90.) + 3.));
        wood = lerp(wood, float3(.88, .90, .98), max(frost, above * smoothstep(.45, .7, clump)));
        done = lerp(done, wood, s.y * leaf);
        a *= keep;
    }
    return float4(done, a);
}

// Conifers stay dark green; snow lies along the tops of their boughs. over: the picture's coverage a little
// higher up, so that nothing above means a top edge.
float3 SeasonPine(float3 c, float2 uv, float over, float own, float3 foot, float above)
{
    float3 s = SeasonAt(foot.xz);
    if (s.x + s.y + s.z <= 0.) return c;
    c = lerp(c, c * float3(.82, .88, .78), s.x);
    c = lerp(c, c * float3(1.05, 1.18, .88), s.z * smoothstep(.3, .9, uv.y));
    if (s.y > 0.)
    {
        float patch_ = ns(uv * float2(26., 58.) + own * 29.);
        float top = max(1. - over, above * .8);
        float snow = smoothstep(.34, .62, top * .9 + patch_ * .55 - .12) * s.y;
        c = lerp(c * float3(1., .94, 1.06), lerp(float3(.48, .60, .88), float3(.93, .93, .98), saturate(patch_ * 1.6 - .2)), snow);
    }
    return c;
}

// Bushes, ferns, flowers and grass. kind: 0 grass, 1 bush, 2 fern, 3 flowers. rgb and coverage.
float4 SeasonPlant(float3 c, float a, float2 uv, float kind, float own, float3 w)
{
    float3 s = SeasonAt(w.xz);
    if (s.x + s.y + s.z <= 0.) return float4(c, a);
    float light = SeasonTone(c);
    float speck = ns(uv * float2(17., 13.) + own * 53.);
    float3 done = c;
    if (s.x > 0.)
    {
        float3 fall = c;
        if (kind < .5) fall = lerp(c, c * float3(1.45, .95, .50), smoothstep(.15, .8, uv.y));
        else if (kind < 1.5) fall = SeasonAutumnLeaf(frac(own + (speck - .5) * .3), light);
        else if (kind < 2.5) fall = float3(.78, .40, .08) * (.10 + light * 1.5);
        else fall = c * float3(.90, .70, .48);
        done = lerp(done, fall, s.x);
        if (kind > 2.5) a *= 1. - s.x * step(speck, .55);
    }
    if (s.z > 0.)
    {
        float3 fresh = c;
        if (kind < .5)
        {
            fresh = c * float3(1.05, 1.16, .84);
            // Small flowers stand in the grass.
            float dot_ = smoothstep(.80, .88, ns(uv * float2(15., 11.) + own * 91.)) * smoothstep(.35, .65, uv.y) * step(.5, frac(own * 7.));
            fresh = lerp(fresh, frac(own * 13.) < .5 ? float3(.98, .94, .86) : float3(.98, .82, .24), dot_);
        }
        else if (kind < 2.5)
        {
            fresh = float3(.52, .82, .28) * (.10 + light * 1.45);
            float bloom = step(kind, 1.5) * step(.55, frac(own * 3.7)) * smoothstep(.62, .76, speck) * smoothstep(.3, .6, uv.y);
            fresh = lerp(fresh, frac(own * 11.3) < .5 ? float3(1., .72, .82) : float3(1., .96, .93), bloom);
        }
        else fresh = c * float3(1.12, 1.06, 1.04);
        done = lerp(done, fresh, s.z);
    }
    if (s.y > 0.)
    {
        float3 cold = float3(.55, .41, .30) * (.20 + light * 1.2);
        if (kind < .5)
        {
            // Straw in tufts, snow about its feet.
            cold = lerp(float3(.88, .90, .97), float3(.70, .54, .30), smoothstep(.10, .55, uv.y));
            a *= 1. - s.y * step(speck, .52);
        }
        else
        {
            float cap = smoothstep(.55, .85, uv.y + (speck - .5) * .9);
            cold = lerp(cold, float3(.90, .92, .98), cap);
            a *= 1. - s.y * (kind > 2.5 ? 1. : step(speck, kind > 1.5 ? .48 : .30));
        }
        done = lerp(done, cold, s.y);
    }
    return float4(done, a);
}

// A river or lake under ice, with snow lying in from its banks. bank: 0 at the edge to 1 in the middle;
// sea: 1 on the open sea, which stays water; sky: what the ice mirrors.
float3 SeasonIce(float3 c, float3 w, float bank, float sea, float3 sky)
{
    float winter = SeasonAt(w.xz).y * (1. - smoothstep(.0, .5, sea));
    if (winter <= 0.) return c;
    float2 p = w.xz;
    float3 ice = lerp(float3(.30, .50, .66), float3(.60, .74, .84), smoothstep(.3, .7, fb(p * .5 + 9.)));
    ice = lerp(ice, float3(.14, .30, .50), smoothstep(.55, .95, bank) * smoothstep(.62, .40, fb(p * .21)));
    ice = lerp(ice, sky, .28);
    float2 bent = p + float2(ns(p * .8), ns(p * .8 + 31.)) * 1.3;
    float crack = smoothstep(.028, .004, abs(ns(bent * .55) - .5)) * smoothstep(.45, .65, ns(p * .3 + 3.));
    ice = lerp(ice, float3(.86, .92, .98), crack * .7);
    float snow = smoothstep(.52, .20, bank + (fb(p * 1.3) - .5) * .5);
    snow = max(snow, smoothstep(.60, .74, fb(p * float2(.45, .9) + 23.)) * .85);
    ice = lerp(ice, SeasonSnowColour(w, float3(0., 1., 0.)), snow);
    return lerp(c, ice, winter);
}

// Autumn's fog lies low; spring has a thin morning mist. l: the mist already there.
float SeasonMist(float l, float3 w, float d)
{
    float3 s = SeasonWeights();
    if (s.x > 0.) l = max(l, s.x * .34 * exp(-max(w.y + .6, 0.) * .85) * smoothstep(9., 42., d));
    if (s.z > 0.) l = max(l, s.z * (.16 + .16 * saturate(_Haze - 1.)) * exp(-max(w.y + .6, 0.) * 1.2) * smoothstep(7., 30., d));
    return l;
}

#endif
