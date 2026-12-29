#ifndef WILDBRUSH_ROCK
#define WILDBRUSH_ROCK

// after Shadeland (MIT), src/render/terrain.js, src/props/rocks.js, src/props/stone.js
// The cliffs and rocks' file: rock in painted washes, warm where the sun is and blue-violet in shade.
// Keep to what GLSL also reads with a few defines (no mul, casts or arrays): tools/look/cliffs.html
// draws with this very file.

// How far above the water this is, metres.
float RockHeight(float y) { return y + .78; }

// The seven washes of a palette: 0 light, 1 warm light, 2 mid, 3 warm mid, 4 cool shade, 5 warm shade, 6 deep.
// pal: 0 warm cliff, 1 slate, 2 sandstone.
float3 RockInk(float pal, int i)
{
    if (pal < .5)
    {
        if (i == 0) return float3(.82, .68, .57);
        if (i == 1) return float3(.86, .61, .45);
        if (i == 2) return float3(.60, .50, .50);
        if (i == 3) return float3(.64, .44, .40);
        if (i == 4) return float3(.36, .34, .52);
        if (i == 5) return float3(.45, .32, .43);
        return float3(.21, .19, .33);
    }
    if (pal < 1.5)
    {
        if (i == 0) return float3(.74, .69, .67);
        if (i == 1) return float3(.77, .64, .55);
        if (i == 2) return float3(.53, .51, .57);
        if (i == 3) return float3(.57, .47, .46);
        if (i == 4) return float3(.32, .34, .51);
        if (i == 5) return float3(.39, .33, .45);
        return float3(.19, .20, .35);
    }
    if (i == 0) return float3(.89, .77, .63);
    if (i == 1) return float3(.90, .68, .48);
    if (i == 2) return float3(.68, .56, .52);
    if (i == 3) return float3(.70, .51, .42);
    if (i == 4) return float3(.41, .38, .53);
    if (i == 5) return float3(.50, .36, .43);
    return float3(.24, .21, .34);
}

// Three planes of value with a warm and a cool run through each. v: how much light; warm: 0 to 1.
float3 RockWash(float pal, float v, float warm)
{
    float3 c = lerp(RockInk(pal, 6), lerp(RockInk(pal, 4), RockInk(pal, 5), warm), smoothstep(-.12, -.02, v));
    c = lerp(c, lerp(RockInk(pal, 2), RockInk(pal, 3), warm * .8), smoothstep(.27, .34, v));
    return lerp(c, lerp(RockInk(pal, 0), RockInk(pal, 1), warm * .8), smoothstep(.58, .66, v));
}

// Which palette the rock of this part of the world is, in wide calm patches.
float RockPalette(float3 w)
{
    float n = ns(w.xz * .035 + float2(11., 3.));
    return n < .42 ? 0. : n < .6 ? 2. : n < .8 ? 0. : 1.;
}

// Brush strokes: long soft dabs that lie along the rock, in two sizes.
float2 RockDabs(float2 uv)
{
    float2 q = uv + float2(ns(uv * 1.7), ns(uv * 1.7 + 13.)) * .35;
    return float2(fb(q * float2(.9, 2.1)), fb(q.yx * float2(2.6, 1.3) + 5.));
}

// Moss on what faces up, dark and wet at the waterline, weed below it.
float3 RockWeather(float3 c, float3 w, float up, float lit, float2 dab)
{
    float height = RockHeight(w.y) + (dab.y - .5) * .55;
    float moss = smoothstep(.52, .80, up + (dab.x - .5) * 1.1) * smoothstep(.35, .9, RockHeight(w.y));
    float3 green = lerp(float3(.19, .31, .28), float3(.52, .56, .30), saturate(lit * 1.3 + (dab.y - .5)));
    c = lerp(c, green, moss * .88);
    float wet = smoothstep(.8, .3, height);
    c = lerp(c, c * float3(.52, .56, .66), wet);
    // An olive fringe where the waves lap, and weed under them.
    float tide = smoothstep(.34, .1, abs(height - .22)) * smoothstep(.4, .6, dab.x);
    c = lerp(c, float3(.24, .27, .18), tide * .65);
    return lerp(c, c * float3(.55, .82, .9), smoothstep(0., -.9, height));
}

// A loose or standing stone, from Crag.shader. n: smooth normal, f: the facet's, uv: metres along the face,
// paint: distance to the facet's border (m), random per facet, outline number, openness of the creases.
// kind: 0 water-worn, 1 cut, 2 grass, 3 wall. tone: the rock's own number; width in metres.
float3 CragPaint(float3 w, float3 n, float3 f, float2 uv, float4 paint, float kind, float tone, float width)
{
    float3 sun = _LightDir.xyz;
    float2 dab = RockDabs(uv * 1.1 + tone * 7.);
    float face = paint.y;
    if (kind > 1.5 && kind < 2.5 && RockHeight(w.y) + (dab.x - .5) * .2 > .35)
    {
        // Turf and hanging blades.
        float g = .42 + .55 * dot(f, sun) + (dab.x - .5) * .7 + (face - .5) * .45;
        float3 turf = lerp(float3(.16, .28, .29), float3(.38, .50, .30), smoothstep(.22, .42, g));
        return lerp(turf, float3(.70, .66, .37), smoothstep(.66, .8, g));
    }
    float wall = step(2.5, kind);
    float soft = step(kind, .5);
    float3 lean = lerp(f, normalize(f * float3(1., .62, 1.)), soft);
    // Away from the sun the faces still turn in light thrown up by sea and sand.
    float key = dot(lean, sun), fill = dot(lean, normalize(float3(.62, .45, -.62)));
    float v = max(key, fill * .5) * .9 + .1 + (dab.x - .5) * .24 + (face - .5) * .22;
    v -= (1. - paint.w) * .36;
    v += n.y * .08;
    float warm = smoothstep(.40, .62, .5 + (dab.y - .5) * 1.2 + (face - .5) * .5 + dot(lean.xz, sun.xz) * .3);
    float3 c = RockWash(RockPalette(w), v, warm);
    c *= .93 + .14 * dab.y;
    if (_Quality > .5)
    {
        // Rust beds start and end within a face; hair cracks climb it.
        float bed = w.y * (1.1 + .5 * frac(tone * 7.3)) + dot(w.xz, float2(.16, .09)) + paint.z * 1.7;
        float some = smoothstep(.55, .7, ns(uv * .9 + paint.z * 3.1));
        c = lerp(c, c * float3(.90, .76, .66), smoothstep(.62, .82, ns(float2(bed * 1.9, dot(w.xz, float2(.07, -.05))))) * .75);
        float seam = abs(frac(bed * .9 + (ns(uv * 2.3) - .5) * .35) - .5);
        c *= 1. - .22 * smoothstep(.06, .015, seam) * some * wall;
        float crack = abs(frac(uv.x * .55 + (ns(uv.yy * 1.9) - .5) * .5 + face * 7.) - .5);
        c = lerp(c, RockInk(0., 6), smoothstep(.03, .008, crack) * smoothstep(.58, .75, ns(uv * .7 + face * 9.)) * .5);
    }
    // Chipped rims catch the light on the upper side and drop a narrow shadow below.
    float chip = smoothstep(.07 + .09 * dab.y, .02, paint.x) * (1. - soft * .6);
    float rim = smoothstep(-.02, .25, n.y - f.y) * smoothstep(.34, .55, dab.x + fill * .1);
    c = lerp(c, lerp(c * 1.25, float3(.93, .80, .66), .45), chip * rim * saturate(key * 2. + .35));
    c *= 1. - .18 * chip * smoothstep(0., -.3, n.y - f.y);
    // Blue-violet in what the sun does not reach.
    c *= lerp(float3(.86, .86, 1.06), float3(1.08, 1.0, .93), smoothstep(-.1, .35, key));
    return RockWeather(c, w, lerp(f.y, n.y, .5), saturate(key), dab);
}

// The joints and beds of a wall, for Ground.shader. Columns are cells in plan that lean as they climb;
// inside every column the beds lie tilted, each column's at its own heights, so no stripe runs across.
// slope: the height gradient (rise over run, pointing uphill).
// Returns the column (xy), distance to the nearest joint in metres (z) and the block's random (w);
// bed: how far up the block, 0 at its foot to 1.
float4 RockBlock(float3 p, float2 slope, out float bed)
{
    float s = max(length(slope), .9);
    float2 foot = p.xz + slope / (s * s) * clamp(2.5 - RockHeight(p.y), -4., 4.) + p.y * float2(.13, -.10);
    float2 q = foot / 2.7 + (float2(ns(foot * .21), ns(foot * .21 + 31.)) - .5) * .55;
    float2 i0 = floor(q), c1 = float2(0., 0.), c2 = float2(0., 0.), own = float2(0., 0.);
    float d1 = 9., d2 = 9.;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            float2 i = i0 + float2(float(x), float(y));
            float2 c = i + .08 + .84 * float2(Hash21(int2(i)), Hash21(int2(i) + int2(57, 113)));
            float2 e = c - q;
            float d = dot(e, e);
            if (d < d1) { d2 = d1; c2 = c1; d1 = d; c1 = c; own = i; }
            else if (d < d2) { d2 = d; c2 = c; }
        }
    float joint = (d2 - d1) / (2. * max(length(c2 - c1), .05)) * 2.7;
    float3 col = float3(Hash21(int2(own) + int2(7, 3)), Hash21(int2(own) + int2(19, 23)), Hash21(int2(own) + int2(41, 5)));
    float thick = 1.3 + 2.2 * col.x;
    float2 tilt = (float2(col.y, col.z) - .5) * .5;
    float v = (p.y + dot(p.xz, float2(.14, .09) + tilt) + col.y * 5.) / thick;
    bed = v - floor(v);
    return float4(own, joint, Hash21(int2(own) * 3 + int2(int(floor(v)) * 7, 1)));
}

// How far the rock stands out from (or back into) the smooth ground here, sideways, for the vertices of
// steep ground. Fades out at joints and bed edges, so the wall never tears.
float3 RockPush(float3 p, float3 n)
{
    float steep = smoothstep(.72, .55, n.y);
    if (steep <= 0. || _Quality < .5) return float3(0., 0., 0.);
    float2 slope = -n.xz / max(n.y, .12);
    float bed;
    float4 b = RockBlock(p, slope, bed);
    float column = frac(b.x * .371 + b.y * .713);
    float push = smoothstep(0., .9, b.z) * (column * 1.1 - .45 + smoothstep(0., .4, bed) * smoothstep(1., .6, bed) * .35 * b.w);
    float2 out_ = -slope / max(length(slope), .001);
    return float3(out_.x, 0., out_.y) * push * steep * smoothstep(-.3, .6, RockHeight(p.y));
}

// A cliff's face in Ground.shader. n: the smooth normal. Returns the colour before fog.
float3 RockFace(float3 w, float3 n)
{
    float3 sun = _LightDir.xyz;
    float2 slope = -n.xz / max(n.y, .12);
    float bed;
    float4 b = RockBlock(w, slope, bed);
    float2 away = n.xz / max(length(n.xz), .001);
    float3 side = float3(-away.y, 0., away.x);
    float along = dot(w.xz, side.xz);
    float2 dab = RockDabs(float2(along, w.y));
    float column = Hash21(int2(b.xy) + int2(3, 91));
    // Blocks are chipped into a few broad faces, each with its own tilt.
    float chip = _Quality > 1.5 ? step(.5, frac(b.w * 7.3 + (bed - .5) * (b.w - .5) * 2.2 + along * .31 * (column - .5) + .25)) : 0.;
    float3 f = normalize(float3(away.x, 0., away.y) + side * ((column - .5) * 1.5 + (b.w - .5) * .8 + (chip - .5) * .5)
                         + float3(0., .12 + .55 * frac(b.w * 13.7) * chip, 0.));
    float key = dot(f, sun), fill = dot(f, normalize(float3(.62, .45, -.62)));
    float v = max(key, fill * .55) + .06 + (dab.x - .5) * .22 + (b.w - .5) * .2;
    float warm = smoothstep(.35, .65, .5 + (dab.y - .5) * 1.1 + (b.w - .5) * .7);
    float3 c = RockWash(RockPalette(w), v, warm);
    c *= .92 + .16 * dab.y;
    float lit = smoothstep(-.05, .3, key);
    // The top of a bed breaks off in a ledge that catches the sun, with its shadow tucked under the next.
    float lip = smoothstep(.86, .93, bed + (dab.x - .5) * .12) * step(.35, frac(b.w * 5.1));
    c = lerp(c, lerp(RockInk(RockPalette(w), 0), float3(.95, .82, .66), .4), lip * lerp(.25, .85, lit));
    c *= 1. - .34 * smoothstep(.16, .02, bed) * step(.3, frac(b.w * 3.7));
    // Joints gather a soft cool shade, and only some carry a pen line.
    float recess = smoothstep(.42, .04, b.z + (dab.x - .5) * .25);
    c *= 1. - float3(.34, .34, .22) * recess;
    c = lerp(c, RockInk(0., 6), smoothstep(.09, .02, b.z) * step(.45, frac(column * 9.1)) * .65);
    if (_Quality > 1.5)
    {
        // Rust strata inside a block, and long hair cracks.
        float strata = abs(frac(w.y * .9 + dot(w.xz, float2(.16, .09)) + b.w * 3. + dab.x * .5) - .5);
        c = lerp(c, c * float3(.88, .73, .62), smoothstep(.14, .04, strata) * smoothstep(.45, .65, dab.y) * .7);
        float crack = abs(frac(along * .6 + (ns(float2(w.y * 1.3, along * .4)) - .5) * .9 + b.w * 3.) - .5);
        c = lerp(c, RockInk(0., 6), smoothstep(.035, .01, crack) * smoothstep(.55, .75, ns(float2(along * .5, w.y * .8))) * .45);
    }
    c *= lerp(float3(.86, .86, 1.07), float3(1.08, 1.0, .93), smoothstep(-.15, .35, key));
    return RockWeather(c, w, n.y + lip * .25 - .08, saturate(key), dab);
}

// A loose stone in Solid.shader, before its light: c is its colour.
float3 RockStone(float3 c, float3 w, float3 n)
{
    float2 dab = RockDabs(float2(w.x + w.z, w.y * 2.) * 1.6);
    float3 tint = RockWash(RockPalette(w), .2 + .55 * dab.x + n.y * .15, smoothstep(.4, .6, dab.y));
    c = lerp(c, tint, .6);
    return lerp(c, c * float3(.55, .58, .66), smoothstep(.8, .3, RockHeight(w.y) + (dab.y - .5) * .4));
}

#endif
