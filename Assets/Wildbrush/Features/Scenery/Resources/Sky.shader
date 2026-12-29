// The air, thin streaked clouds, and three far treelines, each paler than the one before.
Shader "Wildbrush/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Air.hlsl"

            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };

            V Vert(float4 p : POSITION)
            {
                V o;
                o.cs = TransformObjectToHClip(p.xyz);
                o.dir = p.xyz;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                return float4(SkyColor(normalize(i.dir)), 1);
            }
            ENDHLSL
        }
    }
}
