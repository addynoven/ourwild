// Small silver fish, and their shadows on the sand. after Shadeland (MIT), props/fish.js: the bend of the body in the
// vertex shader, the silver flash when a fish turns, and the soft shadow below. The outline is the analytic half-height
// of his fish (no drawn texture), and the tail fork is left out. Colours go through Air.hlsl, so day, evening and night
// work by themselves, and deeper water dims the fish.
// Two materials share this shader: _Shadow 0 for the fish (body strips, placed in the vertex shader from their data),
// _Shadow 1 for the shadows (strips already placed on the sand by the CPU).
Shader "Wildbrush/Fish"
{
    Properties { _Shadow ("Shadow", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Air.hlsl"

            float _Shadow;

            // The water is painted as an opaque sheet that shows its own bed, so what swims under it would be hidden.
            // A point below is drawn where the eye's ray to it crosses the surface: the same place on screen, at the
            // surface's depth, so that the pier, the boat and the shore still stand in front.
            float4 Sunk(float3 p)
            {
                float top = -.78 + .15; // sea level and the swell
                float3 eye = _WorldSpaceCameraPos;
                if (p.y < top && eye.y > top) p = eye + (p - eye) * ((eye.y - top) / (eye.y - p.y));
                return TransformWorldToHClip(p);
            }

            // Body length (m) of the fish, the usual fish length in the same units as Shadeland's.
            static const float TAIL = .83;
            static const float GLEAM_R = .88, GLEAM_G = 1.03, GLEAM_B = 1.07;

            // Half the height of the body at x (in fish lengths, nose at 0): Shadeland's outline, analytic.
            float HalfHeight(float x)
            {
                float t = saturate(x / TAIL);
                return (.098 * pow(abs(sin(3.14159265 * pow(saturate(t * .95 + .02), .75))), .95) + .005 + .008 * t) * pow(min(t / .09, 1.), .5);
            }

            struct A
            {
                float4 p : POSITION;
                float4 d : TEXCOORD0; // body: x, y, z, heading. shadow: along, across, strength, shown (lengths)
                float4 k : TEXCOORD1; // body: length (m), tail phase, tail swing, body curve (1/m)
                float4 s : TEXCOORD2; // body: seed, shown, water depth (m). shadow: unused
            };

            struct V
            {
                float4 cs : SV_POSITION;
                float3 w : TEXCOORD0;
                float2 at : TEXCOORD1; // along and across, in fish lengths
                float4 k : TEXCOORD2;  // turn (curve), seed, shown, depth
                float3 n : TEXCOORD3;
            };

            V Vert(A a)
            {
                V o;
                if (_Shadow > .5)
                {
                    // The shadow strip is already on the sand (world space), with its strength and shown in d.
                    o.w = a.p.xyz;
                    o.at = a.d.xy;
                    o.k = float4(0, 0, a.d.w, a.d.z);
                    o.n = float3(0, 1, 0);
                    o.cs = Sunk(o.w);
                    return o;
                }

                float2 at = float2(a.p.x * 1.2 - .1, (a.p.y - .5) * .4);
                float3 mid = float3(a.d.x, a.d.y, a.d.z);
                float len = a.k.x;
                float2 fwd = float2(cos(a.d.w), sin(a.d.w));
                // Spine of the swimming fish, in fish lengths, on the water plane: a bend that grows towards the tail.
                float q = clamp(at.x, 0., 1.1);
                float wave = sin(a.k.y - at.x * 4.6) * a.k.z * (.12 + q * q);
                float bend = clamp(a.k.w * len, -.09, .09) * (q * q - .16);
                float2 spine = fwd * (.5 - at.x) + float2(-fwd.y, fwd.x) * (wave + bend);
                // The strip faces the viewer.
                float3 toEye = _WorldSpaceCameraPos - mid;
                float3 s = cross(toEye, float3(fwd.x, 0., fwd.y));
                float3 side = s / max(length(s), 1e-4);
                float3 p = mid + (float3(spine.x, 0., spine.y) + side * at.y) * len;

                o.w = p;
                o.at = at;
                o.k = float4(a.k.w, a.s.x, a.s.y, a.s.z);
                o.n = side;
                o.cs = Sunk(p);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float u = i.at.x, v = i.at.y;
                float px = max(fwidth(v), 1e-4);
                float body = smoothstep(px, -px, abs(v) - HalfHeight(u)) * step(-.1, u) * step(u, TAIL * 1.02);
                float3 view = normalize(_WorldSpaceCameraPos - i.w);

                if (_Shadow > .5)
                {
                    // A soft shadow on the sand, blue, with the strength and the shown fade from the CPU (k.w, k.z).
                    float soft = max(px * 2., .05);
                    float a = smoothstep(-soft, soft, HalfHeight(u) + .05 - abs(v)) * step(-.1, u) * step(u, TAIL * 1.1);
                    float3 shade = float3(.12, .36, .52);
                    return float4(shade, a * .55 * i.k.w * i.k.z);
                }

                // Dark blue back and flank, so that a fish shows against the pale water, with one silver streak.
                float run = saturate((u - .1) / .72), taper = sqrt(4. * run * (1. - run));
                float soft = max(px * .5, .05);
                float3 c = lerp(float3(.20, .36, .50), float3(.10, .20, .34), smoothstep(-soft, soft, v - .34));
                float3 gleam = float3(GLEAM_R, GLEAM_G, GLEAM_B);
                c = lerp(c, gleam, smoothstep(soft, -soft, abs(v - .04) - .028 * taper) * step(.001, taper));
                // The flash: a fish that turns catches the sun along its flank.
                float turn = saturate(abs(i.k.x) * 1.4);
                c = lerp(c, gleam, turn * .35 * smoothstep(-.6, .2, v));
                // Seen through deeper water it is dimmer and bluer.
                float deep = saturate(i.k.w / 3.);
                c = lerp(c, c * float3(.55, .76, .86), deep * .7);
                float3 L = float3(.66, .70, .82) + float3(1., .66, .44) * .28 * saturate(_LightDir.y + .2);
                float3 lit = Foreground(c * L, i.w);
                float alpha = body * i.k.z;
                clip(alpha - .01);
                return float4(Fogged(lit, i.w), alpha);
            }
            ENDHLSL
        }
    }
}
