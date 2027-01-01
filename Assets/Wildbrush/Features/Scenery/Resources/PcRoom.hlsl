#ifndef WILDBRUSH_PC_ROOM_INCLUDED
#define WILDBRUSH_PC_ROOM_INCLUDED

// The light inside the cabin with the PC look: blue night with moonlight through the windows and small warm
// pools, grey-violet day with creamy patches, peach patches from a low sun. The colours here are the ones wanted
// on screen; PreGrade undoes the exposure and contrast that PcAir.shader lays over a room. Include after Air.hlsl.

float4 _CabinAt;  // xyz = where the cabin stands, w = its turn in radians
float4 _CabinSky; // x = how low the sun stands (0..1), y = 1 while the cabin says so, z = how warm its main room is
float4 _PcInside; // x = exposure in a room, y = contrast there

float3 CabinLocal(float3 w)
{
    float3 p = w - _CabinAt.xyz;
    float s, c;
    sincos(_CabinAt.w, s, c);
    return float3(p.x * c - p.z * s, p.y, p.x * s + p.z * c);
}

float3 CabinWorld(float3 p)
{
    float s, c;
    sincos(_CabinAt.w, s, c);
    return _CabinAt.xyz + float3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
}

float4 _PcTone[9];     // as PcAir.shader has them
float4 _PcToneRoom[9];

float3 PcToneOf(float l)
{
    float3 c = lerp(_PcTone[0].rgb, _PcToneRoom[0].rgb, _Night);
    float at = dot(c, float3(.299, .587, .114));
    for (int k = 1; k < 9; k++)
    {
        float3 b = lerp(_PcTone[k].rgb, _PcToneRoom[k].rgb, _Night);
        float bt = dot(b, float3(.299, .587, .114));
        c = lerp(c, b, saturate((l - at) / max(bt - at, 1e-3)));
        at = bt;
    }
    return lerp(c, 1., saturate((l - at) / max(1. - at, 1e-3)));
}

// What to draw in a room so that it comes out as `want` after PcAir.shader's last pass: its colour by brightness
// (which turned every dim warm tone pink or violet), lift, saturation, contrast and exposure, undone in turn.
float3 FromScreen(float3 want)
{
    float3 c = want;
    for (int k = 0; k < 8; k++)
    {
        float l = dot(c, float3(.299, .587, .114));
        float warm = smoothstep(.14, .34, c.r - c.b) * smoothstep(.18, .38, l);
        float grass = saturate((c.g - c.r) * 5.) * smoothstep(.14, .32, l);
        float take = .65 * (1. - warm) * (1. - .45 * grass) * (1. - .7 * (1. - _Night));
        c = max(c + (want - lerp(c, PcToneOf(l), take)) * .7, 0.);
    }
    c = max(c - float3(.002, .008, .04) * (1. - saturate(c * 3.)), 0.);
    float lum = dot(c, float3(.3, .55, .15));
    c = max(lum + (c - lum) / 1.15, 0.);
    float now = max(dot(c, float3(.3, .55, .15)), 1e-4);
    float need = .5 * pow(now / (.5 * max(_PcInside.x, .1)), 1. / max(_PcInside.y, .5));
    return c * (need / now);
}

// The main room's windows, on the inner face of their wall: across (from, to), up (from, to); then the way out,
// and how far out the wall is (tools/models/cabin/shell.py).
#define CABIN_WINDOWS 5
static const float4 CabinWin[CABIN_WINDOWS] =
{
    float4(-3.75, 3.75, .70, 2.95), // the wall of glass to the lake
    float4(1.95, 2.60, 1.50, 2.85), // left
    float4(-2.10, -.90, 1.75, 2.60), // right
    float4(1.40, 2.40, 3.30, 3.95), // back
    float4(-3.62, -3.14, 3.15, 3.62) // loft
};
static const float4 CabinOut[CABIN_WINDOWS] =
{
    float4(0, 0, 1, 2.9), float4(-1, 0, 0, 3.8), float4(1, 0, 0, 3.8), float4(0, 0, -1, 2.8), float4(0, 0, -1, 2.8)
};

// The way to the sun or moon as this window has it, in the cabin's measures; w = how strong it comes in.
float4 WindowWay(int k)
{
    float3 sun = CabinLocal(_CabinAt.xyz + _PcToLight.xyz);
    float2 flat_ = normalize(sun.xz + float2(1e-4, 0));
    float3 out_ = CabinOut[k].xyz;
    float3 side = float3(out_.z, 0, -out_.x);
    float lean = clamp(dot(flat_, side.xz), -.75, .75);
    float high = lerp(lerp(.85, .55, _CabinSky.x), .95, _Night);
    float3 way = normalize(out_ + side * lean + float3(0, high, 0));
    return float4(way, .55 + .45 * saturate(dot(flat_, out_.xz)));
}

// How much of the window light falls on a point, cut by posts and bars.
float WindowPatch(float3 p, float3 n)
{
    float all_ = 0.;
    for (int k = 0; k < CABIN_WINDOWS; k++)
    {
        float4 way = WindowWay(k);
        float3 out_ = CabinOut[k].xyz;
        float t = (CabinOut[k].w - dot(p, out_)) / max(dot(way.xyz, out_), .1);
        if (t < .08) continue;
        float3 hit = p + way.xyz * t;
        float u = abs(out_.x) > .5 ? hit.z : hit.x;
        float4 r = CabinWin[k];
        float soft = .03 + .035 * t;
        float in_ = smoothstep(r.x - soft, r.x + soft, u) * smoothstep(r.y + soft, r.y - soft, u)
                  * smoothstep(r.z - soft, r.z + soft, hit.y) * smoothstep(r.w + soft, r.w - soft, hit.y);
        // Posts of the glass wall every 1.63 m; one bar up the middle of the small ones; one across all.
        float bar = k == 0 ? abs(frac(u / 1.63) - .5) * 1.63 : abs(u - (r.x + r.y) * .5);
        float across = abs(hit.y - lerp(r.z, r.w, k == 0 ? .42 : .55));
        in_ *= smoothstep(.04, .04 + soft, bar) * smoothstep(.025, .025 + soft, across);
        float face = saturate(dot(n, way.xyz) * 2.2);
        all_ = max(all_, in_ * face * way.w * saturate(1.25 - t * .14));
    }
    return all_;
}

#define HEX(r, g, b) (float3(r, g, b) / 255.)

// How much of the flames reaches a point in the room, falling smoothly to nothing. The stove throws its light
// out of its door, forward and down, and little on the wall behind. With nothing burning in the cabin only what
// one holds oneself still shines.
float LampPool(float3 w, float3 n)
{
    float pool = 0.;
    float3 p = CabinLocal(w);
    for (int k = 0; k < (int)_SpotCount; k++)
    {
        float3 at = _SpotLights[k].xyz, from = CabinLocal(at);
        float power = saturate(dot(_SpotColours[k].rgb, float3(.5, .4, .1)) * 1.6);
        power *= saturate(_CabinSky.z * 6. + step(distance(at, _WorldSpaceCameraPos), 1.3) + (1. - _Night));
        float throws = 1.;
        if (distance(from, float3(-2.85, 1.1, 1.3)) < .35)
        {
            at = CabinWorld(from + float3(.75, -.2, 0.));
            throws = lerp(.35, 1., smoothstep(-3.5, -2.2, p.x));
        }
        float3 l = at - w;
        float d = length(l);
        float face = .45 + .55 * saturate(dot(n, l / max(d, 1e-3)) * 1.4);
        float q = saturate(1. - d / (1.5 + power));
        q = q * q * (3. - 2. * q) * face * power * throws * 1.25;
        pool = saturate(pool + q - pool * q);
    }
    return pool;
}

// How much of the window's light a point looks at: the wall of glass and the window beside the stove.
float WindowSight(float3 p, float3 m)
{
    float3 a = float3(clamp(p.x, -3.4, 3.4), clamp(p.y, 1.0, 2.6), 2.95) - p;
    float3 b = float3(-3.8, 2.1, 2.27) - p;
    float front = saturate(dot(m, a / max(length(a), .05)) * .8 + .3) / (1. + dot(a, a) * .2);
    float side = saturate(dot(m, b / max(length(b), .05)) * .8 + .2) / (1. + dot(b, b) * .9);
    return saturate(front + side) * (1. - .65 * saturate(-m.y));
}

// The colour on screen of a thing of colour c at w in a room, facing n, before the grade.
float3 PcRoomColour(float3 c, float3 w, float3 n, float3 view)
{
    float3 p = CabinLocal(w), m = CabinLocal(_CabinAt.xyz + n);
    float night = _Night, low = _CabinSky.x;
    float own = dot(c, float3(.3, .55, .15));

    // Corners and the foot of walls fall away; so does the far top under the roof.
    float3 away = float3(3.8 - abs(p.x), p.y - .6, 2.9 - abs(p.z));
    float3 near = smoothstep(-.05, .9, away);
    float main_ = step(abs(p.x), 3.95) * step(abs(p.z), 3.05);
    float ao = lerp(1., lerp(.36, 1., near.x) * lerp(.66, 1., near.y) * lerp(.4, 1., near.z), main_);
    float facing = .55 + .25 * m.y + .2 * saturate(dot(n, view));
    float patch_ = _CabinSky.y > .5 ? WindowPatch(p, m) * main_ : 0.;

    // By night: almost black in the corners, under the roof and away from the windows; only wood that looks at
    // a window comes up to a deep blue, and pale things near it to the moon's blue-lilac.
    float sight = main_ > .5 ? WindowSight(p, m) : .2;
    float3 dark = lerp(HEX(3, 3, 26), HEX(9, 10, 54), saturate(ao * facing * 1.1));
    dark = lerp(dark, HEX(17, 33, 110), saturate((sight * 2.1 - .22) * ao));
    dark *= clamp(.65 + own * 1.1, .75, 1.35);
    float pale = smoothstep(.45, .85, own);
    dark = lerp(dark, HEX(112, 120, 190), pale * saturate(sight * 2.2 - .35));
    dark = lerp(dark, HEX(138, 146, 216) * clamp(.55 + own * .9, .6, 1.05), patch_ * .9);

    // By day: warm brown wood, dark violet-brown corners, cream where the sun comes in; sofa and plants keep
    // their own colours.
    float wooden = smoothstep(.02, .14, c.r - c.b);
    float lift = saturate(.35 * m.y + .3 * saturate(dot(n, view)) + sight * 1.1 + .15);
    float3 brown = lerp(HEX(106, 70, 56), HEX(154, 106, 72), lift) * clamp(.45 + own * 1.35, .6, 1.3);
    float3 other = c * lerp(float3(.70, .64, .84), float3(.94, .84, .82), lift);
    float3 day = lerp(other, brown, wooden);
    day = lerp(day, day * float3(.80, .84, 1.14), low);
    day = lerp(HEX(34, 22, 40) * (.7 + own), day, saturate(ao * 1.5 - .3));
    float3 cream = lerp(HEX(232, 196, 142), HEX(240, 158, 108), low);
    day = lerp(day, cream * clamp(.55 + own * .8, .6, 1.08), patch_ * .8);

    float3 lit = lerp(day, dark, night);

    // Candles, lamps and the stove: from the wall's own colour through brown and dull orange to gold close by.
    float pool = LampPool(w, n) * lerp(.4, 1., night);
    float tint = clamp(.6 + own * .9, .7, 1.0);
    lit = lerp(lit, HEX(90, 44, 60) * tint, smoothstep(0., .34, pool));
    lit = lerp(lit, HEX(160, 84, 50) * tint, smoothstep(.22, .58, pool));
    lit = lerp(lit, HEX(182, 104, 52) * tint, smoothstep(.48, .82, pool));
    lit = lerp(lit, HEX(176, 122, 60) * tint, smoothstep(.76, 1., pool));

    return FromScreen(lit);
}

// Outside by night there is no grade to undo, but PcAir.shader keeps only what is warm and bright: so the
// porch lamps add a pure orange, strongest close by. A narrow oval that hangs from the lamp down the wall.
float OuterPool(float3 w)
{
    float pool = 0.;
    for (int k = 0; k < (int)_SpotCount; k++)
    {
        float3 l = w - _SpotLights[k].xyz;
        float power = saturate(dot(_SpotColours[k].rgb, float3(.5, .4, .1)) * 1.6);
        l.y = l.y < 0. ? (l.y + .25) * .5 : l.y * 1.4;
        float q = saturate(1. - length(l) / .95);
        q = q * q * (3. - 2. * q) * power * 1.3;
        pool = saturate(pool + q - pool * q);
    }
    return pool;
}

// Whether a point belongs to the outside of the house: past the inner faces of the main room's walls.
bool CabinOuter(float3 w)
{
    float3 p = CabinLocal(w);
    return abs(p.x) > 3.86 || p.z < -2.86 || p.z > 3.02;
}

#endif
