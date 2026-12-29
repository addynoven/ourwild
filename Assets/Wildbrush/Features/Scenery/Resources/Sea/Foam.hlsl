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
        slope += (SEA_TEX(_SeaNet, p * .21 + float2(_Now * .017, _Now * .009)).ba
            + SEA_TEX(_SeaNet, p * .37 - float2(_Now * .013, _Now * .021)).ab - 1.) * .09 * ripply;
    }
    slope += RippleAt(p).yz;
    float3 n = normalize(float3(-slope.x, 1., -slope.y));

    // Colour by depth, and the bottom seen through the clear shallows.
    float depth = SeaBedDepth(shore + 2.5 * (fb(p * .18) - .5) * smoothstep(0., 5., shore));
    float3 body = lerp(float3(.74, .70, .62), float3(.52, .74, .70), smoothstep(.04, .45, depth));
    body = lerp(body, float3(.24, .60, .66), smoothstep(.35, 1.15, depth));
    body = lerp(body, float3(.11, .40, .55), smoothstep(1., 2.4, depth));
    body = lerp(body, float3(.07, .27, .47), smoothstep(2.2, 3.6, depth));
    float steep = max(-v.y, 0.);
    if (fine > .5 && depth < 3.2)
    {
        float2 b = p + v.xz / max(steep, .3) * depth * .65 + slope * depth * .6;
        float clear = exp(-depth * .85) * smoothstep(.02, .3, steep) * (1. - above * .45) * smoothstep(70., 20., d);
        float3 bed = SeaBed(b, depth, d) / float3(.82, .69, .57);
        body = lerp(body, body * bed, saturate(clear * 1.5));
        body += CausticsAt(b, depth, d) * (1. - above * .6) * (1. - body * .5);
    }
    float3 c = body;

    // Painted strokes, fewer and softer out and from above.
    float stroke = fb((q * float2(.35, 1.1) + fb(q * .5 - _Now * .06) * 1.6 - float2(_Now * .09, 0.)) * wide_);
    float deep = smoothstep(.9, 2.6, depth);
    c = lerp(c, float3(.05, .26, .45), smoothstep(.46, .66, fb(float2(q.x * .55 - _Now * .05, q.y * .30) * wide_ + 4.)) * .34 * deep * calm);
    c = lerp(c, float3(.62, .86, .88), smoothstep(.57, .63, stroke) * smoothstep(.75, .66, stroke) * .26 * calm * smoothstep(1., 3., shore));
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
    c = lerp(c, float3(1., .86, .68), smoothstep(.60, .70, fb(float2(q.x * 2.0, q.y * .5) * wide_ + 11.)) * .34 * smoothstep(.45, -.15, x) * calm * (1. - above * .7));

    // The water's edge turns clear into the wet sand.
    float ragged = shore + (ns(p * .55) - .5) * .55 + (ns(p * 1.9) - .5) * .18;
    c = lerp(float3(.66, .60, .60), c, smoothstep(-.3, .9, ragged));

    if (shore < 15.)
    {
        float px = max(length(ddx(p)), length(ddy(p)));
        float2 foam = SeaFoam(p, Seaward(p), ragged, Openness(p), px, _Now);
        // Stones and the steep edge of a sheltered bay keep a soft pale wash.
        float wash = smoothstep(.9, .15, abs(ragged - .25 - .2 * sin(_Now * .7 + ns(p * .2) * 7.))) * .5;
        foam.x = max(foam.x, wash * lerp(.2, .8, above) * (.5 + .5 * ns(p * 2.6)));
        c *= 1. - .12 * SeaFoam(p + _SunWay.xy * .16, Seaward(p), ragged + .1, Openness(p), px, _Now).x * step(2.5, _Quality) * (1. - above);
        c = lerp(c, SeaFoamColor(foam.y), saturate(foam.x * (1. - above * .35)) * .94);
    }
    return c;
}

// Kept for shaders that only want foam laid over a colour of their own.
float3 FoamOver(float3 c, float3 w, float shore)
{
    if (shore > 15.) return c;
    float2 p = w.xz;
    float2 foam = SeaFoam(p, Seaward(p), shore, Openness(p), .03, _Now);
    return lerp(c, SeaFoamColor(foam.y), foam.x);
}

#endif
