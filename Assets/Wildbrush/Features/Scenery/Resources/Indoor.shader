// The inside of a cabin: painted surfaces in warm pools of light from the fire and the lamps, the
// cool evening at the windows, and dark corners. All measures are the cabin's own.
Shader "Wildbrush/Indoor"
{
    Properties
    {
        _Pictures ("Pictures", 2DArray) = "" {}
        _Lamp0 ("Table lamp", Float) = 1
        _Lamp1 ("Loft lamp", Float) = 1
        _Flare ("Fresh log", Float) = 0
    }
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
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float _Lamp0, _Lamp1, _Flare;
            float4 _WindowLight;
            float4 _Foot[16];   // x0, x1, z0, z1 of furniture
            float4 _FootUp[16]; // x: the floor each stands on
            float _FootCount;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float4 color : COLOR; };

            V Vert(A a)
            {
                V o;
                o.p = a.p.xyz;
                o.cs = TransformObjectToHClip(a.p.xyz);
                o.n = a.n;
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            float3 Light(float3 p, float3 n, float3 from, float3 colour, float fall)
            {
                float3 l = from - p;
                float d = length(l);
                return colour * (.3 + .7 * saturate(dot(n, l / max(d, 1e-3)))) / (1. + d * d * fall);
            }

            float4 Frag(V i) : SV_Target
            {
                float3 p = i.p, n = normalize(i.n);
                float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                if (dot(n, eye - p) < 0) n = -n;
                int slice = (int)(i.uv.z + .5);
                float3 t = SAMPLE_TEXTURE2D_ARRAY(_Pictures, sampler_Pictures, i.uv.xy, slice).rgb;
                float3 c = slice >= 4 ? t * i.color.rgb : i.color.rgb * t * 1.62;

                float glow = i.color.a;
                if (glow > .1)
                {
                    float on = glow < .4 ? _Lamp0 : glow < .65 ? _Lamp1 : .9 + .1 * sin(_Now * 7. + p.x * 40. + p.z * 31.);
                    return float4(i.color.rgb * lerp(.35, 1.15, on), 1);
                }

                // Brush marks, so that no surface is one flat colour.
                c *= .84 + .32 * fb(p.xz * 3.7 + p.y * float2(2.9, 4.3));

                float under = step(p.y, 2.55) * step(p.z, .1); // below the loft floor
                float over = step(2.66, p.y) * step(p.z, .12);  // up in the loft
                float flicker = .9 + .14 * ns(float2(_Now * 5.3, .5)) + .07 * sin(_Now * 13.1) - .07;

                float3 L = lerp(float3(.27, .22, .30), float3(.42, .35, .40), n.y * .5 + .5);
                float3 dusk = _WindowLight.rgb;
                L += Light(p, n, float3(-1.95, 1.7, -1.55), dusk, 1.1) * .75;
                L += Light(p, n, float3(1.95, 1.7, -1.55), dusk, 1.1) * .75;
                L += Light(p, n, float3(0, 4.2, -1.5), dusk, .8) * .8 * (1. - under);
                L += Light(p, n, float3(-2.05, .7, .75), float3(1., .47, .17) * (2.3 + 1.7 * _Flare) * flicker, .55) * (1. - over * .45);
                L += Light(p, n, float3(.3, 1.45, .98), float3(1., .66, .33) * 1.35 * _Lamp0, 1.2) * (1. - over * .85);
                L += Light(p, n, float3(-.7, 3.55, -1.62), float3(1., .64, .34) * 1.5 * _Lamp1, 1.3) * (1. - under);
                L += Light(p, n, float3(2.05, .6, -1.55), float3(1., .42, .14) * .6, 2.5) * (1. - over);

                // Corners fall away into shade.
                float3 away = float3(2.76 - abs(p.x), p.y - .17, 1.84 - abs(p.z));
                float3 near = smoothstep(-.05, .6, away);
                float ao = lerp(.74, 1., near.x) * lerp(.8, 1., near.y) * lerp(.74, 1., near.z);
                ao *= 1. - under * .14 * smoothstep(1.7, 2.5, p.y);

                // And things sit on the floor: a soft shadow round their feet.
                if (n.y > .6)
                    for (int k = 0; k < (int)_FootCount; k++)
                    {
                        if (abs(p.y - _FootUp[k].x) > .06) continue;
                        float4 b = _Foot[k];
                        float2 q = abs(p.xz - (b.xz + b.yw) * .5) - (b.yw - b.xz) * .5;
                        float d = length(max(q, 0.)) + min(max(q.x, q.y), 0.);
                        ao *= lerp(.5, 1., smoothstep(-.16, .2, d));
                    }

#ifdef WILDBRUSH_PC
                if (_PcDream > .5 && _Night > 0.)
                {
                    float3 night = lerp(float3(.07, .08, .26), float3(.12, .14, .38), n.y * .5 + .5) + dusk * .12;
                    night += Light(p, n, float3(-2.05, .7, .75), float3(1., .47, .17) * (2.3 + 1.7 * _Flare) * flicker, 2.4);
                    night += Light(p, n, float3(.3, 1.45, .98), float3(1., .66, .33) * 1.35 * _Lamp0, 4.) * (1. - over * .85);
                    night += Light(p, n, float3(-.7, 3.55, -1.62), float3(1., .64, .34) * 1.5 * _Lamp1, 4.) * (1. - under);
                    L = lerp(L, night, _Night);
                }
#endif
                c *= L * ao;
                c /= 1. + max(c - .62, 0.) * .55; // the bright side of the fire keeps its colour
                return float4(NoBurn(0, c), 1); // Classic on the PC's graphics: nothing burns out (ClassicPc.cs)
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #define WILDBRUSH_PC
            #include "Air.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float _Lamp0, _Lamp1, _Flare;
            float4 _WindowLight;
            float4 _Foot[16];   // x0, x1, z0, z1 of furniture
            float4 _FootUp[16]; // x: the floor each stands on
            float _FootCount;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float4 color : COLOR; };

            V Vert(A a)
            {
                V o;
                o.p = a.p.xyz;
                o.cs = TransformObjectToHClip(a.p.xyz);
                o.n = a.n;
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            float3 Light(float3 p, float3 n, float3 from, float3 colour, float fall)
            {
                float3 l = from - p;
                float d = length(l);
                return colour * (.3 + .7 * saturate(dot(n, l / max(d, 1e-3)))) / (1. + d * d * fall);
            }

            V Cast(A a) { V o = Vert(a); o.cs = PcCast(TransformObjectToWorld(o.p), normalize(TransformObjectToWorldNormal(o.n))); return o; }
            float4 Depth(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #include "Air.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float _Lamp0, _Lamp1, _Flare;
            float4 _WindowLight;
            float4 _Foot[16];   // x0, x1, z0, z1 of furniture
            float4 _FootUp[16]; // x: the floor each stands on
            float _FootCount;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float4 color : COLOR; };

            V Vert(A a)
            {
                V o;
                o.p = a.p.xyz;
                o.cs = TransformObjectToHClip(a.p.xyz);
                o.n = a.n;
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            float3 Light(float3 p, float3 n, float3 from, float3 colour, float fall)
            {
                float3 l = from - p;
                float d = length(l);
                return colour * (.3 + .7 * saturate(dot(n, l / max(d, 1e-3)))) / (1. + d * d * fall);
            }

            float4 Depth(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
