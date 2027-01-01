#ifndef WILDBRUSH_PC_ROOM_INCLUDED
#define WILDBRUSH_PC_ROOM_INCLUDED

// The light inside the cabin with the PC look: blue night with moonlight through the windows and small warm
// pools, grey-violet day with creamy patches, peach patches from a low sun. The colours here are the ones wanted
// on screen; PreGrade undoes the exposure and contrast that PcAir.shader lays over a room. Include after Air.hlsl.

float4 _CabinAt;  // xyz = where the cabin stands, w = its turn in radians
float4 _CabinSky; // x = how low the sun stands (0..1), y = 1 while the cabin says so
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

float3 PreGrade(float3 want)
{
    float now = max(dot(want, float3(.3, .55, .15)), 1e-4);
    float need = .5 * pow(now / (.5 * max(_PcInside.x, .1)), 1. / max(_PcInside.y, .5));
    return want * (need / now);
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

// How much of the nearest flames reaches a point: 1.4 to 2.4 m round each, the stronger the wider.
float LampPool(float3 w, float3 n)
{
    float pool = 0.;
    for (int k = 0; k < (int)_SpotCount; k++)
    {
        float3 l = _SpotLights[k].xyz - w;
        float d = length(l);
        float power = saturate(dot(_SpotColours[k].rgb, float3(.5, .4, .1)) * 1.6);
        float face = .55 + .45 * saturate(dot(n, l / max(d, 1e-3)) * 1.4);
        float q = saturate(1. - d / (1.4 + power));
        q = saturate(q * 1.5) * face * power;
        pool = pool + q - pool * q;
    }
    return pool;
}

// Gold in the middle, through red-violet into the blue.
float3 PoolColour(float pool)
{
    float3 gold = float3(1.0, .55, .19), red = float3(.56, .18, .17), violet = float3(.22, .09, .34);
    return pool < .45 ? lerp(violet, red, saturate((pool - .15) / .3)) : lerp(red, gold, saturate((pool - .45) / .4));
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
    float ao = lerp(1., lerp(.45, 1., near.x) * lerp(.68, 1., near.y) * lerp(.45, 1., near.z), main_);
    float facing = .55 + .25 * m.y + .2 * saturate(dot(n, view));
    float patch_ = _CabinSky.y > .5 ? WindowPatch(p, m) * main_ : 0.;

    // By night: nearly black blue in the corners, deep blue on lit wood.
    float3 dark = lerp(float3(.000, .002, .10), float3(.055, .120, .43), saturate(ao * facing * 1.2));
    dark *= clamp(.55 + own * 1.5, .6, 1.5);
    float3 moon = float3(.24, .45, .74) * (.55 + own * 1.4);
    dark = lerp(dark, moon, patch_ * .9);

    // By day: wood grey-violet and warm, corners violet-blue, cream where the sun comes in.
    float3 wood = lerp(own.xxx, c, .6) * float3(.94, .86, 1.0);
    float3 shade = lerp(float3(.98, .93, 1.14), float3(.62, .70, 1.12), low);
    float3 day = lerp(float3(.075, .055, .19) + wood * .2, wood * shade * (.72 + .22 * m.y + .12 * saturate(dot(n, view))), saturate(ao * 1.15 - .1));
    float3 cream = lerp(float3(1.0, .93, .76), float3(1.12, .68, .42), low);
    day += cream * (.4 + own) * patch_ * 1.7;

    float3 lit = lerp(day, dark, night);

    // Candles, lamps and the stove. A little by day, all of it by night.
    float pool = LampPool(w, n);
    float3 fire = PoolColour(pool) * clamp(.4 + own * 1.3, .5, .95);
    float take = smoothstep(.02, .42, pool) * lerp(.14, 1., night);
    lit = lerp(lit, max(fire, lit * .8), take);

    return PreGrade(lit);
}

#endif
