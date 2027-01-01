#ifndef WILDBRUSH_LIGHT_INCLUDED
#define WILDBRUSH_LIGHT_INCLUDED

// The light of fires, windows and lanterns on what stands near: shared by Air.hlsl (so ground, plants and
// creatures take it) and Model.shader. With no lights set the count is 0 and nothing changes.
float4 _SpotLights[8]; // xyz, w = metres it reaches
float4 _SpotColours[8];
float _SpotCount;
#ifdef WILDBRUSH_PC
float _PcDream;   // 1: Dreamy's theme over the PC's graphics, 0: Classic (Scenery/PcLook.cs)
float _PcLampCap; // metres a lamp reaches at most in Dreamy: small in a room by night
float4 _PcBurn;   // x = brightness from where light is held back, y = the most it comes to; 0: no limit (ClassicPc.cs)
#endif
float4 _SpotsAll; // xyz = the middle of all lights, w = the square of how far any of them reaches, 0 if not said

// What the lights add at a point; n = 0 for something lit from every side.
float3 SpotGlow(float3 w, float3 n)
{
    float3 sum = 0, off = w - _SpotsAll.xyz;
    int spots = _SpotsAll.w > 0. && dot(off, off) > _SpotsAll.w ? 0 : (int)_SpotCount;
#ifdef WILDBRUSH_PHONE
    // A phone lights each point by the nearest few only (Play.Lamps gives them nearest first).
    spots = min(spots, _Quality < .5 ? 3 : 5);
#endif
    for (int k = 0; k < spots; k++)
    {
        float3 l = _SpotLights[k].xyz - w;
        float d = length(l);
        float reach = _SpotLights[k].w;
#ifdef WILDBRUSH_PC
        if (_PcDream > .5) reach = min(reach, _PcLampCap);
#endif
        float fall = saturate(1. - d / max(reach, .1));
        float face = dot(n, n) > .5 ? .35 + .65 * saturate(dot(n, l / max(d, 1e-3))) : .7;
        sum += _SpotColours[k].rgb * (fall * fall * face);
    }
    return sum;
}

// Light that never burns out: many lamps close together come softly up to one and a third and get a little whiter.
float3 SoftLight(float3 light)
{
    float most = max(light.r, max(light.g, light.b));
    float3 soft = light * (1.33 * (1. - exp(-most / 1.33)) / max(most, 1e-3));
    return lerp(soft, max(soft.r, max(soft.g, soft.b)), .15 * saturate(most));
}

// What lamps and fires add to a picture's colour, held so that nothing burns out. The hue stays: warm stays warm.
float3 NoBurn(float3 lit, float3 add)
{
    float3 sum = lit + add;
#ifdef WILDBRUSH_PC
    float most = max(sum.r, max(sum.g, sum.b));
    float knee = max(_PcBurn.x, max(lit.r, max(lit.g, lit.b)));
    if (_PcBurn.y > 0. && most > knee)
    {
        float room = max(_PcBurn.y - knee, 1e-3);
        sum *= (knee + room * (1. - exp(-(most - knee) / room))) / most;
    }
#endif
    return sum;
}

#endif
