#ifndef STUB_CORE
#define STUB_CORE
// Only what our shaders use of the engine's library, so that their HLSL can be checked without the engine.
#define TEXTURE2D(n) Texture2D n
#define TEXTURE2D_ARRAY(n) Texture2DArray n
#define TEXTURE2D_FLOAT(n) Texture2D n
#define TEXTURE2D_SHADOW(n) Texture2D n
#define SAMPLE_TEXTURE2D_SHADOW(t, s, p) t.SampleCmpLevelZero(s, (p).xy, (p).z)
#define UNITY_NEAR_CLIP_VALUE (-1.0)
#define TEXTURE2D_X(n) Texture2D n
#define SAMPLER(n) SamplerState n
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define SAMPLE_TEXTURE2D_BIAS(t, s, uv, b) t.SampleBias(s, uv, b)
#define SAMPLE_TEXTURE2D_X_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define SAMPLE_TEXTURE2D_ARRAY(t, s, uv, i) t.Sample(s, float3(uv, i))
#define SAMPLE_TEXTURE2D_ARRAY_LOD(t, s, uv, i, l) t.SampleLevel(s, float3(uv, i), l)
#define SAMPLE_TEXTURE2D_ARRAY_BIAS(t, s, uv, i, b) t.SampleBias(s, float3(uv, i), b)
#define LOAD_TEXTURE2D(t, p) t.Load(int3(p, 0))
SamplerState sampler_LinearClamp, sampler_LinearRepeat, sampler_PointClamp, sampler_PointRepeat;
#define UNITY_VERTEX_INPUT_INSTANCE_ID uint instanceID : SV_InstanceID;
#define UNITY_VERTEX_OUTPUT_STEREO
#define UNITY_SETUP_INSTANCE_ID(v)
#define UNITY_TRANSFER_INSTANCE_ID(a, b)
#define UNITY_REVERSED_Z 0
#define half float
#define half2 float2
#define half3 float3
#define half4 float4
#define real float
#define real3 float3
#define real4 float4
#define PI 3.14159265
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v)
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v)
float4x4 unity_MatrixInvVP, unity_ObjectToWorld, unity_WorldToObject, unity_MatrixVP, unity_MatrixV, unity_MatrixP;
#define UNITY_MATRIX_VP unity_MatrixVP
#define UNITY_MATRIX_I_VP unity_MatrixInvVP
#define UNITY_MATRIX_V unity_MatrixV
#define UNITY_MATRIX_P unity_MatrixP
#define UNITY_MATRIX_M unity_ObjectToWorld
float3 _WorldSpaceCameraPos; float4 _ZBufferParams, _ScreenParams, _ProjectionParams, _Time;
float3 TransformObjectToWorld(float3 p) { return mul(unity_ObjectToWorld, float4(p, 1)).xyz; }
float3 TransformWorldToObject(float3 p) { return mul(unity_WorldToObject, float4(p, 1)).xyz; }
float3 TransformObjectToWorldNormal(float3 n) { return normalize(mul((float3x3)unity_ObjectToWorld, n)); }
float3 TransformObjectToWorldDir(float3 n) { return normalize(mul((float3x3)unity_ObjectToWorld, n)); }
float4 TransformWorldToHClip(float3 p) { return mul(unity_MatrixVP, float4(p, 1)); }
float4 TransformObjectToHClip(float3 p) { return TransformWorldToHClip(TransformObjectToWorld(p)); }
float LinearEyeDepth(float d, float4 z) { return 1. / (z.z * d + z.w); }
float3 TransformWorldToView(float3 p) { return mul(unity_MatrixV, float4(p, 1)).xyz; }
float3 ComputeWorldSpacePosition(float2 uv, float d, float4x4 m) { float4 p = mul(m, float4(uv * 2. - 1., d, 1)); return p.xyz / p.w; }
float2 ComputeNormalizedDeviceCoordinates(float3 p, float4x4 m) { float4 c = mul(m, float4(p, 1)); return c.xy / c.w * .5 + .5; }
float2 GetNormalizedScreenSpaceUV(float4 p) { return p.xy / _ScreenParams.xy; }
#endif
