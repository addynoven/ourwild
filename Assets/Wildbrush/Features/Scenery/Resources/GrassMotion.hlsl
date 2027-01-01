#ifndef WILDBRUSH_GRASS_MOTION_INCLUDED
#define WILDBRUSH_GRASS_MOTION_INCLUDED

// Living grass: one wind for everything that grows, and the trail that walkers, animals and wheels leave
// (Scenery/GrassTrail.cs). All of it is a function of the place, so any pass may call it, a shadow's too.
// The browser and the phone do not compile it; elsewhere _GrassMotion = 0 gives back exactly what came in.

#include "Air.hlsl"

#if !defined(WILDBRUSH_PHONE) && !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU) && !defined(SHADER_API_MOBILE)
#define WB_GRASS_MOTION
#endif

#ifdef WB_GRASS_MOTION
float _GrassMotion;
TEXTURE2D(_TrailMap);
float4 _TrailRect; // xy = corner, z = 1 / size, w = 1: there is a picture

// Two waves of noise that run over the world: wide gusts, and a small quick flutter over them.
// The answer is which way a tip leans and how far, as a share of its length.
float2 GrassWind(float2 at)
{
    const float2 way = float2(.8, .6), side = float2(-.6, .8);
    float strength = saturate(_Weather2.x);
    float gust = smoothstep(.3, .8, ns((at - way * (_Now * (3.5 + 3. * strength))) * .11));
    float2 quick = at * 1.7 - way * (_Now * (2.4 + 2. * strength));
    float flutter = ns(quick) - .5, cross = ns(quick + 37.) - .5;
    return way * ((.06 + gust * .38 + flutter * .22) * (1. + 1.2 * strength)) + side * (cross * .16 * (1. + strength));
}
#endif

// For boughs and whatever else only sways: the given metres sideways as they were, or the shared wind's.
float2 GrassSway(float3 w, float2 today)
{
    float2 sway = today;
#ifdef WB_GRASS_MOTION
    if (_GrassMotion > .5) sway = (GrassWind(w.xz) - float2(.14, .105)) * .35;
#endif
    return sway;
}

#ifdef WB_GRASS_MOTION
// The trail where a plant stands: xy = which way it lies times how far it is down, z = the ground's rise that way.
float3 GrassTrailAt(float3 root)
{
    float2 uv = (root.xz - _TrailRect.xy) * _TrailRect.z;
    // Nothing at the picture's rim, so no edge shows as the window goes along.
    float inside = _TrailRect.w * saturate((.5 - max(abs(uv.x - .5), abs(uv.y - .5))) * 10.);
    if (inside <= 0.) return float3(0, 0, 0);
    float4 t = SAMPLE_TEXTURE2D_LOD(_TrailMap, sampler_LinearClamp, uv, 0);
    return float3(t.rg * inside, t.b);
}
#endif

// A blade that lies turns its other side up, which is lighter and a little paler: so one sees where one walked.
float3 GrassTurned(float3 colour, float3 root)
{
    float3 turned = colour;
#ifdef WB_GRASS_MOTION
    if (_GrassMotion > .5) turned *= 1. + float3(.34, .38, .30) * saturate(length(GrassTrailAt(root).xy) * 1.4);
#endif
    return turned;
}

// Where a point of a blade is after wind and trail. root: where the plant stands. rest: the point in still air.
// today: where it is drawn without all this, given back when it is off. up: 0 at the foot to 1 at the tip.
// The point only turns about the root, so the root stays and nothing grows longer: a pressed blade lies down.
float3 GrassPlace(float3 root, float3 rest, float3 today, float up)
{
#ifdef WB_GRASS_MOTION
    if (_GrassMotion < .5) return today;
    float3 v = rest - root;
    float len = length(v);
    up = saturate(up);
    if (len < 1e-4 || up <= 0.) return rest;
    float own = frac(sin(dot(root.xz, float2(39.346, 11.135))) * 24634.6345);
    float3 to = v / len;
    to.xz += GrassWind(root.xz) * (up * (.75 + .5 * own));
    to = normalize(to);
    float3 t = GrassTrailAt(root);
    float press = length(t.xy);
    if (press > .01)
    {
        float2 lie = t.xy / press;
        lie += float2(-lie.y, lie.x) * ((own - .5) * .45);
        lie = normalize(lie);
        // Flat along the ground, just above it.
        float3 down = normalize(float3(lie.x, t.z + .05 + .07 * own, lie.y));
        // The whole blade goes down, from low on it: half pressed is already plainly lying.
        float share = saturate(press * (1.3 + .3 * own)) * saturate(up * 4.);
        to = normalize(lerp(to, down, share));
    }
    return root + to * len;
#else
    return today;
#endif
}

#endif
