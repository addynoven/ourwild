#ifndef WILDBRUSH_CARD_INCLUDED
#define WILDBRUSH_CARD_INCLUDED

#include "Air.hlsl"

// A painted card: the mesh holds the foot of the plant; the corners are pushed out here, turned
// towards the eye and leaned back when looked at from above.
struct CardIn
{
    float4 foot : POSITION;
    float4 color : COLOR;
    float2 uv : TEXCOORD0;
    float2 offset : TEXCOORD1; // metres sideways and up
    float4 data : TEXCOORD2;   // slice, turn, birth time, kind
};

struct CardOut
{
    float4 cs : SV_POSITION;
    float3 w : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float4 color : COLOR;
    nointerpolation float4 data : TEXCOORD2;
    nointerpolation float3 foot : TEXCOORD3; // where it stands: one season for the whole card
    float4 fog : TEXCOORD4;                    // HazeOver: trees on a phone, small plants everywhere
    nointerpolation float4 ground : TEXCOORD5; // grass: the ground's colour under it, a = how golden
};

float Grown(float birth)
{
    float t = saturate((_Now - birth) / .7);
    float u = t - 1.;
    return 1. + 2.2 * u * u * u + 1.2 * u * u;
}

CardOut Stand(CardIn v, float tilt, float lean, float swayBy, float swayRate)
{
    CardOut o;
    float3 foot = TransformObjectToWorld(v.foot.xyz);
    float grow = Grown(v.data.z);
    float3 to = _WorldSpaceCameraPos - foot;
    float2 flat = normalize(to.xz + float2(1e-5, -1e-5));
    float s, c;
    sincos(v.data.y, s, c);
    flat = float2(flat.x * c - flat.y * s, flat.x * s + flat.y * c);
    float3 right = float3(-flat.y, 0, flat.x);
    float elevation = asin(saturate(to.y / max(length(to), 1e-4)));
    float back = tilt + max(elevation - .12, 0.) * lean;
    float3 up = float3(-flat.x * sin(back), cos(back), -flat.y * sin(back));
    float sway = sin(_Now * swayRate + foot.x * .73 + foot.z * .51) * swayBy * v.uv.y * v.uv.y * (1. + 1.5 * _Weather2.x);
    o.w = foot + right * ((v.offset.x + sway * v.offset.y) * grow) + up * (v.offset.y * grow);
    o.cs = TransformWorldToHClip(o.w);
    o.uv = v.uv;
    o.color = v.color;
    o.data = v.data;
    o.foot = foot;
#ifdef WILDBRUSH_PHONE
    o.fog = HazeOver(o.w);
#else
    o.fog = 0;
#endif
    o.ground = 0;
    return o;
}

// Alpha to coverage: hard edged, but smoothed by the samples.
float Coverage(float a, float cut)
{
#ifdef WILDBRUSH_PHONE
    return step(cut, a); // there are no samples to smooth with
#else
    return saturate((a - cut) / max(fwidth(a), 1e-4) + .5);
#endif
}

#endif
