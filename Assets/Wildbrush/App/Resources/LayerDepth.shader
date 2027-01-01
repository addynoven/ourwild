// For -layers: the distance of every pixel along the view, in metres, from the depth of all that was drawn.
Shader "Hidden/Wildbrush/LayerDepth"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 Frag(Varyings i) : SV_Target
            {
                float raw = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, i.texcoord, 0).r;
            #if UNITY_REVERSED_Z
                bool sky = raw <= 0.;
            #else
                bool sky = raw >= 1.;
            #endif
                // LayerRules.Sky
                float d = sky ? 1000000. : LinearEyeDepth(raw, _ZBufferParams);
                return float4(d, 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
