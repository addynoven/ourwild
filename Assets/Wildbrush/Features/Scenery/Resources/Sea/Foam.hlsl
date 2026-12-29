// after Shadeland (MIT), water/water.js and water/foam.js
#ifndef WILDBRUSH_SEA_FOAM
#define WILDBRUSH_SEA_FOAM

// The water's file. The painting of the sea: depth and the bottom through it, the sky lying on it,
// strokes and foam. Water.shader and tools/look/sea.html call SeaColor.

#include "Swash.hlsl"
#include "Ripples.hlsl"

// The same as WorldData.SeaDepth.
float SeaBedDepth(float shore) { return .04 + .9 * smoothstep(0., 6., shore) + 2.7 * smoothstep(5., 24., shore); }

// The sand under the water, with darker stones and weed further out: what the clear shallows show.
float3 SeaBed(float2 p, float depth, float d)
{
    float3 c = lerp(float3(.72, .60, .54), float3(.90, .76, .58), smoothstep(.25, .75, fb(p * float2(.35, .9) + 3.)));
    float patch_ = smoothstep(.52, .66, fb(p * .42 + 21.)) * smoothstep(.25, 1.1, depth);
    c = lerp(c, lerp(float3(.30, .34, .36), float3(.22, .40, .38), ns(p * 1.3)), patch_ * .8);
    float near_ = smoothstep(16., 6., d);
    if (near_ > 0.)
    {
        float stone = smoothstep(.66, .74, ns(p * 3.4 + 7.));
        float shade = smoothstep(.66, .74, ns(p * 3.4 + float2(7.25, 7.3)));
        c *= 1. - near_ * .22 * saturate(shade - stone);
        c = lerp(c, float3(.56, .50, .56) + (ns(p * 1.1) - .5) * .25, stone * near_ * .8);
        c *= 1. + (ns(p * 11.) - .5) * .12 * near_;
    }
    return c;
}

// c: the colour of this water as river water; w: the point; v: from the eye to it, unit; d: how far.
float3 SeaColor(float3 river, float3 w, float3 v, float d, float shore, float above)
{
    float2 p = w.xz, q = float2(p.x, -p.y);
    SeaLook(d);
    float exposure = SeaExposure(p, shore);
    float fine = _Quality > .5 ? 1. : 0.;
    // Calm far out and from high above: no busy dashes there.
    float calm = (1. - above * (.55 + .35 * smoothstep(4., 18., shore))) * lerp(1., .35, smoothstep(30., 120., d));
    float wide_ = lerp(1., .34, above);

    // The shape of the surface: the slope of swell and breakers, small wind waves, and rings.
    float2 slope = float2(0., 0.);
    if (fine > .5 && d < 90.)
    {
        float e = .12 + d * .006, fade = smoothstep(90., 30., d) * (1. - above * .7);
        float h = SeaHeight(p, _Now, 1., 1.);
        slope = float2(SeaHeight(p + float2(e, 0.), _Now, 1., 1.) - h, SeaHeight(p + float2(0., e), _Now, 1., 1.) - h) / e * fade;
        float ripply = smoothstep(26., 6., d) * (1. - above) * smoothstep(-.5, 2., shore);
        slope += (SeaNet(p * .21 + float2(_Now * .017, _Now * .009), .21).ba
            + SeaNet(p * .37 - float2(_Now * .013, _Now * .021), .37).ab - 1.) * .09 * ripply;
    }
    slope += RippleAt(p).yz;
    float3 n = normalize(float3(-slope.x, 1., -slope.y));

    // Colour by depth, and the bottom seen through the clear shallows.
    float depth = SeaBedDepth(shore + 2.5 * (fb(p * .18) - .5) * smoothstep(0., 5., shore));
    float3 body = lerp(float3(.67, .63, .62), float3(.46, .57, .62), smoothstep(.04, .45, depth));
    body = lerp(body, float3(.25, .41, .51), smoothstep(.35, 1.15, depth));
    body = lerp(body, float3(.15, .31, .46), smoothstep(1., 2.4, depth));
    body = lerp(body, float3(.09, .24, .43), smoothstep(2.2, 3.6, depth));
    // Looking away from the sun the sea is grey-blue and dusty teal under the evening, never bright.
    float away = smoothstep(-.2, .6, AirX(v));
    float steep = max(-v.y, 0.);
    if (fine > .5 && depth < 3.2)
    {
        float2 b = p + v.xz / max(steep, .3) * depth * .65 + slope * depth * .6;
        float clear = exp(-depth * .85) * smoothstep(.02, .3, steep) * (1. - above * .45) * smoothstep(70., 20., d);
        float3 bed = SeaBed(b, depth, d) / float3(.82, .69, .57);
        body = lerp(body, body * bed, saturate(clear * 1.5));
        body += CausticsAt(b, depth, d) * (1. - above * .6) * (1. - body * .5);
    }
    float3 c = lerp(body, dot(body, float3(.3, .55, .15)) * float3(.96, .93, 1.08), away * .4 * (1. - above));

    // Painted strokes, fewer and softer out and from above.
    float stroke = fb((q * float2(.35, 1.1) + fb(q * .5 - _Now * .06) * 1.6 - float2(_Now * .09, 0.)) * wide_);
    float deep = smoothstep(.9, 2.6, depth);
    c = lerp(c, float3(.05, .26, .45), smoothstep(.46, .66, fb(float2(q.x * .55 - _Now * .05, q.y * .30) * wide_ + 4.)) * .34 * deep * calm);
    c = lerp(c, float3(.60, .74, .80), smoothstep(.57, .63, stroke) * smoothstep(.75, .66, stroke) * .26 * (1. - away * .5) * calm * smoothstep(1., 3., shore));
    // Swell light: the sides toward the sun lift, the far sides sink.
    float lit = clamp(dot(slope, -_SunWay.xy), -.3, .3) * calm;
    c += (lit > 0. ? float3(.30, .42, .40) : float3(.30, .34, .26)) * lit;

    // The sky lying on the water.
    float3 r = reflect(v, n);
    r.y = abs(r.y) + .03;
    float x = AirX(v);
    float3 sky = _Quality > 1.5 && d < 140. ? SkyColor(normalize(r)) : AirAt(AirX(r), r.y);
    float fresnel = .10 + .78 * pow(1. - saturate(dot(-v, n)), 4.);
    c = lerp(c, sky, saturate(fresnel * (1. - above * .7)) * lerp(.55, 1., smoothstep(.1, 1.5, depth)));
    c = lerp(c, float3(1., .86, .68), smoothstep(.62, .72, fb(float2(q.x * 2.0, q.y * .5) * wide_ + 11.)) * .22 * smoothstep(.45, -.15, x) * calm * (1. - above * .7) * smoothstep(45., 12., d));

    // The water's edge turns clear into the wet sand.
    float ragged = shore + (ns(p * .55) - .5) * .55 + (ns(p * 1.9) - .5) * .18;
    // Over the last metre the sea is painted by the very code that paints the wet sand, so the two
    // meet without a line.
    float thin = 1. - smoothstep(0., 1.4, shore);
    if (thin > 0.) c = lerp(c, SwashOver(SeaSand(p), w, shore), thin);

    if (shore < 15.)
    {
        // The breaker on its way in, painted as one shape: a dark trough before it, a green face that
        // leans over toward the sand, a pale lip, and a slope falling away behind.
        float phase = SeaClock(p, _Now), k = floor(phase);
        float2 crest = SeaCrest(p, exposure, k, phase - k);
        float risen = CrestLift(crest.x, crest) / SEA_BREAKER * smoothstep(.6, 2., shore);
        if (risen > .01 && fine > .5)
        {
            float off = shore - crest.x + (ns(p * .9) - .5) * .3;
            float trough = smoothstep(-4.2, -2.4, off) * (1. - smoothstep(-2., -.9, off));
            float face = smoothstep(-1.9, -.8, off) * (1. - smoothstep(-.05, .1, off));
            float lip = smoothstep(-.55, -.1, off) * (1. - smoothstep(.02, .4, off));
            float back_ = smoothstep(.0, .3, off) * (1. - smoothstep(.7, 3.2, off));
            float power = saturate(risen * 2.2) * (1. - above * .6);
            c = lerp(c, c * float3(.52, .66, .80), trough * power * .9);
            c = lerp(c, lerp(float3(.13, .28, .39), float3(.33, .48, .55), smoothstep(-.8, 0., off)), face * power * .85);
            c = lerp(c, float3(.73, .79, .84), lip * power * .7);
            c = lerp(c, c * 1.18 + float3(.03, .05, .06), back_ * power * .8);
        }
        // The wet sand above has its own distance; the same here.
        SeaLook(d);
        float2 foam = SeaFoam(p, Seaward(p), ragged, Openness(p), SeaPixel, _Now);
        // Stones and the steep edge of a sheltered bay keep a soft pale wash.
        float wash = smoothstep(.9, .15, abs(ragged - .25 - .2 * sin(_Now * .7 + ns(p * .2) * 7.))) * .5;
        foam.x = max(foam.x, wash * lerp(.2, .8, above) * (.5 + .5 * ns(p * 2.6)));
        c = lerp(c, SeaFoamLit(foam.y, v), saturate(foam.x * (1. - above * .35)) * .94 * (1. - thin * .7));
    }
    return c;
}

// The low sun and the moon on the water, after the fog: a broken path far out, and near the eye
// their light lying on the waves themselves. sea: 0 on a river, 1 on the sea.
float3 SeaGlints(float3 done, float3 w, float3 v, float d, float above, float sea)
{
    SeaLook(d);
    float2 ahead = normalize(v.xz + float2(1e-5, 0.));
    float glint = smoothstep(.62, .92, ns(float2(w.x * 2.1 + _Now * .5, w.z * 2.1 - _Now * .35)) * .7 + ns(w.xz * 7. + _Now) * .4);
    float open_ = smoothstep(6., 30., d) * (1. - above);
    float2 rough = RippleAt(w.xz).yz + (SeaNet(w.xz * .29 + _Now * .013, .29).ba
        + SeaNet(w.xz * .17 - _Now * .009, .17).ab - 1.) * .13;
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
    return done;
}

// The same, dying out toward the water's edge so no line shows where the sand begins.
float3 SeaShine(float3 done, float3 w, float3 v, float d, float above, float sea, float shore)
{
    // Far out the sea melts into the sky at the horizon.
    float x = AirX(v);
    float3 haze = lerp(AirAt(x, .02), MistTint(x), .25);
    done = lerp(done, haze, smoothstep(30., 230., d) * .88 * (1. - above) * sea * smoothstep(3., 12., shore));
    float out_ = lerp(1., smoothstep(.2, 3., shore), sea);
    return lerp(done, SeaGlints(done, w, v, d, above, sea), out_);
}

#endif
