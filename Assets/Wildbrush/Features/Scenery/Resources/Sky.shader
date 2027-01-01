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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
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
                float3 d = normalize(i.dir);
                float3 c = SkyColor(d);
                // Stars and the moon stand behind the hills and the clouds; the sun shows when it is up and clear of them.
                float open = _RidgeOpen * (1. - .9 * saturate(_Weather.z));
                if (_Night > .01 && d.y > .1)
                {
                    float2 at = float2(atan2(d.x, d.z) * 90., d.y * 150.);
                    float h = Hash21(int2(floor(at)));
                    // Each has its own place in its square; most are faint points and a few are large. All
                    // alike on a grid they looked like snow.
                    float big = frac(h * 5171.9);
                    big *= big * big;
                    float2 off = frac(at) - .5 - (float2(frac(h * 913.7), frac(h * 371.3)) - .5) * .5;
                    // Round, not wide: a square is wider than high near the horizon.
                    float lean = sqrt(max(1. - d.y * d.y, .3));
                    off *= float2(lean, .6 / lean);
                    float size = lerp(.10, .26, big);
                    float twinkle = .75 + .25 * sin(_Now * 1.7 + h * 80.);
                    // On foot (Look.cs) there are more of them, and brighter.
                    c += step(.962 - .012 * saturate(_LookAirWay.y), h) * smoothstep(size, size * .3, length(off)) * _Night * (1. + _LookAirWay.y) * twinkle
                        * lerp(.35, 1., big) * open * smoothstep(.1, .28, d.y) * float3(.75, .8, .95);
                }
                float moon = dot(d, _MoonDisc.xyz);
                c += (smoothstep(.99955, .9997, moon) * float3(.85, .88, .9) * open + pow(saturate(moon), 300.) * float3(.14, .18, .3)) * _MoonDisc.w;
                float sun = dot(d, _SunDisc.xyz);
                c = lerp(c, float3(1., .96, .82), smoothstep(.99945, .9996, sun) * _SunDisc.w);
                c += pow(saturate(sun), 250.) * float3(.18, .13, .07) * _SunDisc.w;
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
