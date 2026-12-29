Shader "Wildbrush/Water"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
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
                float3 v = i.w - _WorldSpaceCameraPos;
                float d = length(v);
                v /= d;
                float2 q = float2(i.w.x, -i.w.z);
                float2 f1 = q - float2(0, _Now * .22), f2 = q - float2(0, _Now * .12);
                float a = fb(f1 * float2(.35, 1.1) + fb(f2 * .5) * 1.6);
                float x = AirX(v);
                float3 c = lerp(float3(.05, .33, .48), AirAt(x, abs(v.y) + .05 + a * .18),
                                .42 + .45 * pow(1. - abs(v.y), 3.));
                c = lerp(c, float3(.06, .26, .42), smoothstep(.45, .62, fb(float2(f2.x * .55, f2.y * .12) + 4.)) * .45);
                float foam = smoothstep(.57, .63, a) * smoothstep(.75, .66, a);
                float near = d - (_FogStart - 7.);
                c = lerp(c, float3(.80, .97, .95), foam * .34 * smoothstep(60., 8., near));
                c = lerp(c, float3(1., .86, .70), smoothstep(.6, .7, fb(f1 * float2(.7, 2.4) + 11.)) * .35 * smoothstep(.5, -.1, v.x));
                float above = Above();
                if (above > 0.)
                {
                    // Pale at the banks, deep in the middle, with strokes of light drifting down it.
                    float wet = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, (i.w.xz - _ShadeRect.xy) * _ShadeRect.z, 0).a;
                    float wob = fb(q * .25);
                    float3 top = lerp(float3(.30, .62, .66), float3(.07, .27, .52), smoothstep(.35, .95, wet + (wob - .5) * .35));
                    top = lerp(top, float3(.62, .76, .72), smoothstep(.55, .2, wet + (wob - .5) * .3) * .6);
                    float s = ns(float2(q.x * 1.5 + ns(q * .2) * 3., q.y * .3 - _Now * .3));
                    float s2 = ns(float2(q.x * .55 + 9. + wob * 2., q.y * .11 - _Now * .1));
                    top *= 1. + (s2 - .5) * .45;
                    top = lerp(top, float3(.78, .93, .95), smoothstep(.64, .86, s) * .5);
                    top = lerp(top, float3(.98, .76, .62), smoothstep(.3, -.9, x) * (.35 + .4 * smoothstep(.5, .8, s2)));
                    c = lerp(c, top, above);
                }
                return float4(Fogged(c, i.w), 1);
            }
            ENDHLSL
        }
    }
}
