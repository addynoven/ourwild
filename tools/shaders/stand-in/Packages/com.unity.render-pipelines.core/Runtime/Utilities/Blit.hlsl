#ifndef STUB_BLIT
#define STUB_BLIT
// Only what our full-screen passes use of the engine's file of this name.
Texture2D _BlitTexture; float4 _BlitTexture_TexelSize, _BlitScaleBias; float _BlitMipLevel;
struct Attributes { uint vertexID : SV_VertexID; };
struct Varyings { float4 positionCS : SV_POSITION; float2 texcoord : TEXCOORD0; };
Varyings Vert(Attributes i)
{
    Varyings o;
    float2 uv = float2((i.vertexID << 1) & 2, i.vertexID & 2);
    o.positionCS = float4(uv * 2 - 1, 0, 1);
    o.texcoord = uv;
    return o;
}
#endif
