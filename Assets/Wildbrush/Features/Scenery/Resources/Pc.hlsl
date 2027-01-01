#ifndef WILDBRUSH_PC_INCLUDED
#define WILDBRUSH_PC_INCLUDED

// The PC's graphics (keyword WILDBRUSH_PC, Scenery/PcLook.cs): the sun's and the moon's real shadows, and the passes
// that cast them. Shade is a colour: in Dreamy what the light does not reach turns navy, in Classic a little darker.
#define _MAIN_LIGHT_SHADOWS_CASCADE 1
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float4 _PcShade;  // rgb = what shadow does to a colour
float4 _PcSunned; // rgb = what the direct light does to it
float4 _PcShadows; // x = one texel of the map, y = how soft in texels, z = metres where shadows end, w = 1: on
float3 _LightDirection;

// 0 to 1: how much shade of trees is painted on this spot of the land.
float PaintedShade(float2 world)
{
    return SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, WindowUv(world), 0).r * InWindow(WindowUv(world));
}

// 0 in shade, 1 in the light.
float PcSunSeen(float3 w)
{
    // No real shadows ("Graphics: light"): under the trees, where the shade is painted, no sun; not all in full sun.
    if (_PcShadows.w < .5) return 1. - PaintedShade(w.xz);
    float far = distance(w, _WorldSpaceCameraPos);
    if (far >= _PcShadows.z) return 1.;
    float4 at = TransformWorldToShadowCoord(w);
    if (at.z <= 0. || at.z >= 1.) return 1.;
    static const float2 ring[8] =
    {
        float2(-.61, -.38), float2(.38, -.61), float2(.61, .38), float2(-.38, .61),
        float2(-.95, .31), float2(-.31, -.95), float2(.95, -.31), float2(.31, .95)
    };
    float spread = _PcShadows.x * _PcShadows.y, seen = 0.;
    for (int k = 0; k < 8; k++)
        seen += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(at.xy + ring[k] * spread, at.z));
    return lerp(seen * .125, 1., smoothstep(_PcShadows.z * .75, _PcShadows.z, far));
}

// Where a corner lands on the shadow map.
float4 PcCast(float3 w, float3 n)
{
    float4 cs = TransformWorldToHClip(ApplyShadowBias(w, n, _LightDirection));
#if UNITY_REVERSED_Z
    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
#else
    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return cs;
}

#endif
