// Rain: fine slanted strokes near the eye, soft curtains far off, and drops from the eaves of every room.
// One mesh (Adventure/Play/Weather), every piece moved here, so it costs the processor nothing.
// Nothing falls in a room that Play.Lamps knows, nor close round an eye that is under some other roof.
Shader "Wildbrush/Rain"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+6" "RenderType" = "Transparent" }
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
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC
            #include "Air.hlsl"

            #define BOX float3(22., 12., 22.)
            #define TILE 120.

            struct A { float4 seed : POSITION; float2 corner : TEXCOORD0; float2 kind : TEXCOORD1; }; // kind: which, rank
            struct V { float4 cs : SV_POSITION; float2 corner : TEXCOORD0; float4 color : COLOR; float2 kind : TEXCOORD1; };

            V Vert(A a)
            {
                V o = (V)0;
                float kind = a.kind.x, rank = a.kind.y, own = frac(a.seed.x * 17.3 + a.seed.z * 5.7);
                float rain = _Weather.x, wet = _Weather.y;
                float3 eye = _WorldSpaceCameraPos;
                // Only down on the land.
                float ground = saturate(1. - Above() * 4.);
                if (ground <= 0. || max(rain, wet) <= 0.) return o;
                // The wind leans it.
                float3 fall = normalize(float3(_Weather2.z, -1., _Weather2.w));
                // What is behind it, a little paler: the strokes are light on dark trees and hardly there on the sky.
                float3 pale = float3(.92, .95, 1.) * (1. - .7 * _Night);
                float3 w, colour;
                float alpha;
                if (kind < .5)
                {
#ifdef WILDBRUSH_PHONE
                    // A phone draws a third of the strokes.
                    if (frac(a.seed.y * 7.) > .34) return o;
#endif
                    // More strokes as it rains harder.
                    if (rank >= rain) return o;
                    float3 low = eye - float3(BOX.x * .5, 4., BOX.z * .5);
                    float3 q = a.seed.xyz * BOX + fall * ((8.5 + 3. * own) * _Now) - low;
                    w = low + q - floor(q / BOX) * BOX;
                    float far = distance(w, eye);
                    alpha = smoothstep(.7, 2.2, far) * smoothstep(BOX.x * .5, BOX.x * .32, far) * smoothstep(_Weather2.y, _Weather2.y + 1.5, far);
                    if (_RoomCount > .5) alpha *= 1. - RoomAt(w).x;
                    alpha *= _RainLook.x * ground;
                    colour = lerp(Air(normalize(float3(w.x - eye.x, 1.5, w.z - eye.z))), pale, .4);
                    // A thin stroke along its fall, wide enough far off to stay a line.
                    float3 side = normalize(cross(fall, w - eye));
                    w += side * (a.corner.x * (.0045 + .003 * own) * (1. + far * .12)) + fall * (a.corner.y * (.22 + .25 * own));
                }
                else if (kind < 1.5)
                {
                    if (rain <= 0.) return o;
                    // Curtains stand in the world and drift with the wind: one walks towards them and through.
                    float2 low2 = eye.xz - TILE * .5;
                    float2 q2 = a.seed.xz * TILE + float2(.6, .25) * _Now - low2;
                    float2 at = low2 + q2 - floor(q2 / TILE) * TILE;
                    float far2 = distance(at, eye.xz);
                    float2 to = (eye.xz - at) / max(far2, 1e-3);
                    float up01 = a.corner.y * .5 + .5;
                    w = float3(at.x, eye.y - 3. + 20. * up01, at.y) + float3(-to.y, 0., to.x) * (a.corner.x * (15. + 10. * own));
                    // Its top leans against the wind, as the strokes do.
                    w.xz -= fall.xz * (20. * up01);
                    alpha = rain * smoothstep(14., 28., far2) * smoothstep(TILE * .5, TILE * .36, far2) * _RainLook.y * ground;
                    float3 way = float3(-to.x, .04, -to.y);
                    colour = lerp(Air(way), MistTint(AirX(way)), .4);
                }
                else
                {
                    // Drops from the eaves, along the top of every room, while it rains and as long as things are wet.
                    if (_RoomCount < .5 || rank >= max(rain, wet * .6)) return o;
                    int r = (int)min(floor(a.seed.y * _RoomCount), _RoomCount - 1.);
                    float3 box = _RoomSizes[r].xyz;
                    float along = a.seed.x * 4., u = frac(along) * 2. - 1.;
                    float2 l = along < 1. ? float2(u * box.x, box.z + .3) : along < 2. ? float2(box.x + .3, u * box.z)
                             : along < 3. ? float2(u * box.x, -box.z - .3) : float2(-box.x - .3, u * box.z);
                    float s, c;
                    sincos(_RoomSizes[r].w, s, c);
                    float t = frac(_Now * (.55 + .5 * own) + own * 9.);
                    w = _Rooms[r].xyz + float3(l.x * c + l.y * s, box.y + .1 - t * t * (2. * box.y + .6), l.y * c - l.x * s);
                    float far3 = distance(w, eye);
                    alpha = (1. - t * t * t) * smoothstep(30., 16., far3) * (1. - RoomAt(w).x) * min(1., _RainLook.x * 2.2) * ground;
                    colour = lerp(Air(normalize(float3(w.x - eye.x, 1.5, w.z - eye.z))), pale, .55);
                    // It lengthens as it falls faster.
                    float3 side3 = normalize(cross(float3(0., 1., 0.), w - eye));
                    w += side3 * (a.corner.x * .007 * (1. + far3 * .1)) + float3(0., a.corner.y * (.025 + .07 * t), 0.);
                }
                o.cs = TransformWorldToHClip(w);
                o.corner = a.corner;
                o.color = float4(colour, alpha);
                o.kind = a.kind;
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float a = i.color.a;
                if (i.kind.x > .5 && i.kind.x < 1.5)
                {
                    // A curtain: soft at every edge, with the grain of falling rain in it.
                    float grain = ns(float2(i.corner.x * 30. + i.corner.y * 4. + i.kind.y * 50., i.corner.y * 2.5 + _Now * 1.4));
                    a *= (1. - i.corner.x * i.corner.x) * smoothstep(-1., -.5, i.corner.y) * smoothstep(1., .2, i.corner.y) * (.5 + .5 * smoothstep(.25, .75, grain));
                }
                else a *= smoothstep(1., .3, abs(i.corner.x)) * smoothstep(1., .5, abs(i.corner.y));
                clip(a - .004);
                float3 rain = i.color.rgb;
#ifdef WILDBRUSH_PC
                // Dreamy's marched fog behind is bright: the rain is to be seen against it.
                if (_PcDream > .5)
                {
                    rain = lerp(rain, float3(.86, .94, 1.), .5);
                    a = saturate(a * 1.8);
                }
#endif
                return float4(rain, a);
            }
            ENDHLSL
        }
    }
}
