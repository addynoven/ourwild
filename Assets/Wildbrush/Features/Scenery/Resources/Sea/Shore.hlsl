#ifndef WILDBRUSH_SEA_SHORE
#define WILDBRUSH_SEA_SHORE

// The water's file. Where the shore is, for every shader (included by Air.hlsl after Shore()).

// 0 in a sheltered inlet, 1 where the waves come in from the open sea. Near the shore only (World/Coast.cs).
float Openness(float2 world) { return _HasSea > .5 ? CoastAt(world).b : 0.; }

// The direction out to sea, on the ground (x, z); zero where there is no sea or no shore near.
float2 Seaward(float2 world)
{
    const float e = 1.5;
    float2 g = float2(Shore(world + float2(e, 0)) - Shore(world - float2(e, 0)), Shore(world + float2(0, e)) - Shore(world - float2(0, e)));
    return g / max(length(g), 1e-4);
}

#endif
