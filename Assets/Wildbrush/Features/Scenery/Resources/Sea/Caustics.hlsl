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
#define SEA_TEX(t, uv, lod) SAMPLE_TEXTURE2D_LOD(t, sampler##t, uv, lod)
#endif

// Metres one pixel covers at the point being painted. The net picture's detail is chosen from it
// rather than from screen derivatives, which HLSL does not allow in branches and loops.
static float SeaPixel;
void SeaLook(float d) { SeaPixel = d * .0018; }
// The net picture at uv, which runs `perMetre` tiles a metre.
float4 SeaNet(float2 uv, float perMetre) { return SEA_TEX(_SeaNet, uv, max(0., log2(SeaPixel * perMetre * 256.))); }

// The drifting net of light on something `depth` metres under water, d metres from the eye. Add it
// to the colour of the bottom.
float3 CausticsAt(float2 p, float depth, float d)
{
    SeaLook(d);
    if (_Quality < 1.5) return float3(0., 0., 0.);
    float fade = smoothstep(.02, .25, depth) * (1. - smoothstep(1.6, 3.4, depth)) * smoothstep(48., 14., d);
    if (fade < .004) return float3(0., 0., 0.);
    float2 warp = SeaNet(p * .047 + float2(_Now * .011, -_Now * .007), .047).ba - .5;
    float2 warp2 = SeaNet(p * .13 - float2(_Now * .019, _Now * .014), .13).ab - .5;
    float2 q = p * .17 + warp * .16 + warp2 * .09;
    float a = SeaNet(q + float2(_Now * .006, 0.), .17).r;
    float b = SeaNet(q * 1.31 - float2(0., _Now * .008) + .37, .223).g;
    // Two webs crossing: ribbons that swell where they meet, with a soft wash round them.
    float strand = pow(1. - smoothstep(.0, .18, a), 2.) * .7 + pow(1. - smoothstep(.0, .14, b), 2.) * .38;
    float veil = (1. - smoothstep(.1, .7, a)) * .09;
    float3 light = float3(.25, .25, .19) * (strand + veil);
    float near_ = smoothstep(11., 4., d);
    if (_Quality > 2.5 && near_ > 0.)
    {
        float fine = SeaNet(q * 3.3 + warp2 * .35 + _Now * .004, .561).g;
        float hair = SeaNet(q.yx * 7.9 - warp * .8 - _Now * .006, 1.343).r;
        light += float3(.20, .20, .15) * near_ * (pow(1. - smoothstep(.0, .16, fine), 2.) * .55 + pow(1. - smoothstep(.0, .11, hair), 2.) * .22);
    }
    // Away from the sun the net is half as bright, and greyer.
    float2 from = p - _WorldSpaceCameraPos.xz;
    float away = smoothstep(-.2, .6, AirX(normalize(float3(from.x, -.3, from.y))));
    return light * lerp(float3(1., 1., 1.), float3(.44, .48, .56), away) * fade * lerp(1., .35, _Night);
}

float3 CausticsOver(float3 c, float3 w, float shore)
{
    // Only ground that lies under the sea; the film on the sand has its own light (Swash.hlsl).
    float depth = -.78 - w.y;
    if (shore < -1. || depth <= 0.) return c;
    return c + CausticsAt(w.xz, depth, distance(w, _WorldSpaceCameraPos));
}

#endif
