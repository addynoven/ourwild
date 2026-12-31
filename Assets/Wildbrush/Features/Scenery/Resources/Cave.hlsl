#ifndef WILDBRUSH_CAVE_INCLUDED
#define WILDBRUSH_CAVE_INCLUDED

// The light in a cave (Adventure/Play/Caves/Caves.cs sets it for the nearest one, CaveLight has the same sums
// for the tests). Nothing of the frame is darkened: each POINT under the hill loses the day by how far in it
// lies, so the wood stays day for whoever looks out and the mouth is dark for whoever looks in.
// Needs Light.hlsl (Air.hlsl has it). With no cave near, _CaveAt.w is 0 and nothing changes.
float4 _CaveAt;   // xyz = the threshold, w = 1 while a cave is near
float4 _CaveTurn; // x = cos and y = sin of its turn, z = metres over which the daylight falls off, w = how deep the eye is, 0 to 1
float4 _CaveBox;  // in the cave's own frame: x = middle and y = half of its width, z = how far in it ends, w = its highest ceiling over the threshold
float4 _CaveHollow[16]; // every 3 m further in: x to y = where it is hollow, z = up to where (CavePlan.Hollow)

// The dimness that is left where no daylight comes: cool, a little more from above, a little less far in.
// Never black: shapes stay readable to bare eyes. The colours here are in gamma space, so a quarter of a rock's
// colour is about a fifth of what the day shows of it and still clearly more than nothing on a screen.
#define CAVE_GLOOM float3(.19, .27, .42)
// Its air: a dark blue haze with the distance in place of the day's mist.
#define CAVE_AIR float3(.02, .032, .06)
#define CAVE_AIR_THICK .028

// x = how much of the day is gone at this point, 0 outside and at the threshold to 1; y = metres into the hill.
float2 CaveIn(float3 w)
{
    float3 d = w - _CaveAt.xyz;
    float lx = d.x * _CaveTurn.x - d.z * _CaveTurn.y, into = -(d.x * _CaveTurn.y + d.z * _CaveTurn.x);
    // Under its rock only: the hill over it and the wood beside it keep the day.
    float4 hollow = _CaveHollow[(int)clamp(into / 3., 0., 15.)];
    float under = saturate(min(min(min(lx - hollow.x, hollow.y - lx), _CaveBox.z - into), hollow.z - d.y));
    return float2(smoothstep(0., max(_CaveTurn.z, 1.), into) * under * _CaveAt.w, max(into, 0.));
}

float3 CaveGloom(float3 n, float into)
{
    return CAVE_GLOOM * ((.78 + .22 * n.y) * lerp(1., .65, saturate(into / 40.)));
}

// A thing of colour c in a cave: day = as the hour would show it, lamps = SpotGlow at it (the lantern, crystals,
// glow caps, the water), which no dimness takes away.
float3 Caved(float3 day, float3 c, float3 n, float3 lamps, float3 w)
{
    float3 done = day;
    if (_CaveAt.w > .5)
    {
        float2 in2 = CaveIn(w);
        float3 own = c * (CaveGloom(n, in2.y) + SoftLight(lamps));
        own = lerp(own, CAVE_AIR, 1. - exp(-distance(w, _WorldSpaceCameraPos) * CAVE_AIR_THICK));
        done = lerp(day, own, in2.x);
    }
    return done;
}

// The player's own hands and what they hold: as deep as the eye is.
float3 CavedHand(float3 day, float3 c, float3 n, float3 lamps)
{
    return lerp(day, c * (CaveGloom(n, 0.) * 1.5 + SoftLight(lamps)), saturate(_CaveTurn.w * _CaveAt.w));
}

// Still water under the hill: dark and deep, with a glow of its own and the lamps lying on it.
float3 CavedWater(float3 day, float3 w)
{
    float3 done = day;
    if (_CaveAt.w > .5)
    {
        float2 in2 = CaveIn(w);
        float3 own = float3(.03, .16, .2) + float3(.2, .5, .52) * SoftLight(SpotGlow(w, float3(0, 1, 0)));
        own = lerp(own, CAVE_AIR, (1. - exp(-distance(w, _WorldSpaceCameraPos) * CAVE_AIR_THICK)) * .6);
        done = lerp(day, own, in2.x);
    }
    return done;
}

#endif
