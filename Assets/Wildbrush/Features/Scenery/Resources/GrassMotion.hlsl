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

// Long slow gusts, drawn out across the wind, that walk over the meadow as waves one sees.
float GrassGust(float2 at)
{
    const float2 way = float2(.8, .6), side = float2(-.6, .8);
    float strength = saturate(_Weather2.x);
    return smoothstep(.48, .78, ns(float2(dot(at, way) * .085 - _Now * (.22 + .16 * strength), dot(at, side) * .03)));
}

// Two waves of noise that run over the world: wide gusts, and a small quick flutter over them.
// The answer is which way a tip leans and how far, as a share of its length.
float2 GrassWind(float2 at)
{
    const float2 way = float2(.8, .6), side = float2(-.6, .8);
    float strength = saturate(_Weather2.x);
    float gust = GrassGust(at);
    float2 quick = at * 1.7 - way * (_Now * (2.4 + 2. * strength));
    float flutter = ns(quick) - .5, cross = ns(quick + 37.) - .5;
    return way * ((.05 + gust * .55 + flutter * .14) * (1. + 1.2 * strength)) + side * (cross * .16 * (1. + strength));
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
float3 GrassTrailAt(float3 root, out float edge)
{
    edge = 0.;
    float2 uv = (root.xz - _TrailRect.xy) * _TrailRect.z;
    // Nothing at the picture's rim, so no edge shows as the window goes along.
    float inside = _TrailRect.w * saturate((.5 - max(abs(uv.x - .5), abs(uv.y - .5))) * 10.);
    if (inside <= 0.) return float3(0, 0, 0);
    float4 t = SAMPLE_TEXTURE2D_LOD(_TrailMap, sampler_LinearClamp, uv, 0);
    edge = saturate(-t.a) * inside;
    return float3(t.rg * inside, t.b);
}
#endif

// A blade that lies turns its other side up, which is much lighter and paler, and beside the lane the standing grass
// stands in its shade: so one sees where one walked. How strongly the place lies, and its edge.
float2 GrassLane(float3 root)
{
    float2 lane = 0;
#ifdef WB_GRASS_MOTION
    if (_GrassMotion > .5)
    {
        float edge;
        lane.x = saturate(length(GrassTrailAt(root, edge).xy) * 1.5);
        lane.y = edge;
    }
#endif
    return lane;
}

float3 GrassTurned(float3 colour, float3 root)
{
    float2 lane = GrassLane(root);
    float3 pale = lerp(colour, dot(colour, float3(.3, .5, .2)).xxx, .3) * float3(3.5, 3.6, 3.2);
    // Much lighter only where the grass is dark: in the sun the tips' own light comes on top, and a tuft at one's
    // feet became a white fan.
    pale = max(pale / (1. + dot(pale, float3(.3, .5, .2)) / .2), colour * 1.1);
    return lerp(colour, pale, lane.x) * (1. - .55 * lane.y);
}

// The meadow's calm patches, as a share of the ground's own colour: deep teal where it lies in shade, a middle
// green, light straw where the tips take the sun; dark at the roots, bright at the tips, and the gusts' light on it.
// up: 0 at the foot to 1 at the tip. Ask for _GrassMotion > .5 before
// calling it, and not again in here: Unity's compiler (FXC) never ends on the same question inside itself, and the
// shader is then left out of the build without a word.
float3 GrassTone(float3 colour, float2 at, float up)
{
#ifdef WB_GRASS_MOTION
    float patch = ns(at * .11 + 3.7) + (ns(at * .45) - .5) * .16;
    float mid = smoothstep(.36, .46, patch), light = smoothstep(.60, .72, patch);
    float3 tip = lerp(lerp(float3(.85, .98, 1.08), float3(1.45, 1.5, 1.2), mid), float3(2.5, 2.25, 1.25), light);
    float rise = smoothstep(0., 1., up);
    return colour * lerp(float3(.62, .68, .76), tip, rise) * (1. + .55 * GrassGust(at) * rise);
#else
    return colour;
#endif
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
    float edge;
    float3 t = GrassTrailAt(root, edge);
    float press = length(t.xy);
    if (press > .01)
    {
        float2 lie = t.xy / press;
        lie += float2(-lie.y, lie.x) * ((own - .5) * .45);
        lie = normalize(lie);
        // Flat along the ground, just above it.
        float3 down = normalize(float3(lie.x, t.z + .17 + .10 * own, lie.y));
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
