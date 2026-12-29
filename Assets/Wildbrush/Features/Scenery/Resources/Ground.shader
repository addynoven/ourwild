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

            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float crest : TEXCOORD2; };

            V Vert(float4 p : POSITION, float3 n : NORMAL, float2 shape : TEXCOORD0)
            {
                V o;
                o.n = n;
                o.crest = shape.x;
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
                float above = Above();
                if (above > 0.)
                {
                    // Hills: warm on the sun's side, cool away from it, a light crest.
                    float lit = dot(normalize(i.n), sun) - sun.y;
                    c = GroundPaint(i.w);
                    c = lerp(c, c * float3(1.9, 1.4, 1.) + float3(.09, .055, .015), saturate(lit * 2.6));
                    c = lerp(c, c * float3(.52, .58, .92), saturate(-lit * 2.4));
                    c = lerp(c, c * 1.2 + float3(.06, .07, .08), smoothstep(1.5, 10., i.w.y) * .6);
                    c += float3(.20, .14, .09) * saturate(i.crest * 1.6) * smoothstep(1., 3., i.w.y);
                    float3 v = normalize(i.w - _WorldSpaceCameraPos);
                    c *= lerp(float3(1, 1, 1), float3(1.45, 1.1, .88), smoothstep(.5, -.9, AirX(v)));
                    c = RowMist(c, i.w, .6);
                }
                return float4(Fogged(Foreground(c, i.w), i.w), 1);
            }
            ENDHLSL
        }
    }
}
