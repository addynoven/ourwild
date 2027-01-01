// The PC look over the finished picture (Scenery/PcLook.cs, PcAirPass.cs): fog that light can be seen in, marched
// at half size against the sun's shadow map, then bloom and the grade.
// The march, the jitter and the depth-aware upsample follow Cristian Qiu's Unity-URP-Volumetric-Light (MIT,
// https://github.com/CristianQiu/Unity-URP-Volumetric-Light), rewritten for this game's own haze (CREDITS.md).
Shader "Hidden/Wildbrush/PcAir"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #pragma target 3.5
        #define WILDBRUSH_PC
        #include "Air.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        TEXTURE2D_FLOAT(_CameraDepthTexture);
        float4 _PcTexel;  // xy = one texel of what is read
        float4 _PcFogCool, _PcFogMid, _PcFogWarm; // rgb = the fog away from the light, beside it and towards it
        float4 _PcSkyGold; // rgb = the light round the low sun, a = how much
        float4 _PcSkyCool, _PcSkyWarm; // rgb = high up, away from the light and towards it; a = how much of the old sky gives way
        float4 _PcFog;    // x = thickness, y = metres it falls off upwards, z = what the light adds, w = how far it is marched
        float4 _PcGrade;  // x = exposure, y = contrast (a power), z = saturation, w = corners
        float4 _PcLift;   // rgb = the navy that nothing is darker than, a = bloom
        float4 _PcTone[9];     // rgb = the colour of each brightness out of doors, darkest first (PcTone.cs)
        float4 _PcToneRoom[9]; // the same for a room by night
        float4 _PcInside; // x = exposure in a room, y = contrast there, z = saturation, w unused

        float3 Tap(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }

        float RawDepth(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r; }

        bool IsSky(float raw)
        {
#if UNITY_REVERSED_Z
            return raw < 1e-6;
#else
            return raw > .999999;
#endif
        }

        float3 WorldAt(float2 uv, float raw)
        {
#if !UNITY_REVERSED_Z
            raw = lerp(UNITY_NEAR_CLIP_VALUE, 1., raw);
#endif
            return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
        }
        ENDHLSL

        Pass // 0: the march, at half size. rgb = light the air adds, a = what is left of the thing behind
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // Cool away from the light, violet between, warm towards it.
            float3 AirColour(float towards)
            {
                float3 c = lerp(_PcFogCool.rgb, _PcFogMid.rgb, smoothstep(-.1, .6, towards));
                return lerp(c, _PcFogWarm.rgb, smoothstep(.55, 1., towards));
            }

            // The sky of the PC look: the air's own colour at the horizon, deeper overhead.
            float3 SkyAt(float3 v, float towards)
            {
                float3 high = lerp(_PcSkyCool.rgb, _PcSkyWarm.rgb, smoothstep(.2, 1., towards));
                float3 c = lerp(AirColour(towards), high, smoothstep(.02, .45, v.y));
                c = lerp(c, _PcSkyGold.rgb, _PcSkyGold.a * pow(saturate(towards), 5.) * exp(-v.y * v.y * 14.));
                // Soft long clouds.
                float cloud = smoothstep(.48, .74, fb(float2(v.x * 2.2 + v.z * .9 + _Now * .004, v.y * 11.))) * smoothstep(.03, .16, v.y);
                return lerp(c, c * 1.16 + float3(.07, .02, .035), cloud * .7);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float raw = RawDepth(i.texcoord);
                float3 w = WorldAt(i.texcoord, raw), eye = _WorldSpaceCameraPos;
                float3 v = w - eye;
                float d = length(v);
                v /= max(d, 1e-4);
                bool sky = IsSky(raw);
                float room = _RoomCount > .5 ? RoomAt(eye).x : 0.;

                float towards = -AirX(v) / .9;
                float3 own = AirColour(towards);
                float most = min(sky ? _PcFog.w * .7 : d, _PcFog.w);
                const int Steps = 24;
                float jitter = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(.06711056, .00583715))));
                float3 got = 0;
                float left = 1., before = 0.;
                // The eye's own feet: the fog lies on the ground it stands on.
                float floorAt = eye.y - 2.2;
                float wet = 1. + .5 * _Weather.x * _SkyLook.y;
                for (int k = 0; k < Steps; k++)
                {
                    // Short steps near by, long ones far off.
                    float t = (k + 1.) / Steps;
                    float next = most * lerp(t, t * t, .6);
                    float step_ = next - before;
                    float3 p = eye + v * (before + step_ * jitter);
                    before = next;
                    float h = max(p.y - floorAt, 0.);
                    float bank = .7 + .6 * ns(p.xz * .045 + _Now * .01);
                    float away = distance(p.xz, eye.xz);
                    // Clear where one walks, thick among the far trunks, thinner up in the crowns.
                    float thick = _PcFog.x * wet * (exp(-h / _PcFog.y) * bank + .05) * (.04 + .96 * smoothstep(16., 38., away)) * (1. - room);
                    float through = exp(-thick * step_);
                    float seen = PcSunSeen(p);
                    // The air glows by itself, deep in the woods too; the sun only adds to it.
                    float3 lit = own * lerp(1.1, .85, saturate(h / 14.)) * (1. + _PcFog.z * seen * saturate(towards));
                    got += left * (1. - through) * lit;
                    // Fires, windows and lanterns glow in the air round them.
                    float3 glow = 0;
                    for (int n = 0; n < (int)_SpotCount; n++)
                    {
                        float near = saturate(1. - distance(p, _SpotLights[n].xyz) / max(_SpotLights[n].w * .8, .1));
                        glow += _SpotColours[n].rgb * (near * near * near);
                    }
                    glow /= 1. + max(glow.r, max(glow.g, glow.b));
                    got += left * glow * (step_ * (.012 + .35 * thick) * (1. - .8 * room));
                    // Dust in the moonlight of a room: seen only where the window lets the moon in.
                    if (room > 0.) got += float3(.10, .14, .36) * (room * _Night * seen * min(step_, 1.) * .045);
                    left *= through;
                }
                if (sky)
                {
                    // The old sky keeps a little of its clouds and stars, and gives way low down entirely.
                    float k = lerp(.97, _PcSkyCool.a, smoothstep(.0, .35, v.y)) * (1. - room);
                    got += left * SkyAt(v, towards) * k;
                    left *= 1. - k;
                }
                else
                {
                    // The far air, as the game's haze has it: it hides where the land and the trees end.
                    float f = 1. - exp(-pow(max(d - _FogStart, 0.) * _FogDensity * wet, 1.15));
                    if (_DreamAir.z > 0.) f = min(f, lerp(1., lerp(.55, 1., smoothstep(60., 86., d)), _DreamAir.z));
                    if (_DreamHigh > 0.) f = min(f, lerp(1., lerp(.2, 1., HighFar(d)), _DreamHigh));
                    if (_LandEnd.y > 0.) f = max(f, smoothstep(_LandEnd.x, _LandEnd.y, length(w.xz)));
                    f *= 1. - room;
                    got = got * (1. - f) + lerp(own, SkyAt(v, towards), smoothstep(.62, 1., f)) * f * left;
                    left *= 1. - f;
                    // Far land stands in layers whatever its height: blue to violet, each paler, into the sky.
                    float aerial = min(1. - exp(-max(d - 55., 0.) * .0055), .93) * (1. - room);
                    float3 away = lerp(AirColour(min(towards, .55)), _PcSkyCool.rgb, .2);
                    away = lerp(away, SkyAt(float3(v.x, max(v.y, 0.), v.z), towards), smoothstep(.5, .93, aerial));
                    got = got * (1. - aerial) + away * aerial;
                    left *= 1. - aerial;
                }
                return float4(got, left);
            }
            ENDHLSL
        }

        Pass // 1: the air laid over the picture, by the four half-size pixels that are about as far off
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_PcFogMap);
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float here = LinearEyeDepth(RawDepth(uv), _ZBufferParams);
                float2 base = (floor(uv / _PcTexel.xy - .5) + .5) * _PcTexel.xy;
                float4 sum = 0;
                float total = 0;
                for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                {
                    float2 at = base + float2(x, y) * _PcTexel.xy;
                    float2 off = 1. - abs(uv - at) / _PcTexel.xy;
                    float there = LinearEyeDepth(RawDepth(at), _ZBufferParams);
                    float weight = max(off.x * off.y, .01) / (.05 + abs(there - here) / max(here, 1.) * 20.);
                    sum += SAMPLE_TEXTURE2D_LOD(_PcFogMap, sampler_LinearClamp, at, 0) * weight;
                    total += weight;
                }
                sum /= total;
                return float4(Tap(uv) * sum.a + sum.rgb, 1);
            }
            ENDHLSL
        }

        Pass // 2: shrink, keeping what is brighter than _PcCut
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float _PcCut;
            float4 Frag(Varyings i) : SV_Target
            {
                float3 c = 0;
                for (int y = -1; y <= 1; y += 2)
                for (int x = -1; x <= 1; x += 2)
                    c += Tap(i.texcoord + float2(x, y) * _PcTexel.xy);
                c *= .25;
                float most = max(c.r, max(c.g, c.b));
                return float4(c * saturate((most - _PcCut) / max(most, 1e-3) * 2.), 1);
            }
            ENDHLSL
        }

        Pass // 3: blur one way
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 _PcAlong;
            float4 Frag(Varyings i) : SV_Target
            {
                float3 c = 0;
                float total = 0;
                for (int k = -6; k <= 6; k++)
                {
                    float w = exp(-k * k / 18.);
                    c += Tap(i.texcoord + _PcAlong.xy * k) * w;
                    total += w;
                }
                return float4(c / total, 1);
            }
            ENDHLSL
        }

        Pass // 4: bloom, soft far distance, contrast, colour, navy shade and dark corners
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_PcBloom);
            TEXTURE2D(_PcSoft);

            float Bright(float3 c) { return dot(c, float3(.299, .587, .114)); }

            // The row's colour of just this brightness.
            float3 ToneOf(float l, float room)
            {
                float3 c = lerp(_PcTone[0].rgb, _PcToneRoom[0].rgb, room);
                float at = Bright(c);
                for (int k = 1; k < 9; k++)
                {
                    float3 b = lerp(_PcTone[k].rgb, _PcToneRoom[k].rgb, room);
                    float bt = Bright(b);
                    c = lerp(c, b, saturate((l - at) / max(bt - at, 1e-3)));
                    at = bt;
                }
                return lerp(c, 1., saturate((l - at) / max(1. - at, 1e-3)));
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 c = Tap(uv);
                float far = LinearEyeDepth(RawDepth(uv), _ZBufferParams);
                c = lerp(c, SAMPLE_TEXTURE2D_LOD(_PcSoft, sampler_LinearClamp, uv, 0).rgb, .45 * smoothstep(45., 160., far));
                c += SAMPLE_TEXTURE2D_LOD(_PcBloom, sampler_LinearClamp, uv, 0).rgb * _PcLift.a;
                float room = _RoomCount > .5 ? RoomAt(_WorldSpaceCameraPos).x : 0.;
                float3 grade = lerp(_PcGrade.xyz, _PcInside.xyz, room);
                // Contrast round a low middle: the near dark, the glow between the trunks bright.
                float lum = dot(c, float3(.3, .55, .15));
                float want = pow(max(lum, 0.) / .5, grade.y) * .5 * grade.x;
                c *= want / max(lum, 1e-4);
                lum = want;
                c = max(lum + (c - lum) * grade.z, 0.);
                // Leaves and grass are a deep teal green, never yellow.
                float leafy = saturate((c.g - c.r * 1.02) * 12.) * saturate((c.g - c.b) / max(c.g, 1e-3) * 2.5);
                c = lerp(c, c * float3(.55, .96, 1.) + float3(0., 0., c.g * .22), leafy * (1. - room));
                // Never burnt out, never black.
                c = c < .75 ? c : .75 + .25 * (1. - exp(-(c - .75) / .25));
                c += _PcLift.rgb * (1. - saturate(c * 3.));
                float2 off = float2(uv.x - .5, (uv.y - .55) * 1.1);
                float g = smoothstep(.28, .75, length(off)) * _PcGrade.w;
                c = lerp(c, c * float3(.25, .28, .5), g);
                // Colour by brightness: a third of its own hue, the rest the row's. Fire, lamps, windows and the low
                // sun are warm and bright and keep theirs; lit grass keeps more of its teal.
                float l = Bright(c);
                float warm = smoothstep(.14, .34, c.r - c.b) * smoothstep(.18, .38, l);
                float grass = saturate((c.g - c.r) * 5.) * smoothstep(.14, .32, l);
                float night = room * _Night;
                float take = .65 * (1. - warm) * (1. - .45 * grass) * (1. - .7 * (room - night));
                c = lerp(c, ToneOf(l, night), take);
                float2 px = floor(uv * _ScreenParams.xy);
                return float4(c + (frac(sin(dot(px, float2(12.9898, 78.233))) * 43758.5453) - .5) / 255., 1);
            }
            ENDHLSL
        }

        Pass // 5: for -pcdump: metres from the eye, the sun on the surface, the sun along the way to it
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                float raw = RawDepth(i.texcoord);
                float3 eye = _WorldSpaceCameraPos, v = WorldAt(i.texcoord, raw) - eye;
                float d = length(v);
                v /= max(d, 1e-4);
                bool sky = IsSky(raw);
                if (sky) d = 1e6;
                float seen = sky ? 1. : PcSunSeen(eye + v * d);
                float to = min(d, 90.), from = min(10., to), along = 0.;
                for (int k = 0; k < 64; k++) along += PcSunSeen(eye + v * lerp(from, to, (k + .5) / 64.));
                return float4(d, seen, along / 64., 1);
            }
            ENDHLSL
        }

        Pass // 6: the painted evening (PcRow.cs). Sky, mist and the things by their brightness, over the game's parts
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 _PcSkyLow[12], _PcSkyHighRow[12], _PcMist[12], _PcCrown[12], _PcShadeRow[12], _PcWarmRow[12]; // rgb, a = place
            // The mist: 48 m thick, 16 m clear before it, 3.2 m high. The same for every hour.
            float _PcNightRow;
            float4 _PcCloud, _PcStrip;
            float _PcFloor;

            #define RAMP(name, at, out_) float3 out_ = name[0].rgb; { for (int k = 1; k < 12; k++) out_ = lerp(out_, name[k].rgb, saturate(((at) - name[k - 1].a) / max(name[k].a - name[k - 1].a, 1e-4))); }
            #define ORDER(a, b) { float t = min(a, b); b = max(a, b); a = t; }

            float Lum(float3 c) { return dot(c, float3(.299, .587, .114)); }

            // Smooth noise in cells that close round the whole circle (around of them).
            float Lattice(float2 p, float around)
            {
                float2 i = floor(p), f = p - i;
                f = f * f * (3. - 2. * f);
                float4 x = fmod(fmod(float4(i.x, i.x + 1., i.x, i.x + 1.), around) + around, around);
                float4 y = i.y + float4(0, 0, 1, 1);
                float4 h = frac(sin(x * 127.1 + y * 311.7) * 43758.5453);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float raw = RawDepth(uv);
                float3 w = WorldAt(uv, raw), v = w - _WorldSpaceCameraPos;
                float d = length(v);
                v /= max(d, 1e-4);
                bool sky = IsSky(raw);
                d = sky ? 900. : min(d, 900.);
                float2 s = normalize(_PcToLight.xz + float2(1e-5, 0)), flat_ = v.xz / max(length(v.xz), 1e-4);
                float ang = degrees(acos(clamp(dot(flat_, s), -1., 1.)));
                float e = degrees(asin(clamp(v.y, -1., 1.)));

                if (sky)
                {
                    // Bright peach low and near the sun, pink, then a dusty blue away from it and overhead.
                    RAMP(_PcSkyLow, ang, low)
                    RAMP(_PcSkyHighRow, ang, high)
                    float3 S = lerp(low, high, smoothstep(.10, .62, v.y));
                    // Few long flat clouds with hard edges.
                    float az = degrees(atan2(v.x, v.z)) + _Now * .15;
                    float n = .62 * Lattice(float2(az + e * .6, e * 4.2) / 22.5, 16.) + .38 * Lattice(float2(az + 40., e * 4.2 + 9.) / 8., 45.);
                    float cloud = smoothstep(.60, .625, n) * smoothstep(3., 8., e);
                    float3 lit = lerp(S * 1.03, _PcCloud.rgb, saturate(.75 - smoothstep(20., 90., ang) * .45));
                    S = lerp(S, lit, cloud * .9);
                    // Stars at night, where no cloud is.
                    float star = step(.9993, frac(sin(dot(floor(float2(az - _Now * .15, e) / .13), float2(127.1, 311.7))) * 43758.5453));
                    return float4(S + star * smoothstep(8., 30., e) * (1. - cloud) * .6 * _PcNightRow, 1);
                }

                // The things: simple and navy; the sun's patches a violet warm.
                float3 col = Tap(uv);
                float p[9];
                for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                    p[y * 3 + x] = Lum(Tap(uv + float2(x - 1, y - 1) * 3. / _ScreenParams.xy));
                ORDER(p[1], p[2]) ORDER(p[4], p[5]) ORDER(p[7], p[8]) ORDER(p[0], p[1]) ORDER(p[3], p[4]) ORDER(p[6], p[7])
                ORDER(p[1], p[2]) ORDER(p[4], p[5]) ORDER(p[7], p[8]) ORDER(p[0], p[3]) ORDER(p[5], p[8]) ORDER(p[4], p[7])
                ORDER(p[3], p[6]) ORDER(p[1], p[4]) ORDER(p[2], p[5]) ORDER(p[4], p[7]) ORDER(p[4], p[2]) ORDER(p[6], p[4])
                ORDER(p[4], p[2])
                float own = Lum(col);
                // Flat further off; close to the eye the blades of grass keep their shapes.
                float near = 1. - smoothstep(5., 18., d);
                float l = lerp(lerp(own, p[4], .65), saturate(p[4] + (own - p[4]) * 1.9), near);
                float seen = PcSunSeen(w);
                RAMP(_PcShadeRow, l, shade)
                RAMP(_PcWarmRow, l, warm)
                float3 T = lerp(shade, warm, seen * .55 * smoothstep(0., .25, l));
                float3 mine = col / max(own, .02) * Lum(T);
                T = .88 * T + .12 * saturate(mine);
                // Long thin strips of low warm light over the ground, running with the light.
                float2 run = float2(dot(w.xz, float2(-s.y, s.x)) / 1.1, dot(w.xz, s) / 17.);
                float strip = smoothstep(.66, .80, Lattice(run, 4096.)) * (1. - smoothstep(.5, 1.6, w.y - _PcFloor))
                    * smoothstep(4., 9., d) * (1. - smoothstep(45., 80., d));
                T = lerp(T, _PcStrip.rgb * saturate(.45 + l * 1.8), strip * (.2 + .55 * seen) * saturate(l * 7. + .25));
                T *= 1. - .45 * exp(-d / 9.) * (1. - seen * .6);
                // By night what fire, lamps and windows light stays warm.
                float fire = smoothstep(.14, .34, col.r - col.b) * smoothstep(.18, .38, own) * _PcNightRow;
                T = lerp(T, col, fire);

                // Mist by distance and height: blue low down, rose and violet where the sky shines into the crowns.
                float h = max(w.y - _PcFloor, 0.);
                RAMP(_PcMist, ang, mist)
                RAMP(_PcCrown, ang, crown)
                RAMP(_PcSkyLow, ang, glow)
                float3 F = lerp(mist, crown, smoothstep(2.5, 15., h) * .75);
                F = lerp(F, lerp(crown, glow, .45), smoothstep(90., 420., d));
                // The far woods stay to be seen: what is dark in them is a shade deeper than the mist, less far off.
                F *= lerp(1., lerp(lerp(.76, .9, smoothstep(150., 700., d)), 1., smoothstep(.04, .22, own)), smoothstep(70., 170., d));
                float k = 1. - exp(-max(d - 16., 0.) / 48.);
                k = saturate(k + (1. - k) * .9 * exp(-h / 3.2) * smoothstep(22., 58., d));
                // The ground stays dark near by: the mist is a bright band behind it.
                k *= 1. - .55 * (1. - smoothstep(0., 1.2, h)) * (1. - smoothstep(28., 70., d));
                // It pools in drifts about the feet of the trees.
                k = saturate(k + (1. - k) * .35 * exp(-h / 1.6) * smoothstep(26., 45., d) * smoothstep(.4, .75, Lattice(w.xz / 9. + _Now * .02, 4096.)));
                k *= 1. - fire;
                return float4(lerp(T, F, k), 1);
            }
            ENDHLSL
        }

        Pass // 7: shrink to a quarter, keeping only what is over the bloom's threshold
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                float3 c = 0;
                for (int y = -1; y <= 1; y += 2)
                for (int x = -1; x <= 1; x += 2)
                    c += max(Tap(i.texcoord + float2(x, y) * _PcTexel.xy) - .55, 0.);
                return float4(c * .25, 1);
            }
            ENDHLSL
        }

        Pass // 8: the painted picture's bloom and blue-black corners, laid over the graded one by its weight
        {
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_PcBloom);
            float _PcWeight;
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 c = Tap(uv);
                c += SAMPLE_TEXTURE2D_LOD(_PcBloom, sampler_LinearClamp, uv, 0).rgb * .35 * (1. - c);
                float3 v = WorldAt(uv, RawDepth(uv)) - _WorldSpaceCameraPos;
                float ahead = max(dot(v, -UNITY_MATRIX_V[2].xyz), 1e-4);
                float2 at = float2(dot(v, UNITY_MATRIX_V[0].xyz) * abs(UNITY_MATRIX_P._m00), dot(v, UNITY_MATRIX_V[1].xyz) * abs(UNITY_MATRIX_P._m11)) / ahead;
                float r = length(float2(at.x, (at.y + .05) * .9));
                c = lerp(c, c * float3(.16, .18, .45), smoothstep(.55, 1.25, r) * .85);
                float2 px = floor(uv * _ScreenParams.xy);
                return float4(c + (frac(sin(dot(px, float2(12.9898, 78.233))) * 43758.5453) - .5) / 255., _PcWeight);
            }
            ENDHLSL
        }
    }
}
