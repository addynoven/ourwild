// after Shadeland (MIT), water/caustics.js
#ifndef WILDBRUSH_SEA_CAUSTICS
#define WILDBRUSH_SEA_CAUSTICS

// The water's file. Light on the seabed: called in Water.shader on the sea and in Ground.shader by
// the sea. Also read by tools/look/sea.html, which defines the names below for GLSL.

// A tileable picture made by Land/CoastView: r, g = the way to the nearest edge of two cell webs,
// b, a = two smooth noises.
#ifndef SEA_TEX
TEXTURE2D(_SeaNet);
SAMPLER(sampler_SeaNet);
#define SEA_TEX(t, uv) SAMPLE_TEXTURE2D(t, sampler##t, uv)
#endif

// The drifting net of light on something `depth` metres under water, d metres from the eye. Add it
// to the colour of the bottom.
float3 CausticsAt(float2 p, float depth, float d)
{
    if (_Quality < 1.5) return float3(0., 0., 0.);
    float fade = smoothstep(.02, .25, depth) * (1. - smoothstep(1.6, 3.4, depth)) * smoothstep(48., 14., d);
    if (fade < .004) return float3(0., 0., 0.);
    float2 warp = SEA_TEX(_SeaNet, p * .047 + float2(_Now * .011, -_Now * .007)).ba - .5;
    float2 warp2 = SEA_TEX(_SeaNet, p * .13 - float2(_Now * .019, _Now * .014)).ab - .5;
    float2 q = p * .17 + warp * .16 + warp2 * .09;
    float a = SEA_TEX(_SeaNet, q + float2(_Now * .006, 0.)).r;
    float b = SEA_TEX(_SeaNet, q * 1.31 - float2(0., _Now * .008) + .37).g;
    // Two webs crossing: ribbons that swell where they meet, with a soft wash round them.
    float strand = pow(1. - smoothstep(.0, .26, a), 2.) * .8 + pow(1. - smoothstep(.0, .20, b), 2.) * .45;
    float veil = (1. - smoothstep(.1, .7, a)) * .14;
    float3 light = float3(.52, .46, .28) * (strand + veil);
    float near_ = smoothstep(11., 4., d);
    if (_Quality > 2.5 && near_ > 0.)
    {
        float fine = SEA_TEX(_SeaNet, q * 3.3 + warp2 * .35 + _Now * .004).g;
        float hair = SEA_TEX(_SeaNet, q.yx * 7.9 - warp * .8 - _Now * .006).r;
        light += float3(.42, .40, .28) * near_ * (pow(1. - smoothstep(.0, .16, fine), 2.) * .55 + pow(1. - smoothstep(.0, .11, hair), 2.) * .22);
    }
    return light * fade * lerp(1., .35, _Night);
}

float3 CausticsOver(float3 c, float3 w, float shore)
{
    // Only ground that lies under the sea; the film on the sand has its own light (Swash.hlsl).
    float depth = -.78 - w.y;
    if (shore < -1. || depth <= 0.) return c;
    return c + CausticsAt(w.xz, depth, distance(w, _WorldSpaceCameraPos));
}

#endif
