// The slim pines on the far land of the PC look (Land/FarPines.cs): flat, dark, one shape. The painted mist over
// them (PcAir.shader) makes them pale, layer behind layer. Without the PC look they are not there.
Shader "Hidden/Wildbrush/PcFarPine"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        float4 Vert(float4 at : POSITION) : SV_POSITION
        {
#if defined(WILDBRUSH_PC)
            return TransformObjectToHClip(at.xyz);
#else
            return float4(0, 0, 0, 0);
#endif
        }
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag() : SV_Target { return float4(0, .008, .05, 1); }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(float4 at : SV_POSITION) : SV_Target { return at.z; }
            ENDHLSL
        }
    }
}
