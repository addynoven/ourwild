// after Shadeland (MIT), water/ripples.js
#ifndef WILDBRUSH_SEA_RIPPLES
#define WILDBRUSH_SEA_RIPPLES

// The water's file. The real ripples: Land/RippleField runs a wave equation in a window round
// whatever touches the water and hands it over as a picture.

#ifndef SEA_RIPPLE_TEX
TEXTURE2D(_RippleMap);
SAMPLER(sampler_RippleMap);
#define SEA_RIPPLE_TEX(uv) SAMPLE_TEXTURE2D_LOD(_RippleMap, sampler_RippleMap, uv, 0)
#endif
// Window centre x, z, 1 / size, 1 while anything moves.
float4 _RippleWin;

// x: height (m), yz: its slope along x and z.
float3 RippleAt(float2 p)
{
    if (_RippleWin.w < .5) return float3(0., 0., 0.);
    float2 uv = (p - _RippleWin.xy) * _RippleWin.z + .5, m = min(uv, 1. - uv);
    if (min(m.x, m.y) <= 0.) return float3(0., 0., 0.);
    return SEA_RIPPLE_TEX(uv).rgb * smoothstep(0., .08, min(m.x, m.y));
}

// Called in Water.shader, on sea and river, before the fog: the far sides of each ring sink, the
// near ones catch the sky, and the crests are drawn as thin lines.
float3 RipplesOver(float3 c, float3 w)
{
    float3 ring = RippleAt(w.xz);
    float steep = length(ring.yz);
    if (abs(ring.x) + steep < .002) return c;
    float slope = clamp(dot(ring.yz, _SunWay.xy) * 1.6, -.3, .3);
    c += (slope > 0. ? float3(.42, .46, .48) : float3(.30, .32, .28)) * slope;
    // A hair of light on the top of each ring, broken here and there, fading with the ring.
    float crest = smoothstep(.002, .010, ring.x) * (1. - smoothstep(.012, .05, steep)) * smoothstep(.34, .58, ns(w.xz * 3.3));
    return lerp(c, float3(.90, .95, .97), crest * .42);
}

#endif
