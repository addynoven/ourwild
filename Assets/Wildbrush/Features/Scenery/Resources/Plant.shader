// Grass takes the colour of the ground under it; bushes, ferns and flowers keep their own.
Shader "Wildbrush/Plant"
{
    Properties { _Pictures ("Pictures", 2DArray) = "" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Card.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);

            CardOut Vert(CardIn v)
            {
                return Stand(v, .12, .45, v.data.w < .5 ? .10 : .04, v.data.w < .5 ? 1.3 : .9);
            }

            float4 Frag(CardOut i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv, i.data.x);
                float a = Coverage(t.a, .45);
                clip(a - .02);
                float3 ink = t.rgb / max(t.a, .01);
                float3 c;
                if (i.data.w < .5)
                {
                    float2 p = float2(i.w.x, -i.w.z);
                    float3 g = GroundColor(i.w.xz) * (.82 + .36 * fb(p * float2(2.2, 5.)));
                    c = g * lerp(1., 1.75 * ink.r + .55, smoothstep(.05, .9, i.uv.y));
                    float golden = lerp(ShadeAt(i.w.xz).g, smoothstep(8., -6., i.w.x), _SunPatch);
                    c = lerp(c, c + float3(.20, .12, .03), smoothstep(.55, .95, ink.r) * smoothstep(.4, 1., i.uv.y) * golden);
                }
                else
                {
                    c = ink * i.color.rgb * lerp(.45, 1.05, smoothstep(0., .6, i.uv.y));
                }
                return float4(Fogged(Foreground(c, i.w), i.w), a);
            }
            ENDHLSL
        }
    }
}
