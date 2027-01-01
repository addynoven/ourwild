#ifndef STUB_SHADOWS
#define STUB_SHADOWS
// Only what our shaders use of the engine's file of this name.
Texture2D _MainLightShadowmapTexture;
SamplerComparisonState sampler_LinearClampCompare;
float4 TransformWorldToShadowCoord(float3 w) { return float4(w, 1); }
float3 ApplyShadowBias(float3 w, float3 n, float3 l) { return w + n * .01 + l * .01; }
#endif
