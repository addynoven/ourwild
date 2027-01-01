#ifndef WILDBRUSH_PC_WATER_INCLUDED
#define WILDBRUSH_PC_WATER_INCLUDED

// The water of the PC look, painted over the finished picture (Scenery/PcWater.cs): flat tones in big soft patches
// drawn out along the flow, short pale dashes, the low sun's or the moon's path, soft dark smears under what stands
// at the bank, and a pale broken line wherever it meets land or rock. No second camera: it reads only the depth.
// Included by Water.shader after its rings.

TEXTURE2D_FLOAT(_CameraDepthTexture);
float4 _PcWaterDeep, _PcWaterMid, _PcWaterLight, _PcWaterShallow, _PcWaterFar; // by the hour (PcWater.cs)
float4 _PcWaterPath; // rgb, a = how strong the path of sun or moon is
float4 _PcWaterDash; // rgb, a = how much of the painted mist the far water takes (0 in rain)
float4 _PcMist[12];  // the mist by the angle to the sun (PcRow.cs), a = the angle
float4 _PcWaterRose; // rgb = the sky's colour lying on the water, a = how much
float4 _PcWaterNear; // rgb = deeper water at one's feet, a = how much

float PcRawDepth(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r; }

bool PcNothing(float raw)
{
#if UNITY_REVERSED_Z
    return raw < 1e-6;
#else
    return raw > .999999;
#endif
}

float3 PcSeenAt(float2 uv, float raw)
{
#if !UNITY_REVERSED_Z
    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1., raw);
#endif
    return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
}

// x: land or rock within a hand of here, y: within a metre. Looked up in what is on the screen.
float2 PcShore(float3 w)
{
    float2 hit = 0.;
    float turn = ns(w.xz * 1.7) * 1.2;
    for (int k = 0; k < 10; k++)
    {
        float wide = k < 6 ? 0. : 1.;
        float angle = turn + (wide > .5 ? (k - 6) * 1.5708 + .7 : k * 1.0472);
        float r = wide > .5 ? .8 + .5 * ns(w.xz * .9 + 3.) : .1 + .16 * ns(w.xz * 3.1);
        float3 q = w + float3(cos(angle), 0., sin(angle)) * r;
        float2 uv = ComputeNormalizedDeviceCoordinates(q, UNITY_MATRIX_VP);
        if (any(abs(uv - .5) > .5)) continue;
        float raw = PcRawDepth(uv);
        if (PcNothing(raw)) continue;
        float3 there = PcSeenAt(uv, raw);
        float stands = step(w.y + .015, there.y) * step(there.y, w.y + 2.5) * step(distance(there.xz, q.xz), r * .8 + .18);
        if (wide > .5) hit.y = max(hit.y, stands);
        else hit.x = max(hit.x, stands);
    }
    return hit;
}

// Where the reflected look meets something, the water is a little darker: upright, soft, never a mirror picture.
float PcSmear(float3 w, float3 v)
{
    float3 r = float3(v.x, -v.y, v.z);
    float wobble = (ns(float2(w.x * 1.1 + w.z * .4, w.z * 1.1 - _Now * .35)) - .5) * .05;
    r.xz += float2(-r.z, r.x) * wobble;
    float dark = 0.;
    float t = .7;
    for (int k = 0; k < 9; k++, t *= 1.6)
    {
        float3 p = w + r * t;
        float4 cs = TransformWorldToHClip(p);
        if (cs.w <= 0.) break;
        float2 uv = ComputeNormalizedDeviceCoordinates(p, UNITY_MATRIX_VP);
        if (any(abs(uv - .5) > .5)) break;
        for (int side = -1; side <= 1; side += 2)
        {
            float2 at = uv + float2(side * .006, 0.);
            float raw = PcRawDepth(at);
            if (PcNothing(raw) || LinearEyeDepth(raw, _ZBufferParams) > cs.w - .4) continue;
            // What stands in front of the water but not over it is not mirrored here.
            float3 there = PcSeenAt(at, raw);
            if (there.y < w.y + .3 || distance(there.xz, p.xz) > 3. + t * .5) continue;
            dark += .5 * (1. - k / 14.);
        }
        if (dark > .9) break;
    }
    return saturate(dark);
}

// Patches that lie level to the eye: short the way one looks, wide across it. The water holds two sets, long the way it
// flows and long across it, and each spot shows the one that lies across the look there. Both stay where they are in the
// world, so nothing swims when the eye turns.
float PcLevel(float2 q, float2 look, float narrow, float broad)
{
    float a = fb(float2(q.x * narrow, q.y * broad)) - .5, b = fb(float2(q.x * broad + 31., q.y * narrow)) - .5;
    return .5 + (a * look.x + b * look.y) / length(look);
}

// One thin dash in some cells of a strip of water: x across it, y along it, in metres.
float PcFleck(float2 m, int own)
{
    float2 cells = float2(m.x / 1.7, m.y / 4.2);
    float2 cell = floor(cells), at = cells - cell;
    float h = Hash21(int2(cell) + int2(311 + own, 97));
    if (frac(h * 13.7) >= .42) return 0.;
    float life = sin(3.14159 * frac(_Now * (.10 + .08 * h) + h * 7.));
    float2 mid = float2(.2 + .6 * frac(h * 5.3), .3 + .4 * frac(h * 9.1));
    float thin = max(.028, fwidth(m.x) * .9);
    return life * smoothstep(thin * 1.5, thin * .5, abs(at.x - mid.x) * 1.7)
        * smoothstep(.75, .25, abs(at.y - mid.y) * 4.2 / (.5 + .7 * frac(h * 3.1)));
}

// Classic's water stays as Water.shader painted it, with its own colour and sky. Only what the PC's water has besides
// is laid over it: the soft shore, the drift, the streaks of light and the smear under what stands at the bank.
float4 _PcClassicWater; // strengths (ClassicPc.cs): x = shore, y = dashes, z = path of light, w = smear
float _PcClassicPatch;  // and of the drifting patches

// One more thin layer over those gathered so far.
void PcOver(inout float3 col, inout float a, float3 c, float k)
{
    k = saturate(k);
    col = c * k + col * (1. - k);
    a = k + a * (1. - k);
}

// pale, dark: Classic's sky low down and its deep water, in the air and light of the hour. They come from outside,
// because Fogged asks for the theme itself (see GrassTone in GrassMotion.hlsl).
float4 PcClassicFrag(V i, float3 pale, float3 dark)
{
    float3 v = i.w - _WorldSpaceCameraPos;
    float d = length(v);
    v /= max(d, 1e-4);
    float2 f = float2(i.w.x, -i.w.z);
    float along = f.y - _Now * .22, warp = ns(f * .14) * 4.;
    float2 look = v.xz * v.xz;
    look = look * look * look + 1e-6;
    look /= look.x + look.y;
    float near = smoothstep(75., 20., d);

    float3 col = 0.;
    float a = 0.;
    float n = PcLevel(float2(f.x + warp, along + warp), look, .26, .065);
    PcOver(col, a, dark, _PcClassicPatch * smoothstep(.47, .38, n) * near);
    PcOver(col, a, pale, _PcClassicPatch * smoothstep(.55, .68, n) * near);
    PcOver(col, a, dark, _PcClassicWater.w * PcSmear(i.w, v) * near);

    // The path towards the sun or the moon, broken into flat strokes across the view; not under clouds.
    float2 sunWay = normalize(_PcToLight.xz + float2(1e-5, 0.));
    float towards = saturate(dot(normalize(v.xz + float2(1e-5, 0.)), sunWay));
    float2 across = float2(dot(i.w.xz, float2(sunWay.y, -sunWay.x)), dot(i.w.xz, sunWay));
    float stroke = fb(float2(across.x * .35 + fb(across * .2) * 1.5, across.y * 1.1 + _Now * .16));
    float path_ = pow(towards, 10.) * smoothstep(.44, .56, stroke) + pow(towards, 60.) * .35;
    float3 glow = lerp(lerp(_SunGlow.rgb, float3(1, 1, 1), .25), float3(.75, .85, 1.), _Night);
    PcOver(col, a, glow, _PcClassicWater.z * path_ * (1. - saturate(_Weather.x + _Weather.z)) * smoothstep(110., 40., d));

    float drift = f.y - _Now * .34;
    float fleck = PcFleck(float2(f.x, drift), 0) * look.x + PcFleck(float2(drift, f.x), 57) * look.y;
    PcOver(col, a, pale, _PcClassicWater.y * fleck * near);

    // The soft shore: a pale thin halo round land and rock, and a broken line where they meet.
    float2 shore = PcShore(i.w);
    float sea = 0., coast = 16.;
    if (_HasSea > .5)
    {
        coast = Shore(i.w.xz);
        sea = smoothstep(-3.5, -.8, coast);
    }
    float edge = max(shore.x, sea * smoothstep(.35, .1, abs(coast - .15)));
    float broken = .4 + .6 * smoothstep(.34, .52, ns(i.w.xz * 2.6 + float2(_Now * .25, -_Now * .18)));
    PcOver(col, a, pale, _PcClassicWater.x * shore.y * .3 * smoothstep(60., 15., d));
    PcOver(col, a, lerp(pale, float3(1, 1, 1), .2 * (1. - _Night)), _PcClassicWater.x * edge * broken * smoothstep(110., 40., d));

    col = CavedWater(col / max(a, 1e-4), i.w);
    return float4(col, a * (1. - SeasonIceShare(i.w, sea)));
}

float4 PcWaterFrag(V i) : SV_Target
{
    // Only where the water is what one sees.
    float2 screen = GetNormalizedScreenSpaceUV(i.cs);
    float own = -TransformWorldToView(i.w).z;
    float seen = LinearEyeDepth(PcRawDepth(screen), _ZBufferParams);
    clip(seen - own + .06 + own * .004);
    float3 low = Fogged(lerp(AirAt(AirX(normalize(i.w - _WorldSpaceCameraPos)), .12), float3(1, 1, 1), .4), i.w);
    float3 deepest = Fogged(float3(.05, .20, .30), i.w);
    if (_PcDream < .5) return PcClassicFrag(i, low, deepest);

    float3 v = i.w - _WorldSpaceCameraPos;
    float d = length(v);
    v /= max(d, 1e-4);
    float2 f = float2(i.w.x, -i.w.z);
    float along = f.y - _Now * .22, warp = ns(f * .14) * 4.;

    // Which of the two sets of patches and dashes: looking along x the ones long the way it flows, along z the others.
    float2 look = v.xz * v.xz;
    look = look * look * look + 1e-6;
    look /= look.x + look.y;

    // Two or three flat tones in big soft patches. Near the eye they are softer and fewer.
    float close = 1. - smoothstep(5., 22., d);
    float n = PcLevel(float2(f.x + warp, along + warp), look, .26, .065);
    float3 c = lerp(_PcWaterDeep.rgb, _PcWaterMid.rgb, smoothstep(.40 - .05 * close, .47 + .09 * close, n));
    float pale = PcLevel(float2(f.x + 19., f.y - _Now * .13 + warp), look, .38, .085);
    c = lerp(c, _PcWaterLight.rgb, smoothstep(.60 + .02 * close, .67 + .08 * close, pale) * (1. - .35 * close));
    // The water at one's feet looks down into the deep, and holds some of the sky's colour in level patches.
    float feet = 1. - smoothstep(6., 34., d);
    c = lerp(c, _PcWaterNear.rgb, _PcWaterNear.a * feet);
    float sky = PcLevel(float2(f.x + 53., along * 1.1 + warp), look, .42, .075);
    c = lerp(c, _PcWaterRose.rgb, _PcWaterRose.a * smoothstep(.50, .64, sky) * (1. - smoothstep(30., 90., d)));

    // The metre at the bank: paler and thin, the stones of the bed showing.
    float2 bankUv = WindowUv(i.w.xz);
    float bank = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, bankUv, 0).a * InWindow(bankUv);
    float2 shore = PcShore(i.w);
    float sea = 0., coast = 16.;
    if (_HasSea > .5)
    {
        coast = Shore(i.w.xz);
        sea = smoothstep(-3.5, -.8, coast);
    }
    float shallow = saturate(max(shore.y * .85, smoothstep(.55, .18, bank + (fb(f * .9) - .5) * .25) * (1. - sea)));
    shallow = max(shallow, sea * smoothstep(1.6, .4, coast + (ns(f * 1.3) - .5)));
    if (shallow > 0.)
    {
        float2 p = i.w.xz + v.xz * .25;
        float stone = smoothstep(.60, .68, ns(p * 3.2 + 7.));
        float under = smoothstep(.60, .68, ns(p * 3.2 + float2(7.22, 7.25)));
        float3 bed = _PcWaterShallow.rgb * (1. + (ns(p * 1.1) - .5) * .25);
        bed = lerp(bed, bed * float3(.62, .58, .66), saturate(under - stone) * .8);
        bed = lerp(bed, bed * float3(1.22, 1.10, .96) + .03, stone * .7);
        bed += smoothstep(.62, .75, ns(p * 2.4 + float2(_Now * .3, -_Now * .21))) * .09;
        c = lerp(c, bed, shallow * .88 * smoothstep(60., 15., d));
    }

    // Far off it pales and melts into the mist.
    float3 far = _PcWaterFar.rgb;
    float2 sunWay = normalize(_PcToLight.xz + float2(1e-5, 0.));
    float2 ahead = normalize(v.xz + float2(1e-5, 0.));
    float angle = degrees(acos(clamp(dot(ahead, sunWay), -1., 1.)));
    float3 mist = _PcMist[0].rgb;
    for (int k = 1; k < 12; k++)
        mist = lerp(mist, _PcMist[k].rgb, saturate((angle - _PcMist[k - 1].a) / max(_PcMist[k].a - _PcMist[k - 1].a, 1e-4)));
    far = lerp(far, mist, _PcWaterDash.a * .22);
    float gone = (1. - exp(-max(d - 16., 0.) / 60.)) * .9;
    c = lerp(c, far, gone);

    // The soft dark under trees and rocks.
    c *= lerp(1., float3(.52, .60, .80), PcSmear(i.w, v) * .6 * (1. - gone * .6) * (1. - shallow * .6));

    // The path towards the low sun or the moon: broad, broken into flat strokes across the view.
    float towards = saturate(dot(ahead, sunWay));
    float2 across = float2(dot(i.w.xz, float2(sunWay.y, -sunWay.x)), dot(i.w.xz, sunWay));
    float stroke = fb(float2(across.x * .35 + fb(across * .2) * 1.5, across.y * 1.1 + _Now * .16));
    float path_ = pow(towards, 10.) * (.35 + .65 * smoothstep(.44, .56, stroke)) + pow(towards, 60.) * .35;
    path_ += pow(towards, 4.) * smoothstep(.62, .68, stroke) * .5;
    c = lerp(c, _PcWaterPath.rgb, saturate(path_ * _PcWaterPath.a));

    // Shade lies on it softly.
    c *= lerp(.86, 1., PcSunSeen(i.w));

    // A few short thin dashes that drift with the water, come and go.
    float drift = f.y - _Now * .34;
    float fleck = PcFleck(float2(f.x, drift), 0) * look.x + PcFleck(float2(drift, f.x), 57) * look.y;
    c = lerp(c, _PcWaterDash.rgb, fleck * .8 * smoothstep(75., 20., d));

    // Rings of steps and of rain.
    float rings = max(Rings(i.w.xz) * .7, RainRings(i.w.xz, d) * _Weather.x * _RainLook.z);
    c = lerp(c, _PcWaterDash.rgb, rings);

    // The edge: a thin broken pale line on land and round rocks, there at any hour.
    float edge = max(shore.x, sea * smoothstep(.35, .1, abs(coast - .15)));
    float broken = .4 + .6 * smoothstep(.34, .52, ns(i.w.xz * 2.6 + float2(_Now * .25, -_Now * .18)));
    c = lerp(c, lerp(_PcWaterDash.rgb, float3(1., 1., 1.), .3), edge * broken * smoothstep(110., 40., d) * .92);

    // The same dark corners as the painted picture round it.
    float3 ray = i.w - _WorldSpaceCameraPos;
    float depth = max(dot(ray, -UNITY_MATRIX_V[2].xyz), 1e-4);
    float2 corner = float2(dot(ray, UNITY_MATRIX_V[0].xyz) * abs(UNITY_MATRIX_P._m00), dot(ray, UNITY_MATRIX_V[1].xyz) * abs(UNITY_MATRIX_P._m11)) / depth;
    c = lerp(c, c * float3(.34, .42, .68), smoothstep(.6, 1.3, length(float2(corner.x, (corner.y + .05) * .9))) * .75);

    c = CavedWater(c, i.w);
    return float4(c, 1. - SeasonIceShare(i.w, sea));
}

#endif
