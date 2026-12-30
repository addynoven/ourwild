// The inside of a lighthouse, after the cabin's Indoor shader: evening at the small windows, warm pools
// from the lantern, the desk lamp, the stove and the great lamp. All measures are the tower's own
// (World/LighthousePlan.cs).
Shader "Wildbrush/LighthouseIndoor"
{
    Properties
    {
        _Pictures ("Pictures", 2DArray) = "" {}
        _Lamp0 ("Desk lamp", Float) = 1
        _Lamp1 ("Lantern", Float) = 1
        _Flare ("Stoked stove", Float) = 0
        _Big ("Great lamp", Float) = 0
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
            #pragma multi_compile _ WILDBRUSH_PHONE
            #include "../../Resources/Air.hlsl"

            TEXTURE2D_ARRAY(_Pictures);
            SAMPLER(sampler_Pictures);
            float _Lamp0, _Lamp1, _Flare, _Big;
            float _Raise; // how far the floors stand above the heights written here
            float4 _WindowLight;
            float4 _Windows[8]; // xyz, w: 1 if it is a window
            float4 _Feet[12];   // xyz of a thing on a floor, w: how wide

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float4 color : COLOR; float3 w : TEXCOORD3; };

            V Vert(A a)
            {
                V o;
                o.p = a.p.xyz;
                o.w = TransformObjectToWorld(a.p.xyz);
                o.cs = TransformWorldToHClip(o.w);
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
                float3 q = p; // for the noise
                p.y -= _Raise;
                eye.y -= _Raise;

                float glow = i.color.a;
                if (glow > .1)
                {
                    float on = glow < .4 ? _Lamp0 : glow < .65 ? _Lamp1 : .9 + .1 * sin(_Now * 7. + p.x * 40. + p.z * 31.);
                    return float4(i.color.rgb * lerp(.35, 1.15, on), 1);
                }

                // Brush marks, so that no surface is one flat colour.
                c *= .84 + .32 * fb(p.xz * 3.7 + p.y * float2(2.9, 4.3));

                float below = step(p.y, 8.3);                 // the stair and the ground room
                float room = step(8.3, p.y) * step(p.y, 11.9); // the round room
                float high = step(11.9, p.y);                 // the lamp room
                float flicker = .93 + .1 * ns(float2(_Now * 5.3, .5)) + .04 * sin(_Now * 13.1) - .03;

                float3 L = lerp(float3(.21, .18, .27), float3(.35, .30, .37), n.y * .5 + .5);
                float3 dusk = _WindowLight.rgb;
                for (int k = 0; k < 8; k++)
                    if (_Windows[k].w > .5)
                        L += Light(p, n, _Windows[k].xyz - float3(0, _Raise, 0), dusk, 1.6) * .6 * step(abs(p.y + _Raise - _Windows[k].y), 2.3);
                // All glass round the top: the sky fills it.
                L += (dusk * .7 + lerp(_SkyMi0.rgb, _SkyHi0.rgb, n.y * .5 + .5) * .38) * high;
                L += Light(p, n, float3(-.48, 3.2, 1.75), float3(1., .60, .28) * 2.1 * _Lamp1, 1.1) * below;
                L += Light(p, n, float3(1.6, 6.7, -.93), float3(1., .60, .28) * 1.8 * _Lamp1, 1.1) * below;
                L += Light(p, n, float3(.14, 10.45, 2.0), float3(1., .62, .30) * .7, 3.) * room;
                L += Light(p, n, float3(1.6, 9.5, -.52), float3(1., .66, .33) * 1.5 * _Lamp0, .9) * room;
                L += Light(p, n, float3(-.22, 8.95, 1.5), float3(1., .47, .17) * (.9 + 1.5 * _Flare) * flicker, 1.1) * room;
                L += Light(p, n, float3(0, 13.45, 0), float3(1., .86, .56) * 2.3 * _Big, .35) * high;
                L += float3(.16, .12, .06) * _Big * high;
                // Daylight from the open door.
                L += Light(p, n, float3(0, 2.2, -2.1), dusk, .9) * .6 * below;

                // The curve of the wall falls away into shade.
                float ao = high > .5 ? 1. : lerp(.76, 1., smoothstep(-.02, .5, 2.2 - length(p.xz)));
                // And things sit on the floor: a soft shadow round their feet.
                if (n.y > .6)
                    for (int k = 0; k < 12; k++)
                        if (abs(q.y - _Feet[k].y) < .06)
                            ao *= lerp(.45, 1., smoothstep(_Feet[k].w * .4, _Feet[k].w * 1.25, length(q.xz - _Feet[k].xz)));

                c *= L * ao;
                c /= 1. + max(c - .62, 0.) * .55;
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
