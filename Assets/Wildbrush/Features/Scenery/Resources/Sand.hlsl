#ifndef WILDBRUSH_SAND
#define WILDBRUSH_SAND

// The land brushes' file. Painted ground: called at the end of GroundColor in Air.hlsl.
// after Shadeland (MIT), src/world/terrain.js (ragged cover edges) and src/render/terrain.js

// r = sand, g = grass, b = bare rock, each 0 to 1 (WorldData, Layer.Ground). Set by Land/CoastView.
TEXTURE2D(_GroundMap);
SAMPLER(sampler_GroundMap);
float _HasPaint;

// Defined further down in Air.hlsl.
float ns(float2 p);
float fb(float2 p);

float3 GroundPainted(float2 world)
{
    return _HasPaint > .5 ? SAMPLE_TEXTURE2D_LOD(_GroundMap, sampler_GroundMap, (world - _ShadeRect.xy) * _ShadeRect.z, 0).rgb : 0.;
}

// Wind ripples in bent rows, and grain up close. Both fade before they would shimmer.
float3 SandCover(float2 w)
{
    float3 sand = lerp(float3(.62, .48, .46), float3(.93, .73, .54), smoothstep(.25, .7, fb(w * float2(.35, .9) + 3.)));
    sand *= 1. + (ns(float2(w.x * .7 + ns(w * .2) * 3., w.y * 3.)) - .5) * .14;
    if (_Quality > .5)
    {
        float phase = dot(w, float2(.5, .87)) * 7. + fb(w * .45) * 9.;
        float wave = sin(phase);
        float there = smoothstep(.25, .6, fb(w * .13 + 11.)) * saturate(1.6 - WB_FWIDTH(phase));
        // A lit crest, and the blue shade behind it.
        sand = lerp(sand, sand * 1.14 + .02, smoothstep(.35, 1., wave) * there);
        sand = lerp(sand, sand * float3(.80, .77, .88), smoothstep(-.2, -1., wave) * there);
    }
    if (_Quality > 1.5) sand *= 1. + (ns(w * 9.) - .5) * .16 * saturate(1.4 - WB_FWIDTH(w.x) * 6.);
    return sand;
}

// Meadow: deep and light greens in strokes, gold where the sun dried it.
float3 MeadowCover(float2 w)
{
    float3 c = lerp(float3(.08, .24, .25), float3(.17, .38, .29), smoothstep(.3, .65, fb(w * .22 + 21.)));
    c = lerp(c, float3(.38, .43, .22), smoothstep(.42, .72, fb(w * .6 + 4.)) * .7);
    if (_Quality > .5)
    {
        float fine = saturate(1.4 - WB_FWIDTH(w.x) * 4.);
        float blades = ns(float2(w.x * 4.6 + ns(w * 1.9) * 1.1, w.y * 1.9));
        c *= 1. + (blades - .5) * .26 * fine + (ns(w * 1.4) - .5) * .18;
        c += smoothstep(.72, .94, blades) * fine * .7 * float3(.07, .09, .03);
    }
    return c;
}

// Bare rock: rose and violet beds, cracks, a little moss.
float3 RockCover(float2 w)
{
    float bed = fb(float2(w.x * .35 + w.y * .2, w.y * 1.1 - w.x * .4) + fb(w * .3) * 2.);
    float3 rock = lerp(float3(.29, .24, .36), float3(.60, .47, .48), smoothstep(.3, .68, bed));
    rock = lerp(rock, float3(.50, .42, .52), smoothstep(.5, .8, fb(w * .9 + 7.)));
    if (_Quality > .5)
    {
        float crack = abs(ns(w * .9 + ns(w * 2.1) * .8) - .5);
        rock *= 1. - .2 * smoothstep(.05, .0, crack) * smoothstep(.45, .7, fb(w * 1.3 + 5.)) * saturate(1.5 - WB_FWIDTH(w.x) * 3.);
        rock *= .88 + .24 * fb(w * 2.6);
    }
    return lerp(rock, float3(.20, .33, .28), smoothstep(.62, .82, fb(w * .5 + 31.)) * .6);
}

float3 PaintedGround(float3 c, float2 world)
{
    float3 paint = GroundPainted(world);
    if (dot(paint, 1.) <= 0.) return c;
    // The edge breaks up like dry brush strokes; the middle and the outside stay as they are.
    float dabs = fb(float2(world.x * 1.3 + ns(world * .4) * 2., world.y * .7));
    paint = smoothstep(.38, .62, paint + (dabs - .5) * 2.4 * paint * (1. - paint));
    if (paint.r > 0.) c = lerp(c, SandCover(world), paint.r);
    if (paint.g > 0.) c = lerp(c, MeadowCover(world), paint.g);
    if (paint.b > 0.) c = lerp(c, RockCover(world), paint.b);
    return c;
}

#endif
