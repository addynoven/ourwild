Shader "Wildbrush/Ground"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Air.hlsl"

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; };

            V Vert(float4 p : POSITION)
            {
                V o;
                o.w = TransformObjectToWorld(p.xyz);
                o.cs = TransformWorldToHClip(o.w);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                // Slopes catch or lose the low sun, so hills read as hills; flat ground is unchanged.
                float3 n = normalize(cross(ddy(i.w), ddx(i.w)));
                if (n.y < 0) n = -n;
                float3 sun = normalize(float3(-.75, .5, .25));
                float3 c = GroundPaint(i.w) * clamp(1. + (dot(n, sun) - sun.y) * .7, .55, 1.4);
                return float4(Fogged(Foreground(c, i.w), i.w), 1);
            }
            ENDHLSL
        }
    }
}
