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
    }
}
