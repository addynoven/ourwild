#ifndef WILDBRUSH_SAND
#define WILDBRUSH_SAND

// The land brushes' file. Painted ground: called at the end of GroundColor in Air.hlsl.

// r = sand, g = grass, b = bare rock, each 0 to 1 (WorldData, Layer.Ground). Set by Land/CoastView.
TEXTURE2D(_GroundMap);
SAMPLER(sampler_GroundMap);
float _HasPaint;

float3 GroundPainted(float2 world)
{
    return _HasPaint > .5 ? SAMPLE_TEXTURE2D_LOD(_GroundMap, sampler_GroundMap, (world - _ShadeRect.xy) * _ShadeRect.z, 0).rgb : 0.;
}

float3 PaintedGround(float3 c, float2 world) { return c; }

#endif
