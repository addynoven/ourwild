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
        float _PcSteps;   // of the march (PcLook.cs): few under "light", where the fog is the simple one
        float4 _PcGrade;  // x = exposure, y = contrast (a power), z = saturation, w = corners
        float4 _PcLift;   // rgb = the navy that nothing is darker than, a = bloom
        float4 _PcTone[9];     // rgb = the colour of each brightness out of doors, darkest first (PcTone.cs)
        float4 _PcToneRoom[9]; // the same for a room by night
        float4 _CabinSky; // y = 1 while the eye is at the cabin, whose night is painted as it shall look (PcRoom.hlsl)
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
                int steps = _PcSteps > .5 ? (int)_PcSteps : 24;
                bool simple = steps < 12; // no shafts, no grain
                float jitter = simple ? .5 : frac(52.9829189 * frac(dot(i.positionCS.xy, float2(.06711056, .00583715))));
                float3 got = 0;
                float left = 1., before = 0.;
                // The eye's own feet: the fog lies on the ground it stands on.
                float floorAt = eye.y - 2.2;
                float wet = 1. + .5 * _Weather.x * _SkyLook.y;
                [loop] for (int k = 0; k < steps; k++)
                {
                    // Short steps near by, long ones far off.
                    float t = (k + 1.) / steps;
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
                    // In a room by day nothing of it is seen: no need to ask for shadows.
                    float seen = 1.;
                    if (!simple && (room < .99 || _Night > .01)) seen = PcSunSeen(p);
                    // The air glows by itself, deep in the woods too; the sun only adds to it.
                    float3 lit = own * lerp(1.1, .85, saturate(h / 14.)) * (1. + _PcFog.z * seen * saturate(towards));
                    got += left * (1. - through) * lit;
                    // Fires, windows and lanterns glow in the air round them.
                    float3 glow = 0;
                    for (int n = 0; n < (int)_SpotCount; n++)
                    {
                        float near = saturate(1. - distance(p, _SpotLights[n].xyz) / max(_SpotLights[n].w * .7, .1));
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
                float take = .65 * (1. - warm) * (1. - .45 * grass) * (1. - .7 * (room - night)) * (1. - night * step(.5, _CabinSky.y));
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
            float _PcNightRow, _PcRiseRow, _PcDayRow;
            float4 _PcCloud, _PcStrip, _PcGround0, _PcGround1, _PcGround2, _PcRowMore; // x = sun on what stands, y = corners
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

            // A few small lights afloat about the eye; they stay where they are in the world as one walks by.
            float3 Specks(float3 v, float d)
            {
                float3 eye = _WorldSpaceCameraPos, got = 0;
                for (int n = 0; n < 28; n++)
                {
                    float3 r = frac(sin((n + 1.) * float3(12.9898, 78.233, 39.425)) * 43758.5453);
                    float3 p;
                    p.xz = eye.xz + (frac(r.xz - eye.xz / 24. + _Now * .004 * (r.zx - .5) + .5) - .5) * 24.;
                    p.y = _PcFloor + .4 + 3.2 * r.y + .25 * sin(_Now * (.5 + r.x) + n);
                    float3 to = p - eye;
                    float far = length(to);
                    if (far < 2.5 || far > d || dot(to, v) <= 0.) continue;
                    float off = length(cross(v, to / far));
                    got += float3(1., .82, .55) * (exp(-off * off / (.0016 * .0016)) + .18 * exp(-off / .006))
                        * (1. - smoothstep(8., 12., far)) * (.6 + .4 * sin(_Now * 1.7 + n * 2.4));
                }
                return got;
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
                    // Small flat puffs with rounded ends, softly wavy below, in three loose groups about the sun.
                    float az = degrees(atan2(s.x * flat_.y - s.y * flat_.x, dot(flat_, s))) + _Now * .15;
                    // degrees beside the sun, degrees up, half the length
                    static const float3 puffs[13] =
                    {
                        float3(36, 25, 5.2), float3(43, 23.2, 3.4), float3(30, 22.4, 2.6), float3(47, 27, 2.2), float3(25, 27.6, 1.8),
                        float3(-18, 16, 4.2), float3(-25, 14.6, 3), float3(-11, 13.8, 2.2), float3(-31, 17.4, 1.6),
                        float3(9, 34, 3.6), float3(16, 32.4, 2.4), float3(1, 32.8, 1.7), float3(-64, 27, 4.6)
                    };
                    float cloud = 0.;
                    for (int n = 0; n < 13; n++)
                    {
                        float a = puffs[n].z * (1. + 1.9 * _PcDayRow), x = (az - puffs[n].x) / a;
                        if (abs(x) >= 1.) continue;
                        // A fourth as high as it is long; the round top twice as high as the underside.
                        float tall = a * lerp(.36, .2, _PcDayRow), round = sqrt(1. - x * x);
                        float y = e - puffs[n].y;
                        float top = tall * round * (1. + .18 * sin(x * 4.2 + n * 2.1));
                        float under = -round * tall * (.42 + .14 * sin(x * 9. + n));
                        cloud = max(cloud, saturate(min((top - y) * 14., (y - under) * lerp(14., 1.3, _PcDayRow))));
                    }
                    // By day paler towards the horizon.
                    S = lerp(S, S + (1. - S) * .3, _PcDayRow * (1. - smoothstep(0., .4, v.y)));
                    float3 lit = lerp(S * 1.03, _PcCloud.rgb, lerp(saturate(.75 - smoothstep(20., 90., ang) * .45), .82, max(_PcDayRow, _PcNightRow * .8)));
                    S = lerp(S, lit, cloud * .9);
                    // The sun at its rising, and the light about it.
                    float from = degrees(acos(clamp(dot(v, normalize(_SunDisc.xyz + float3(0, 1e-4, 0))), -1., 1.)));
                    S = lerp(S, float3(1., .94, .71), _PcRiseRow * (.55 * exp(-from / 7.) + .3 * exp(-from / 22.)));
                    S = lerp(S, float3(1., .98, .87), _PcRiseRow * smoothstep(1.7, 1.45, from));
                    // The moon by night.
                    float3 moon = normalize(_MoonDisc.xyz + float3(0, 1e-4, 0));
                    float off = degrees(acos(clamp(dot(v, moon), -1., 1.)));
                    S += float3(.75, .88, 1.) * (smoothstep(1.35, 1.2, off) + .18 * exp(-off / 4.)) * _PcNightRow;
                    // Stars at night, where no cloud is.
                    float star = step(.9993, frac(sin(dot(floor(float2(az - _Now * .15, e) / .13), float2(127.1, 311.7))) * 43758.5453));
                    S += Specks(v, d);
                    return float4(S + star * smoothstep(8., 30., e) * (1. - cloud) * .6 * _PcNightRow, 1);
                }

                // The things: simple and navy; the sun's patches a violet warm.
                float3 col = Tap(uv);
                float winter = SeasonWeights().y;
                float other = 1. - _PcDayRow - _PcRiseRow - _PcNightRow; // the evening's share
                if (winter > 0.)
                {
                    // The deep violet of shade on snow: a softer, clearer blue.
                    float bright = Lum(col);
                    float violet = smoothstep(.35, .75, (col.b - col.r) / max(col.b, .05)) * smoothstep(.04, .12, bright);
                    violet *= .5 * _PcDayRow + .8 * _PcRiseRow + .75 * other + .35 * _PcNightRow;
                    float3 soft = float3(1.02, 1.25, 1.62) * _PcDayRow + float3(1.12, 1.28, 2.25) * _PcRiseRow
                                + float3(1., 1.28, 2.44) * other + float3(.55, 1.05, 1.90) * _PcNightRow;
                    col = lerp(col, bright * soft, violet * winter);
                }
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
                float3 T = lerp(shade, warm, seen * _PcRowMore.x * smoothstep(0., .25, l));
                float3 mine = col / max(own, .02) * Lum(T);
                T = .88 * T + .12 * saturate(mine);
                // The ground near the eye is the row's own deep colour, without the sun's violet.
                float ground = (1. - smoothstep(2.5, 4.5, w.y - _PcFloor)) * (1. - smoothstep(55., 85., d));
                float3 earth = lerp(_PcGround0.rgb, _PcGround1.rgb, smoothstep(0., .18, l));
                earth = lerp(earth, _PcGround2.rgb, smoothstep(.18, .5, l));
                earth = lerp(earth, shade, smoothstep(.55, .9, l));
                T = lerp(T, earth, ground);
                // Near by things keep their own colours: green grass, brown bark, red caps, the cabin's wood, and the sun's
                // patches as they fall on them. The hour only tints and deepens them; the blue belongs to the shade and the mist.
                float3 hour = float3(.92, 1.10, 1.34) * _PcDayRow + float3(1.45, 1.45, 1.62) * _PcRiseRow
                            + float3(1.42, 1.74, 1.78) * other + float3(.55, .95, 1.60) * _PcNightRow;
                float3 white = float3(1.04, 1.06, 1.12) * _PcDayRow + float3(1.30, 1.34, 1.46) * _PcRiseRow
                             + float3(1.28, 1.42, 1.50) * other + float3(.55, .95, 1.60) * _PcNightRow;
                hour = lerp(hour, white, winter); // over snow
                float3 kept = pow(saturate(own + (col - own) * 1.15), 1.3) * hour;
                kept += float3(0., .004, .045) * (1. - saturate(own * 3.));
                kept = kept / (1. + .25 * kept);
                T = lerp(T, kept, lerp(.82, .92, winter) - .42 * _PcNightRow);
                if (winter > 0.)
                {
                    // The hour deepens blue once more; on snow its shade stays a clear, pale blue.
                    float shady = smoothstep(.35, .7, (T.b - T.r) / max(T.b, .05)) * smoothstep(.16, .28, Lum(Tap(uv)))
                                * (.5 * _PcDayRow + .9 * _PcRiseRow + .9 * other);
                    T = lerp(T, Lum(T) * float3(.98, 1.27, 2.40), shady * winter);
                }
                T *= 1. - .45 * exp(-d / 9.) * (1. - seen * .6) * (1. - .75 * ground);
                // One rule for every fire, lamp and lantern: its light is added to the thing's own colour and fades out
                // evenly. Nothing is painted over, so a thing keeps its grain, its colour and its dark side.
                float3 sum = 0.;
                float hued = smoothstep(.02, .30, (col.r - col.b) / max(max(col.r, max(col.g, col.b)), .03));
                for (int n = 0; n < (int)_SpotCount; n++)
                {
                    float q = saturate(1. - distance(w, _SpotLights[n].xyz) / max(_SpotLights[n].w, .1));
                    // A lamp in a room lights out here only what the picture shows warm already: no wall lets it through.
                    sum += _SpotColours[n].rgb * (q * q * .7 * lerp(1., hued, RoomAt(_SpotLights[n].xyz).x));
                }
                float3 G = SoftLight(sum) * (1. + .2 * _Night);
                // The thing's own colour: what the picture shows, less the light that fell on it there.
                float3 bare = col / (lerp(float3(.60, .55, .55), float3(.25, .35, .50), _PcNightRow) + G);
                float3 skin = saturate(lerp(bare, Lum(bare), .25));
                float g = Lum(G);
                float lit_ = g / (g + .8) * max(_PcNightRow, .5 * (1. - _PcDayRow));
                float3 flame = lerp(float3(1.15, .50, .17), float3(1.35, .78, .33), smoothstep(.05, .5, lit_));
                float3 add = skin * flame * (2.4 * lit_);
                float3 burnt = T * (1. - min(1.5 * lit_, .92)) + add / (1. + .35 * add);
                // Snow by a fire: pale gold close to it, rose further out, and then the night's blue again; not sand.
                // By the light as it falls, not as SoftLight evens it out, or all of it has one colour.
                float pale = Lum(bare), most = max(bare.r, max(bare.g, bare.b)), least = min(bare.r, min(bare.g, bare.b));
                float snowy = winter * smoothstep(.22, .44, pale) * (1. - smoothstep(.4, .65, (most - least) / max(most, .05)));
                float falls = Lum(sum) * max(_PcNightRow, .5 * (1. - _PcDayRow));
                float warmed = smoothstep(.42, 1.25, falls);
                float3 shine = lerp(float3(1.15, .62, .88), float3(2.45, 1.75, 1.12), smoothstep(.50, 1.25, falls));
                pale = min(pale, .85);
                float3 still = lerp(T, T * .45 + pale * float3(.165, .22, .44), smoothstep(.02, .18, falls));
                T = lerp(burnt, lerp(still, pale * shine * 1.05, warmed), snowy);
                // Only what shines itself keeps the picture's brightness: flames, lamp glass, lit windows.
                float fire = smoothstep(.14, .34, col.r - col.b) * _PcNightRow
                           * max(smoothstep(.85, 1.25, max(bare.r, bare.g)), smoothstep(.62, .82, own));
                T = lerp(T, col, fire);
                fire = max(fire, .7 * lit_);

                // Mist by distance and height: blue low down, rose and violet where the sky shines into the crowns.
                float h = max(w.y - _PcFloor, 0.);
                RAMP(_PcMist, ang, mist)
                RAMP(_PcCrown, ang, crown)
                RAMP(_PcSkyLow, ang, glow)
                // One soft glow with no pattern in it: it gathers a little under the feet of the eye's own ground,
                // where the far trees stand, and thins upward.
                float low = w.y - _PcFloor;
                float up = smoothstep(1., 16., low) * .75;
                // The far pines take the colour the sky has behind them, rose near the sun.
                up = max(up, .55 * smoothstep(55., 130., d) * smoothstep(-2., 7., low));
                up = max(up, .9 * _PcRiseRow * smoothstep(50., 110., d) * smoothstep(0., 9., low));
                float3 F = lerp(mist, crown, up);
                F = lerp(F, lerp(crown, glow, .45), smoothstep(90., 420., d));
                float pooled = exp(-abs(low + 2.) / 5.5) * smoothstep(24., 45., d) * (1. - smoothstep(65., 150., d));
                F = saturate(F * (1. + .22 * pooled));
                // The far woods stay to be seen: what is dark in them is a shade deeper than the mist, less far off.
                F *= lerp(1., lerp(lerp(.72, .92, smoothstep(60., 600., d)), 1., smoothstep(.04, .22, own)), smoothstep(55., 130., d));
                // By night a teal glow low behind the trees, strongest here and there round the eye.
                float2 round_ = w.xz - _WorldSpaceCameraPos.xz;
                float here = smoothstep(.35, .75, Lattice(float2(atan2(round_.x, round_.y) / 6.2831853 * 17. + 17., 3.5), 17.));
                float teal = _PcNightRow * exp(-abs(low + 1.) / 7.) * smoothstep(28., 55., d) * (1. - smoothstep(150., 320., d));
                F = lerp(F, float3(.19, .82, .85), teal * (.3 + .65 * here));
                // In winter it begins a little nearer, or the bare trunks are a wall of needles.
                float k = 1. - exp(-max(d - lerp(16., 12., winter), 0.) / lerp(52., 44., winter));
                k = saturate(k + (1. - k) * .75 * exp(-max(low, 0.) / 4.5) * smoothstep(22., 55., d));
                k = max(k, teal * (.55 + .4 * here));
                // The ground stays clear and dark near by.
                k *= 1. - .9 * ground * (1. - smoothstep(18., 40., d));
                k *= 1. - fire;
                return float4(lerp(T, F, k) + Specks(v, d), 1);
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
            float _PcWeight, _PcNightRow;
            float4 _PcRowMore;
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 c = Tap(uv);
                c += SAMPLE_TEXTURE2D_LOD(_PcBloom, sampler_LinearClamp, uv, 0).rgb * .35 * (1. - c);
                float3 v = WorldAt(uv, RawDepth(uv)) - _WorldSpaceCameraPos;
                float ahead = max(dot(v, -UNITY_MATRIX_V[2].xyz), 1e-4);
                float2 at = float2(dot(v, UNITY_MATRIX_V[0].xyz) * abs(UNITY_MATRIX_P._m00), dot(v, UNITY_MATRIX_V[1].xyz) * abs(UNITY_MATRIX_P._m11)) / ahead;
                float r = length(float2(at.x, (at.y + .05) * .9));
                // Blue-black below, a dusty blue in the upper corners.
                float upper = smoothstep(-.1, .8, at.y) * (1. - .8 * _PcNightRow);
                float3 corner = lerp(c * float3(.16, .18, .45), c * float3(.34, .52, .70) + float3(.04, .09, .17), upper);
                c = lerp(c, corner, smoothstep(.55, 1.25, r) * _PcRowMore.y);
                float2 px = floor(uv * _ScreenParams.xy);
                return float4(c + (frac(sin(dot(px, float2(12.9898, 78.233))) * 43758.5453) - .5) / 255., _PcWeight);
            }
            ENDHLSL
        }
    }
}
