#ifndef WILDBRUSH_ROCK
#define WILDBRUSH_ROCK
#ifndef WB_FWIDTH
#define WB_FWIDTH(x) fwidth(x)
#endif

// after Shadeland (MIT), src/render/terrain.js, src/props/rocks.js, src/props/stone.js
// The cliffs and rocks' file: rock in painted washes, warm where the sun is and blue-violet in shade.
// Keep to what GLSL also reads with a few defines (no mul, casts or arrays): tools/look/cliffs.html
// draws with this very file.

// How far above the water this is, metres.
float RockHeight(float y) { return y + .78; }
// The same for what grows only by the sea: rock at a lake or in a quarry has no weed and no barnacles.
#ifndef ROCK_ALWAYS_SEA
float RockTide(float y) { return RockHeight(y) + (_HasSea > .5 ? 0. : 9.); }
#else
float RockTide(float y) { return RockHeight(y); }
#endif

// The seven washes of a palette: 0 light, 1 warm light, 2 mid, 3 warm mid, 4 cool shade, 5 warm shade, 6 deep.
// pal: 0 warm cliff, 1 slate, 2 sandstone.
float3 RockInk(float pal, int i)
{
    if (pal < .5)
    {
        if (i == 0) return float3(.58,.60,.69);
        if (i == 1) return float3(.73,.58,.54);
        if (i == 2) return float3(.40,.42,.54);
        if (i == 3) return float3(.52,.43,.49);
        if (i == 4) return float3(.27,.29,.47);
        if (i == 5) return float3(.34,.28,.43);
        return float3(.15,.16,.33);
    }
    if (pal < 1.5)
    {
        if (i == 0) return float3(.53,.58,.68);
        if (i == 1) return float3(.66,.55,.55);
        if (i == 2) return float3(.36,.40,.53);
        if (i == 3) return float3(.45,.41,.49);
        if (i == 4) return float3(.24,.29,.46);
        if (i == 5) return float3(.30,.28,.43);
        return float3(.13,.17,.32);
    }
    if (i == 0) return float3(.64,.62,.68);
    if (i == 1) return float3(.78,.61,.52);
    if (i == 2) return float3(.45,.44,.54);
    if (i == 3) return float3(.57,.44,.47);
    if (i == 4) return float3(.30,.30,.48);
    if (i == 5) return float3(.38,.29,.43);
    return float3(.18,.17,.33);
}

// Noon, told by the hour's green land tint (the light's own height never changes). Rose and ochre belong to a
// low sun; at noon the lit rock turns from beige toward grey-violet.
float RockHigh() { return smoothstep(.01, .05, _LandTint.g - _LandTint.r) * saturate(1. - _Night); }
float RockLowSun() { return 1. - .6 * RockHigh(); }
float3 RockNoon(float3 c, float key)
{
    return c * lerp(float3(1., 1., 1.), float3(.91, .89, .98), RockHigh() * smoothstep(.1, .5, key));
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

// Straight stretches with sudden turns, for cracks.
float RockZig(float x) { float i = floor(x); return lerp(Hash21(int2(int(i), 71)), Hash21(int2(int(i) + 1, 71)), x - i) - .5; }

// Moss on what faces up, dark and wet at the waterline, weed below it.
float3 RockWeather(float3 c, float3 w, float up, float lit, float2 dab)
{
    float height = RockHeight(w.y) + (dab.y - .5) * .55;
    float moss = smoothstep(.74, .92, up + (dab.x - .5) * .9) * smoothstep(.35, .9, RockHeight(w.y));
    float3 green = lerp(float3(.19, .27, .29), float3(.39, .44, .33), saturate(lit * 1.2 + (dab.y - .5)));
    c = lerp(c, green, moss * .88);
    float wet = smoothstep(.8, .3, height);
    c = lerp(c, c * float3(.52, .56, .66), wet);
    // An olive fringe where the waves lap, and weed under them.
    float tide = smoothstep(.34, .1, abs(height - .22)) * smoothstep(.4, .6, dab.x);
    c = lerp(c, float3(.24, .27, .18), tide * .65);
    return lerp(c, c * float3(.55, .82, .9), smoothstep(0., -.9, height));
}

// Irregular cells, one to a unit: x distance to the border, y the cell's random, zw from its middle to here.
float4 RockCells(float2 q)
{
    float2 i0 = floor(q), off = float2(0., 0.), own = float2(0., 0.);
    float d1 = 9., d2 = 9.;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            float2 i = i0 + float2(float(x), float(y));
            float2 e = q - i - float2(Hash21(int2(i) + int2(131, 7)), Hash21(int2(i) + int2(17, 211)));
            float d = dot(e, e);
            if (d < d1) { d2 = d1; d1 = d; off = e; own = i; }
            else if (d < d2) d2 = d;
        }
    return float4(sqrt(d2) - sqrt(d1), Hash21(int2(own) + int2(3, 149)), off);
}

// Stone seen from close by: chips on chips with cracks along their borders, seepage down the walls, lichen on a
// few dry faces, olive weed and barnacles at the waterline. All of it fades with distance and the lowest
// quality step draws none. s: metres on the face's plane (y up on walls); toSun: the sun on that plane;
// height: above the water; px: metres a pixel spans; own: the face's random.
float3 RockMarks(float3 c, float2 s, float2 toSun, float lit, float steep, float height, float px, float own)
{
    float seen = smoothstep(.022, .008, px) * step(.5, _Quality);
    if (seen <= 0.) return c;
    float wide = ns(s * .11 + 3.), mid = ns(s * .43 + 17.), fray = ns(s * 9.) - .5;
    // Most of a quiet face stays calm; the marks gather in places.
    float gather = smoothstep(.40, .62, wide * .55 + mid * .45);
    float2 bend = float2(ns(s * 1.9), ns(s * 1.9 + 41.)) - .5;
    float tone = 0., rimUp = 0., rimDown = 0., crack = 0., seam = 0.;
    float size = .9, chips = lerp(.3, 1., gather);
    float2 q = s;
    for (int i = 0; i < 3; i++)
    {
        float there = smoothstep(5., 16., size / px) * step(float(i), _Quality);
        if (there <= 0.) break;
        float4 t = RockCells((q + bend * .5 * size) * float2(1., .7) / size + float(i) * 7.3);
        float chip = smoothstep(.46, .54, frac(t.y * 3.7)) * chips * there;
        float edge = min(.2, 2.5 * px / size + .05), rim = smoothstep(edge, edge * .4, t.x);
        float side = dot(t.zw, toSun);
        tone += (t.y - .5) * chips * there * .45;
        // Only some of the lower and upper edges catch the light, so no chip is ringed.
        chip *= step(abs(t.z) * 1.3, abs(t.w)) * smoothstep(.52, .66, ns(s * float2(1.3, 2.9) + float(i) * 5.));
        rimUp = max(rimUp, smoothstep(.05, .2, side) * rim * chip);
        rimDown = max(rimDown, smoothstep(-.05, -.2, side) * rim * chip);
        if (i == 1) seam = smoothstep(.2, .05, t.x);
        chips = max(chips * smoothstep(.62, .22, t.x), .8 * step(.8, t.y));
        q = float2(q.x * .6 + q.y * .8, q.y * .6 - q.x * .8);
        size *= .3;
    }
    // Cracks run with the beds and up the columns, in broken stretches of uneven width: never round a cell.
    float by = (s.y + (ns(s * float2(.8, 1.1)) - .5) * .4) / .6, cx = (s.x + (ns(s * float2(1.2, .7) + 9.) - .5) * .35) / .8;
    float bi = floor(by), ci = floor(cx);
    float bw = .002 + .022 * ns(float2(s.x * 2.3, bi * 3.7)), cw = .002 + .02 * ns(float2(s.y * 2.1, ci * 5.3));
    float bedLine = smoothstep(bw + px, bw * .3, abs(by - bi - .5) * .6) * smoothstep(.52, .64, ns(float2(s.x * 1.5 + bi * 7.3, bi * 3.1)));
    float colLine = smoothstep(cw + px, cw * .3, abs(cx - ci - .5) * .8) * smoothstep(.62, .74, ns(float2(s.y * 1.2 + ci * 5.1, ci * 2.7)));
    crack = max(bedLine, colLine) * lerp(.55, 1., gather);
    float3 mark = c * (tone > 0. ? lerp(float3(1., 1., 1.), float3(1.26, 1.23, 1.22), saturate(tone * .7))
                                 : lerp(float3(1., 1., 1.), float3(.66, .68, .82), saturate(-tone * .7)));
    mark = lerp(mark, mark * 1.24 + float3(.03, .025, .035) * lit, rimUp * (.3 + .3 * lit));
    mark *= 1. - float3(.28, .27, .17) * rimDown * .85;
    mark = lerp(mark, mark * float3(.46, .46, .64), crack * .6);

    // Seepage leaves a ledge here and there and runs down in a tongue that narrows and wavers.
    if (steep > 0.)
    {
        float2 u = float2(s.x + (mid - .5) * .16 + fray * .03, -(s.y + (wide - .5) * .5)) / float2(.62, 1.74);
        float2 i = floor(u);
        float h = Hash21(int2(i) + int2(23, 5)), h2 = Hash21(int2(i) + int2(61, 37)), h3 = Hash21(int2(i) + int2(11, 89));
        float2 e = (u - i - float2(.3 + .4 * h2, .04)) * float2(.62, 1.74);
        float along = e.y / lerp(.35, 1.5, h3);
        float thick = lerp(.02, .14, frac(h2 * 17.) * frac(h3 * 13.)) * sqrt(max(1. - along, 0.)) * (1. + fray);
        float drip = step(h, .5) * smoothstep(thick + px, thick - px, abs(e.x)) * smoothstep(0., .03, e.y) * smoothstep(1., .55, along);
        mark *= lerp(float3(1., 1., 1.), float3(.70, .70, .76), drip * steep * smoothstep(.1, .5, height) * .85);
    }

    // Lichen rosettes on a few dry faces.
    float dry = smoothstep(.5, 1.1, height) * step(.55, frac(own * 7.31 + wide));
    if (dry > 0.)
    {
        float4 big = RockCells(s / .34 + 29.);
        float r = (.2 + .16 * frac(big.y * 40.)) * (1. + (ns(s * 23.) - .5) * .7 + fray * .4);
        float at = length(big.zw) / r, soft = px / (.34 * r);
        float there = smoothstep(1. + soft, 1. - soft, at) * smoothstep(.62, .66, frac(big.y * 5.3)) * smoothstep(.45, .6, mid) * smoothstep(6., 18., .34 / px);
        float kind = frac(big.y * 23.);
        float3 hue = kind < .5 ? float3(.56, .63, .55) : kind < .83 ? float3(.73, .73, .68) : float3(.70, .50, .33);
        hue *= lerp(.45, 1.05, lit) * lerp(.85, 1.1, smoothstep(.45, .85, at));
        mark = lerp(mark, hue, there * dry * .72);
    }

    // Olive weed about the waterline, barnacles crowding in its seams.
    float tidal = smoothstep(.75, .2, height + (mid - .5) * .9) * smoothstep(-.9, -.4, height);
    if (tidal > 0.)
    {
        float fuzz = ns(float2(s.x * 23., s.y * 9.));
        mark = lerp(mark, mark * float3(.72, .82, .50), smoothstep(.48, .60, mid * .5 + fuzz * .5) * tidal * .75);
        float band = smoothstep(-.25, .1, height) * smoothstep(.62, .3, height + (wide - .5) * .5) * max(seam, smoothstep(.55, .7, mid));
        float shells = band * smoothstep(3., 7., .045 / px);
        if (shells > 0.)
        {
            float4 shell = RockCells(s / .045);
            float g = frac(shell.y * 31.), r = .22 + .3 * g * g, d = length(shell.zw) / r, soft = 1.2 * px / (.045 * r);
            float live = shells * step(.45, shell.y);
            float3 cone = float3(.66, .66, .66) * lerp(.5, 1.05, lit) * lerp(.8, 1.2, smoothstep(-.1, .1, dot(shell.zw, toSun)));
            cone *= 1. - .45 * smoothstep(.4, .2, d);
            mark = lerp(mark, cone, smoothstep(1. + soft, 1. - soft, d) * live * .9);
        }
    }
    return lerp(c, mark, seen);
}

// Below 0 where a bite is missing from the outline. facing: how squarely the eye sees the stone here;
// edge: metres to the facet's border; far: metres to the eye (pixel size is no guide on a grazing face). Flat faces stay flat: only their borders give way.
float RockNotch(float3 w, float facing, float edge, float kind, float far)
{
    float near = smoothstep(14., 7., far) * step(.5, _Quality);
    if (near <= 0. || (kind > 1.5 && kind < 2.5)) return 1.;
    // The far side of the stone must not fill the bite. (facing is signed here.)
    if (facing < 0.) return -1.;
    if (kind > .5 && edge > .09) return 1.;
    float2 at = w.xz + w.y * float2(.71, -.63);
    float notch = smoothstep(.54, .72, ns(at * 6.5)) + .6 * smoothstep(.55, .75, ns(at.yx * 17. + 9.));
    return facing - notch * near * .11;
}

// Close by, rock in shade is lit by the sky and, a little warm, by the ground, and keeps the grey of the
// stone in it. far: metres to the eye. Nothing changes from 13 m on.
float RockClose(float key, float far) { return smoothstep(.55, .1, key) * smoothstep(13., 7., far); }
float3 RockLift(float3 c, float3 n, float shade)
{
    float grey = dot(c, float3(.3, .59, .11));
    c = lerp(c, grey * float3(1.16, .99, .92), .7 * shade);
    float3 light = float3(.17, .17, .19) * saturate(n.y + .5) + float3(.32, .19, .07) * saturate(.7 - n.y);
    return c * (1. + shade * (light + .1));
}
// Rock in the foreground is framed far more gently than the ground: the darkening there turns it flat blue.
float3 RockFront(float3 c, float far)
{
    return c * lerp(float3(1., 1., 1.), float3(.90, .90, .95), smoothstep(11., 3., far) * _NearShade);
}

// A loose or standing stone, from Crag.shader. n: smooth normal, f: the facet's, uv: metres along the face,
// paint: distance to the facet's border (m), random per facet, outline number, openness of the creases.
// kind: 0 water-worn, 1 cut, 2 grass, 3 wall. tone: the rock's own number; width in metres.
float3 CragPaint(float3 w, float3 n, float3 f, float2 uv, float4 paint, float kind, float tone, float width)
{
    float3 sun = _LightDir.xyz;
    float px = length(WB_FWIDTH(w)) * .7;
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
    float3 lean = normalize(f * float3(1., lerp(1., .62, max(soft, wall)), 1.));
    // Away from the sun the faces still turn in light thrown up by sea and sand.
    float key = dot(lean, sun), fill = dot(lean, normalize(float3(.62, .45, -.62)));
    float v = max(key, fill * .5) * 1.05 + .02 + (dab.x - .5) * .24 + (face - .5) * .42;
    v -= (1. - paint.w) * .36;
    v += n.y * .08;
    float warm = smoothstep(.34, .78, key + (dab.y - .5) * .4) * RockLowSun();
    float3 c = RockWash(RockPalette(w), v, warm);
    c *= .93 + .14 * dab.y;
    if (_Quality > .5)
    {
        // Rust beds start and end within a face; hair cracks climb it.
        float bed = w.y * (1.1 + .5 * frac(tone * 7.3)) + dot(w.xz, float2(.16, .09)) + paint.z * 1.7;
        float some = smoothstep(.55, .7, ns(uv * .9 + paint.z * 3.1));
        c = lerp(c, c * float3(.90, .80, .76), smoothstep(.62, .82, ns(float2(bed * 1.9, dot(w.xz, float2(.07, -.05))))) * .75);
        float seam = abs(frac(bed * .9 + (ns(uv * 2.3) - .5) * .35) - .5);
        c *= 1. - .22 * smoothstep(.06, .015, seam) * some * wall;
    }
    // Chipped rims catch the light on the upper side and drop a narrow shadow below.
    float chip = smoothstep(.07 + .09 * dab.y, .02, paint.x) * (1. - soft * .6);
    float rim = smoothstep(-.02, .25, n.y - f.y) * smoothstep(.34, .55, dab.x + fill * .1);
    c = lerp(c, lerp(c * 1.22, float3(.80, .72, .70), .4), chip * rim * saturate(key * 2. + .35));
    c *= 1. - .18 * chip * smoothstep(0., -.3, n.y - f.y);
    // Blue-violet in what the sun does not reach.
    c *= lerp(float3(.86, .88, 1.07), float3(1.01, 1.0, 1.0), smoothstep(-.1, .35, key));
    c = RockNoon(c, key);
    float3 a = abs(f);
    bool top = a.y > max(a.x, a.z), sideways = a.x > a.z;
    float2 s = top ? w.xz : sideways ? w.zy : w.xy;
    float2 toSun = top ? sun.xz : sideways ? sun.zy : sun.xy;
    float far = distance(w, _WorldSpaceCameraPos), shade = RockClose(key, far);
    c = RockLift(c, n, shade);
    // The marks bite harder in shade, where no light and dark side shows them.
    float3 marked = RockMarks(c, s, toSun, smoothstep(-.05, .35, key), top ? 0. : 1., RockTide(w.y), px, face + tone);
    c = max(c + (marked - c) * (1. + .5 * shade), c * .55);
    return RockWeather(c, w, lerp(f.y, n.y, .5), saturate(key), dab);
}

// Where a wall is left smooth: broad patches with hardly a joint.
float RockCalm(float3 p) { return smoothstep(.52, .68, ns(p.xz * .11 + float2(p.y * .09, 5.))); }

// The joints and beds of a wall, for Ground.shader. Columns are cells in plan that lean as they climb, of
// very different widths; a group of neighbours may share its beds, the others have their own, tilted, so
// no stripe runs round the whole cliff.
// slope: the height gradient (rise over run, pointing uphill).
// Returns the column (xy), distance to the nearest joint in metres (z) and the block's random (w);
// bed: how far up the block, 0 at its foot to 1.
float4 RockBlock(float3 p, float2 slope, out float bed)
{
    float s = max(length(slope), .9);
    float2 foot = p.xz + slope / (s * s) * clamp(2.5 - RockHeight(p.y), -4., 4.) + p.y * float2(.16, -.12);
    float2 q = foot / 4.6 + (float2(ns(foot * .13), ns(foot * .13 + 31.)) - .5) * 1.1 + (float2(ns(foot * .5), ns(foot * .5 + 9.)) - .5) * .12;
    float2 i0 = floor(q), c1 = float2(0., 0.), c2 = float2(0., 0.), own = float2(0., 0.);
    float d1 = 9., d2 = 9.;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            float2 i = i0 + float2(float(x), float(y));
            float2 c = i + float2(Hash21(int2(i)), Hash21(int2(i) + int2(57, 113)));
            float2 e = c - q;
            float d = dot(e, e);
            if (d < d1) { d2 = d1; c2 = c1; d1 = d; c1 = c; own = i; }
            else if (d < d2) { d2 = d; c2 = c; }
        }
    float joint = (d2 - d1) / (2. * max(length(c2 - c1), .05)) * 4.6;
    float3 col = float3(Hash21(int2(own) + int2(7, 3)), Hash21(int2(own) + int2(19, 23)), Hash21(int2(own) + int2(41, 5)));
    // Half the columns take the beds of their group.
    float2 cluster = floor(foot / 13.);
    if (Hash21(int2(own) + int2(2, 77)) < .5) col = float3(Hash21(int2(cluster) + int2(13, 9)), Hash21(int2(cluster) + int2(5, 31)), Hash21(int2(cluster) + int2(29, 11)));
    float thick = 2.2 + 3.4 * col.x;
    float2 tilt = (float2(col.y, col.z) - .5) * .55;
    float v = (p.y + dot(p.xz, float2(.14, .09) + tilt) + col.y * 5. + (ns(foot * .4) - .5) * .7) / thick;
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
    float push = smoothstep(0., 1.2, b.z) * (column * .9 - .55 + smoothstep(0., .4, bed) * smoothstep(1., .6, bed) * .2 * b.w);
    float2 out_ = -slope / max(length(slope), .001);
    return float3(out_.x, 0., out_.y) * push * steep * (1. - .7 * RockCalm(p)) * smoothstep(-.3, .6, RockHeight(p.y));
}

// A cliff's face in Ground.shader. n: the smooth normal. Returns the colour before fog.
float3 RockFace(float3 w, float3 n)
{
    float3 sun = _LightDir.xyz;
    float px = length(WB_FWIDTH(w)) * .7;
    float2 slope = -n.xz / max(n.y, .12);
    float bed;
    float4 b = RockBlock(w, slope, bed);
    float2 away = n.xz / max(length(n.xz), .001);
    float3 side = float3(-away.y, 0., away.x);
    float along = dot(w.xz, side.xz);
    float2 dab = RockDabs(float2(along, w.y) * .8);
    float column = Hash21(int2(b.xy) + int2(3, 91));
    float calm = RockCalm(w);
    // Blocks are chipped into a few broad faces, each with its own tilt.
    float chip = _Quality > 1.5 ? step(.5, frac(b.w * 7.3 + (bed - .5) * (b.w - .5) * 2.2 + along * .17 * (column - .5) + .25)) : 0.;
    float3 f = normalize(float3(away.x, 0., away.y) + (side * ((column - .5) * 1.5 + (b.w - .5) * .5 + (chip - .5) * .45)
                         + float3(0., .12 + .4 * frac(b.w * 13.7) * chip, 0.)) * (1. - .8 * calm));
    float key = dot(f, sun), fill = dot(f, normalize(float3(.62, .45, -.62)));
    float v = max(key, fill * .55) + .04 + (dab.x - .5) * .3 + (b.w - .5) * .12 * (1. - calm);
    // Rose and ochre only where the low sun strikes.
    float warm = smoothstep(.34, .78, key + (dab.y - .5) * .4) * RockLowSun();
    float pal = RockPalette(w);
    float3 c = RockWash(pal, v, warm);
    c *= .93 + .14 * dab.y;
    float lit = smoothstep(-.05, .3, key);
    // The top of a bed breaks off in a ledge that catches the sun, with its shadow tucked under the next.
    float lip = smoothstep(.88, .94, bed + (dab.x - .5) * .12) * step(.45, frac(b.w * 5.1)) * (1. - calm);
    c = lerp(c, lerp(RockInk(pal, 0), RockInk(pal, 1), lit * .5), lip * lerp(.3, .8, lit));
    c *= 1. - .3 * smoothstep(.12, .02, bed) * step(.45, frac(b.w * 3.7)) * (1. - calm);
    // Some joints open into a deep blue-violet crack, others only show where the planes turn.
    float deep = smoothstep(.45, .75, ns(float2(along * .3 + column * 9., w.y * .22))) * (1. - calm);
    float recess = smoothstep(.75, .06, b.z + (dab.x - .5) * .5);
    c *= 1. - float3(.34, .34, .18) * recess * deep;
    c = lerp(c, RockInk(pal, 6), smoothstep(.2, .04, b.z) * deep * .85);
    if (_Quality > 1.5)
    {
        // Faint rust strata inside a block.
        float strata = abs(frac(w.y * .55 + dot(w.xz, float2(.11, .06)) + b.w * 3. + dab.x * .5) - .5);
        c = lerp(c, c * float3(.90, .78, .72), smoothstep(.16, .05, strata) * smoothstep(.5, .7, dab.y) * .6);
    }
    c *= lerp(float3(.87, .89, 1.07), float3(1.01, 1.0, 1.0), smoothstep(-.15, .35, key));
    c = RockNoon(c, key);
    // The plane follows the column, not the pixel, so the marks do not swim on a curving wall.
    float2 plane = abs(n.x) > abs(n.z) ? float2(w.z, w.y) : float2(w.x, w.y);
    float2 toSun = abs(n.x) > abs(n.z) ? sun.zy : sun.xy;
    float shade = RockClose(key, distance(w, _WorldSpaceCameraPos));
    c = RockLift(c, n, shade);
    float3 marked = RockMarks(c, plane, toSun, lit, 1., RockTide(w.y), px, b.w);
    c = max(c + (marked - c) * (1. + .5 * shade), c * .55);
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
