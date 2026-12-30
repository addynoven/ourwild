#ifndef WILDBRUSH_LIGHT_INCLUDED
#define WILDBRUSH_LIGHT_INCLUDED

// The light of fires, windows and lanterns on what stands near: shared by Air.hlsl (so ground, plants and
// creatures take it) and Model.shader. With no lights set the count is 0 and nothing changes.
float4 _SpotLights[8]; // xyz, w = metres it reaches
float4 _SpotColours[8];
float _SpotCount;

// What the lights add at a point; n = 0 for something lit from every side.
float3 SpotGlow(float3 w, float3 n)
{
    float3 sum = 0;
    for (int k = 0; k < (int)_SpotCount; k++)
    {
        float3 l = _SpotLights[k].xyz - w;
        float d = length(l);
        float fall = saturate(1. - d / max(_SpotLights[k].w, .1));
        float face = dot(n, n) > .5 ? .35 + .65 * saturate(dot(n, l / max(d, 1e-3))) : .7;
        sum += _SpotColours[k].rgb * (fall * fall * face);
    }
    return sum;
}

#endif
