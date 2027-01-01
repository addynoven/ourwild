#ifndef WILDBRUSH_AIR_INCLUDED
#define WILDBRUSH_AIR_INCLUDED

// The sketch's air, fog and ground colours (Reference/sketch/g.js). "Sketch space" is the world
// with z negated: the sketch looked towards -z, this world looks towards +z.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// The phone path (keyword WILDBRUSH_PHONE, set by Scenery/PhoneLook.cs): noise is read from a baked picture,
// and colour and fog are worked out at the corners, where there is no pixel width to ask for.
// So it is for the corners of the models and the grass everywhere.
#ifdef WILDBRUSH_PHONE
#define WB_FWIDTH(x) ((x) * 0. + 2.)
TEXTURE2D(_NoiseMap);
#elif defined(SHADER_STAGE_FRAGMENT)
#define WB_FWIDTH(x) fwidth(x)
#else
#define WB_FWIDTH(x) ((x) * 0. + 2.)
#endif
TEXTURE2D(_NoiseCorners); // the corners of ns, for computers (Scenery/NoiseCorners.cs)


float _Now, _FogStart, _FogDensity, _SunPatch, _NearShade;
// How fine to draw, 0 (a slow machine) to 3 (all of it). Set by Scenery/Quality.cs.
float _Quality;
// The time of day: set from the one palette (World/Day.cs) by Atmosphere.
float4 _SkyLo0, _SkyLo1, _SkyMi0, _SkyMi1, _SkyHi0, _SkyHi1, _Mist0, _Mist1, _Halo, _SunGlow, _LandTint, _LandLift;
float4 _SunWay, _LightDir, _SunDisc, _MoonDisc;
float _Night, _Lamplight, _Haze;
// The time of year, 0 to 4: 0 summer (the look there always was), 1 autumn, 2 winter, 3 spring; the
// fraction blends into the next, and past 3 back into summer. Set by Atmosphere.Season.
float _Season;
float4 _SeasonBlend; // autumn, winter, spring, and 1 while a glide sets them (World/Seasons.cs)
float4 _ShadeRect; // xy = corner, z = 1 / size
float4 _LandEnd; // x to y: over which metres from the middle of this world its land dissolves (Land/WorldView.cs); 0 while no world is shown
float4 _WindowRect; // the same for the shade and leaf pictures; w = 1: they cover only part of a big world

float2 WindowUv(float2 world) { return (world - _WindowRect.xy) * _WindowRect.z; }
// Nothing outside a picture that covers only part of the world; a whole one goes on with its edge.
float InWindow(float2 uv) { return _WindowRect.w > .5 && any(abs(uv - .5) > .5) ? 0. : 1.; }
TEXTURE2D(_ShadeMap);
SAMPLER(sampler_ShadeMap);
// r = metres to the sea's shore (World/Coast.cs), g = the cliff brush, b = openness to waves. Set by Land/WorldView.
TEXTURE2D(_SeaMap);
SAMPLER(sampler_SeaMap);
// By direction round the world: how far the sea goes on out there.
TEXTURE2D(_SeaRim);
// Shade of the broad-leaved trees alone, where the autumn leaves lie; all shade while _HasLeafMap is 0.
TEXTURE2D(_LeafMap);
float _HasLeafMap;
float _HasSea, _HasCliff;

float4 CoastAt(float2 world)
{
    return SAMPLE_TEXTURE2D_LOD(_SeaMap, sampler_SeaMap, (world - _ShadeRect.xy) * _ShadeRect.z, 0);
}

// Metres out to sea; negative on land, and far inland when there is no sea.
float Shore(float2 world) { return _HasSea > .5 ? (CoastAt(world).r - .5) * 32. : -16.; }
#include "Sea/Shore.hlsl"
#include "Sand.hlsl"
#include "Light.hlsl"
#ifdef WILDBRUSH_PC
#include "Pc.hlsl"
float4 _PcToLight;
float4 _PcClassicShade; // rgb = what real shade does to a colour in Classic, a = how much painted shade stands for it
#endif
// 0 as ever; the adventure spot sinks what is near into a deeper, blacker blue.
float _DeepNear;
// The look on foot (Scenery/Look.cs, set by Atmosphere). All 0 seen from above and until it is set: nothing changes then.
float4 _LookAir;    // rgb = the low air's colour in this mood, a = how much of it
float4 _LookAirWay; // x = 1: only towards the sun, y = more stars, z = fog lying in layers
float4 _LookNear;   // rgb = what the deep front does to a colour, a = looking down lifts the dark front
float4 _LookFloor;  // x = the forest floor, y = moss, z = fallen leaves, w = damp soil by the water
float4 _LookRim;    // rgb = the warm edge of the low sun on grass and near things
float4 _LookMoon;   // rgb = the moon's edge on trunks and tree tops
float4 _LookFire;   // x = how much a fire keeps its own warm colour in the light of the hour, y = its glow in the fog
float4 _LookWater;  // x = calmer lakes, y = more mirror, z = a dark edge under the bank
float4 _DreamAir;   // the dreamy look: x = soft layers of fog by height, y = their glow towards the sun, z = how much of it shows on foot, w = 1: one sheet less
float _DreamHigh;   // the same seen from above, 0 on foot: the land stays clear, mist in its low places and at the far edges
// Windows glow warm from outside in the evening and at night; 0 while the eye is in a room (Scenery/Weather.cs).
float _WindowWarm;
// Rooms with a roof (Play.Lamps.Room): the daylight of their windows, and with lamps or a stove on a warm
// fill light on everything in them. No room: the count is 0 and nothing changes.
float4 _Rooms[8];     // xyz = the middle of the room, w = how warm its lamps make it, 0 to 1
float4 _RoomSizes[8]; // xyz = half its width, height and depth, w = its turn in radians
float _RoomCount;
float4 _RoomDay;      // rgb = the light of the windows by day
float4 _RoomWarm;     // rgb = the fill of the lamps, a = how dark the corners stay
// The weather (Adventure/Play/Weather). All 0 without it: nothing changes then.
float4 _Weather;  // x = rain falling, y = how wet things are, z = clouds, w = the warm break after the rain
float4 _Weather2; // x = wind, y = metres round the eye where no rain falls (under a roof, in a cave), zw = how the rain leans
float4 _WetLook;  // rgb = what wetness does to a colour, a = the sheen on it
float4 _RainLook; // x = strokes, y = curtains, z = rings on water, w = puddles
float4 _SkyLook;  // x = how dull clouds make sky and land, y = how much thicker the air is in rain, z = the warmth of the break
float _SnowHold;  // 0 as ever; towards 1 the winter holds its snow back between snowfalls
float _RoomGlow;      // how much a lit room's glass glows, seen from outside; 0 while the eye is in a room

// x = 1 inside a room and 0 outside, soft through the wall; y = the warmth of its lamps;
// z = 1 in the open room, less where two faces meet; w = 1 in and close round the room (its glass, its sills).
// Far from every room there is nothing to ask. (Keeping the last answer in a static crashed Unity's shader compiler.)
float4 _RoomsAll; // xyz = the middle of all rooms, w = the square of how far they and their walls reach, 0 if not said
float4 RoomAt(float3 w)
{
    float3 off = w - _RoomsAll.xyz;
    int rooms = _RoomsAll.w > 0. && dot(off, off) > _RoomsAll.w ? 0 : (int)_RoomCount;
    float4 best = 0;
    float deep = -.6; // where two rooms meet, the one that has the point deeper in
    for (int r = 0; r < rooms; r++)
    {
        float3 p = w - _Rooms[r].xyz;
        float s, c;
        sincos(_RoomSizes[r].w, s, c);
        p.xz = float2(p.x * c - p.z * s, p.x * s + p.z * c);
        float3 in3 = _RoomSizes[r].xyz - abs(p);
        float least = min(in3.x, min(in3.y, in3.z));
        float inside = smoothstep(-.12, .06, least), about = smoothstep(-.6, -.15, least);
        // Where two faces meet, a corner or the foot of a wall, the light is less.
        float two = in3.x + in3.y + in3.z - max(in3.x, max(in3.y, in3.z));
        float open = lerp(1., smoothstep(-.1, 1.1, two), _RoomWarm.a);
        if (least > deep) { deep = least; best = float4(inside, _Rooms[r].w, open, about); }
    }
    return best;
}

// 1 in the open, 0 on the ground under a room's floor: no lamp shines through the boards.
float UnderFloor(float3 w)
{
    float3 off = w - _RoomsAll.xyz;
    int rooms = _RoomsAll.w > 0. && dot(off, off) > _RoomsAll.w ? 0 : (int)_RoomCount;
    float lit = 1.;
    for (int r = 0; r < rooms; r++)
    {
        float3 p = w - _Rooms[r].xyz;
        float s, c;
        sincos(_RoomSizes[r].w, s, c);
        p.xz = float2(p.x * c - p.z * s, p.x * s + p.z * c);
        float2 in2 = _RoomSizes[r].xz - abs(p.xz);
        lit *= 1. - smoothstep(-.45, .05, min(in2.x, in2.y)) * smoothstep(-.02, -.14, p.y + _RoomSizes[r].y);
    }
    return lit;
}

// The light in a room on a face that looks along n: windows by day, lamps when they are on.
float3 RoomLight(float4 room, float3 n)
{
    float3 day = _RoomDay.rgb * (1. - .85 * _Night);
    float3 warm = _RoomWarm.rgb * (room.y * (.6 + .4 * _Night));
#ifdef WILDBRUSH_PC
    if (_PcDream > .5)
    {
        day = lerp(day, float3(.16, .18, .50), _Night);
        warm *= 1. - .93 * _Night;
        return (day + warm) * room.z * (.88 + .12 * n.y);
    }
#endif
    return (day * (1. - .7 * room.y) + warm) * room.z * (.88 + .12 * n.y);
}

// Integer hash: float hashes left one-pixel spikes. Same numbers as Core/Noise.cs.
float Hash21(int2 p)
{
    uint h = (uint(p.x + 32768) * 1597334673u) ^ (uint(p.y + 32768) * 3812015801u);
    h = (h ^ (h >> 16)) * 1597334673u;
    return float(h >> 8) / 16777216.0;
}

float ns(float2 p)
{
    float2 cell = floor(p), f = p - cell;
    f = f * f * (3.0 - 2.0 * f);
#ifdef WILDBRUSH_PHONE
    // The same corners, baked: one read in the place of four hashes. It repeats every 256 cells.
    return SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_LinearRepeat, (cell + f + .5) / 256., 0).r;
#else
    // The four corners' numbers in one read. Worked out here they made the ground's shader 1.4 million letters
    // long, and the driver took seconds to build it. The land repeats after 256 cells, which nobody sees.
    float4 k = LOAD_TEXTURE2D(_NoiseCorners, int2(cell) & 255);
    float2 h = lerp(k.xz, k.yw, f.x);
    return lerp(h.x, h.y, f.y);
#endif
}

#ifdef WILDBRUSH_PHONE
float fb(float2 p) { return ns(p) * .65 + ns(p * 2.03 + 7.) * .35; }
#else
float fb(float2 p) { return ns(p) * .5 + ns(p * 2.03 + 7.) * .27 + ns(p * 4.1 + 3.) * .15 + ns(p * 8.3) * .08; }
#endif

#include "Season.hlsl"

// One time of day all round. How far a direction is from the sun: -0.9 looking at it, +0.9
// looking away, changing slowly over the whole circle so no view ever splits in two.
float AirX(float3 d)
{
    float flat = length(d.xz);
    float c = dot(d.xz / max(flat, 1e-4), _SunWay.xy);
    // Straight up there is no direction left to tell apart.
    return -.9 * c * saturate(flat * 1.5);
}

// Soft rose near the sun, dusty teal away from it.
float3 AirAt(float x, float y)
{
    float a = smoothstep(-1.3, 1.25, x);
    float3 lo = lerp(_SkyLo0.rgb, _SkyLo1.rgb, a);
    float3 mi = lerp(_SkyMi0.rgb, _SkyMi1.rgb, a);
    float3 hi = lerp(_SkyHi0.rgb, _SkyHi1.rgb, a);
    float3 c = lerp(lo, mi, smoothstep(0., .14, y));
    c = lerp(c, hi, smoothstep(.10, .66, y));
    float away = saturate((x + .9) / 1.8);
    float g = exp(-away * 20. - (y - .15) * (y - .15) * 18.);
    float halo = exp(-away * 4.5 - y * y * 7.);
    c = lerp(c, _Halo.rgb, halo * .34);
    // The mood of the hour on foot: the low air takes its colour, all round or only towards the sun.
    c = lerp(c, _LookAir.rgb, _LookAir.a * exp(-y * y * 9.) * lerp(1., 1. - away, _LookAirWay.x));
    float dull = _Weather.z * _SkyLook.x;
    if (dull > 0.)
    {
        // Under clouds the air is duller: a soft blue grey that keeps some of the colour of the hour, never flat.
        float grey = dot(c, float3(.3, .55, .15));
        c = lerp(c, lerp(float3(grey, grey, grey), float3(.80, .86, 1.) * grey, .6) * (1. - .12 * dull), dull);
    }
    // When the rain has gone the clouds break, and the sun comes through low and warm.
    c += _SunGlow.rgb * (exp(-away * 5. - (y - .22) * (y - .22) * 12.) * _Weather.w * _SkyLook.z * (1. - _Night));
    // By the sea the low sun is rose and gentler, so what stands against it keeps its shape.
    float3 rose = _HasSea > .5 ? float3(.99, .90, .99) : float3(1, 1, 1);
    return SeasonSky(lerp(c * lerp(float3(1, 1, 1), rose, halo), _SunGlow.rgb * rose * rose * rose, g * _SunGlow.a * (_HasSea > .5 ? .5 : 1.) * (1. - .75 * dull)));
}

float3 Air(float3 d) { return AirAt(AirX(d), d.y); }

// 0 standing on the ground, 1 looking down on the world to paint it. Everything the view from
// above does differently hangs on this, so the ground view stays as it is.
float Above() { return saturate(1. - _NearShade); }

TEXTURE2D(_Ridge0);
TEXTURE2D(_Ridge1);
TEXTURE2D(_Ridge2);
SAMPLER(sampler_Ridge0); // repeats sideways, clamps up and down, as the pictures are set

// How high the eye is, 0 to 1, as far as the backdrop cares.
float Lifted() { return saturate((_WorldSpaceCameraPos.y - 6.) / 18.); }

float3 MistTint(float x) { return lerp(_Mist0.rgb, _Mist1.rgb, smoothstep(-.8, .7, x)); }

// How blurred the treelines' pictures are read: sharp in the sky, smooth where the fog takes its colour
// from them at a corner (HazeOver), or a silhouette hit or missed there smears across the whole face.
static float _RidgeLod = 0.;
// What the treelines leave open of the sky behind them: stars and the moon stand behind the hills.
static float _RidgeOpen = 1.;

// A far treeline. Solid all the way down; it thins into the mist by the height of the view ray
// alone, so it never ends in an edge, whatever height the eye is at.
float3 Treeline(float3 c, float3 d, TEXTURE2D(map), float far, float height, float k, float shift, float2 fade, float seed)
{
    float flat = max(length(d.xz), .05);
    // Seen from a height the far woods are small and low on the horizon, not a wall that runs out
    // of the top of the picture.
    // Its foot then sinks a little under the horizon, so it sits on the far woods and does not float.
    float rise = (d.y + .065 * Lifted()) * (1. + 2.2 * Lifted());
    float y = min(_WorldSpaceCameraPos.y, 10.) + (far + 5.6) * rise / flat;
    // No far woods where the sea goes on to the horizon: they sink towards it.
    float gone = _HasSea > .5 ? SAMPLE_TEXTURE2D_LOD(_SeaRim, sampler_Ridge0, float2(atan2(d.x, d.z) / 6.2831853, .5), 0).r : 0.;
    float v = (y + 6.) / height + smoothstep(.0, .8, gone) * 1.05;
    if (v > 1. || rise <= fade.x) return c;
    float u = atan2(d.x, d.z) / 6.2831853 * 2. + shift;
    float a = SAMPLE_TEXTURE2D_LOD(map, sampler_Ridge0, float2(u, max(v, .004)), _RidgeLod).a;
    // The slope behind the trees rises a little way up between the trunks, raggedly, in the trees' own
    // colour, and turns to haze only further down: a gap there showed as a pale drip. The foot line is
    // the one Painters.Ridge draws.
    float foot = 1. - (300. - 70. * sin(u * 6.2831853 + seed) - 34. * sin(u * 12.566371 + 1.)) / 512.;
    float slope = foot + .045 + .05 * (_RidgeLod > 0. ? .5 : ns(float2(u * 260., seed)));
    float soft = .012 + .012 * _RidgeLod;
    a = max(a, smoothstep(slope + soft, slope - soft, v));
    _RidgeOpen *= 1. - smoothstep(.3, .55, a);
    float melt = smoothstep(foot - .24, foot + .02, v);
    float x = AirX(d);
    float3 air = AirAt(x, d.y);
    float3 tree = lerp(air * float3(.76, .66, .78), air * float3(.46, .68, .84), smoothstep(-.8, .7, x));
    // Only ever darken towards the tree colour: a line never paints pale shapes over the one behind.
    return lerp(c, tree, smoothstep(.3, .55, a) * melt * k * 2. * smoothstep(fade.x, fade.y, rise));
}

// The whole backdrop: air, streaked clouds, three treelines and the mist at their feet. The sky
// draws it, and fog fades distant things into it, so nothing far off can stand out against it.
float3 SkyColor(float3 d)
{
    float3 c = Air(d);
    float x = AirX(d);
    if (d.y > .12)
    {
        // More of the streaked clouds as the weather closes in, a little darker underneath.
        float k = smoothstep(.52 - .22 * _Weather.z, .72 - .16 * _Weather.z, fb(float2(d.x * 2.2 + d.z * .9 + d.y * 1.5 + _Now * .004, d.y * 11.))) * smoothstep(.12, .3, d.y);
        c = lerp(c, MistTint(x) * float3(1.03, 1.01, .99) * (1. - .16 * _Weather.z), k * (.55 + .25 * _Weather.z));
    }
    c = Treeline(c, d, _Ridge2, 235., 130., .24, .43, float2(.01, .26), 14.);
    c = Treeline(c, d, _Ridge1, 160., 78., .36, .18, float2(.0, .22), 8.);
    c = Treeline(c, d, _Ridge0, 105., 44., .50, .73, float2(-.02, .18), 3.);
    return lerp(c, lerp(Air(float3(d.x, .02, d.z)), MistTint(x), .25), smoothstep(.05, -.04, d.y + .065 * Lifted()) * .8);
}

// What the light of this hour does to the colour of a thing.
float3 Lit(float3 c)
{
    float dull = _Weather.z * _SkyLook.x;
    c = lerp(c, dot(c, float3(.3, .55, .15)), saturate(_LandTint.a + .22 * dull));
    // Under clouds the light is cooler and a little less; the break after the rain warms it again.
    c *= lerp(float3(1, 1, 1), float3(.84, .88, .96), dull) + float3(.14, .08, .01) * (_Weather.w * _SkyLook.z * (1. - _Night));
    return SeasonGrade(c * _LandTint.rgb + _LandLift.rgb);
}

// From above with the soft fog: 0 over the land one looks at, 1 at the far edge, where the fog may take all. It is
// whole where the trees are left out (ForestRules.FogReach), so none of them goes while it can still be seen.
float HighFar(float d)
{
    float end = _FogStart + 3. / max(_FogDensity * (1. + _Weather.x * _SkyLook.y), 1e-5);
    return smoothstep(.65 * end, end, d);
}

// What of the air changes slowly from one place to the next: the far colour and its share, the mist's colour,
// and how much of the low mist and of the layers there is where they are thickest.
void HazeSlow(float3 w, out float4 distant, out float4 mist, out float layers)
{
    float3 v = w - _WorldSpaceCameraPos;
    float d = length(v);
    v /= max(d, 1e-4);
    // In rain the air is thicker: the trees behind it stand paler.
    float f = 1. - exp(-pow(max(d - _FogStart, 0.) * _FogDensity * (1. + _Weather.x * _SkyLook.y), 1.15));
    // However soft the fog: at 60 m an animal still stands out, and only further off may it take all.
    if (_DreamAir.z > 0.) f = min(f, lerp(1., lerp(.55, 1., smoothstep(60., 86., d)), _DreamAir.z));
    // From above no veil over everything: the land keeps its own colours and shapes.
    if (_DreamHigh > 0.) f = min(f, lerp(1., lerp(.2, 1., HighFar(d)), _DreamHigh));
    // The last of the land always dissolves, so the world never shows an edge.
    if (_LandEnd.y > 0.) f = max(f, smoothstep(_LandEnd.x, _LandEnd.y, length(w.xz)));
    mist.a = smoothstep(10., 46., d - (_FogStart - 7.)) * min(.62 * _Haze, .9);
    layers = 0.;
    if (_LookAirWay.z > 0.)
    {
        // Fog in layers on foot: it thickens in soft steps with the distance, in ragged banks, so each row
        // of trunks stands dark against a paler one.
        float t = max(d - 6. + (ns(w.xz * .07 + _Now * .008) - .5) * 10., 0.) / 11.;
        layers = saturate((floor(t) + smoothstep(.3, .7, frac(t))) * .27) * _LookAirWay.z;
    }
    float x = AirX(v);
    float3 a = AirAt(x, max(v.y, 0.) * .7 + .02);
    float3 deep = lerp(a * float3(.80, .66, .80), a * float3(.50, .76, .94), smoothstep(-.8, .7, x));
    deep = lerp(deep, a, Above() * .5);
    distant = float4(deep, f);
    if (f > .62) distant.rgb = lerp(deep, SkyColor(v), smoothstep(.62, 1., f));
    mist.rgb = lerp(a, MistTint(x), .25);
    if (_DreamAir.y > 0.)
    {
        // The fog is lit from behind: warm and bright towards the sun. The farthest keeps the sky's own colour.
        float toward = saturate(-x / .9);
        float3 glow = lerp(a, _LookAir.rgb, .5) * (_DreamAir.y * (1. - .7 * _Night) * toward * toward);
        mist.rgb += glow * .28;
        distant.rgb += glow * (.18 * (1. - smoothstep(.62, 1., f)));
    }
}

// How thick the mist lies on this very spot: it thins out fast with the height.
float HazeThick(float3 w, float f, float most, float layers)
{
    float l = SeasonMist(exp(-max(w.y + .6, 0.) * .30) * most, w, distance(w, _WorldSpaceCameraPos));
    // The layers lie low, by the height of the eye's own feet.
    if (layers > 0.) l = max(l, exp(-max(w.y - _WorldSpaceCameraPos.y + 1.7, 0.) * .22) * layers);
    if (_DreamAir.x > 0.)
    {
        // Three soft sheets of fog one over another, by the height over the eye's own feet, drifting in
        // banks; clear close by, so one sees where one walks.
        float3 from = w - _WorldSpaceCameraPos;
        float y = from.y + 1.7 + (ns(w.xz * .05 + _Now * .01) - .5) * 1.6;
        float low = exp(-(y - .2) * (y - .2) * .9), middle = exp(-(y - 3.6) * (y - 3.6) * .6);
        float sheets = max(low, middle * .75);
        if (_DreamAir.w < .5) sheets = max(sheets, exp(-(y - 7.6) * (y - 7.6) * .3) * .5);
        l = max(l, sheets * smoothstep(7., 30., length(from.xz)) * _DreamAir.x);
    }
    float bank = 0.;
    if (_DreamHigh > 0.)
    {
        // Seen from above: ragged banks, only low down.
        bank = smoothstep(.5, .75, ns(w.xz * .028 + _Now * .012)) * exp(-max(w.y - .4, 0.) * .3);
        l = max(l, bank * .5 * _DreamHigh);
    }
    l *= (1. - f * .4) * (1. - smoothstep(.75, 1., f));
    if (_DreamAir.z > 0.)
        l = min(l, lerp(1., lerp(.45, .92, smoothstep(55., 170., distance(w, _WorldSpaceCameraPos))), _DreamAir.z));
    if (_DreamHigh > 0.)
        l = min(l, lerp(1., lerp(lerp(.12, .55, bank), 1., HighFar(distance(w, _WorldSpaceCameraPos))), _DreamHigh));
    return l;
}

// The moon from above, on what of the night land turns to it or stands high (0 on foot and by day).
float MoonHigh() { return _DreamHigh * _Night; }

void HazeParts(float3 w, out float3 k, out float f, out float3 mist, out float thick)
{
    float4 distant, low;
    float layers;
    HazeSlow(w, distant, low, layers);
    k = distant.rgb;
    f = distant.a;
    mist = low.rgb;
    thick = HazeThick(w, f, low.a, layers);
}

// A fire glows in the fog between it and the eye. (The colour's alpha says how much of a fire a lamp is.)
// Only a fire seen from afar: close to, the glow lay over the whole picture and burnt faces, water and sky out.
float3 FireInFog(float3 w)
{
    float3 sum = 0;
#ifdef WILDBRUSH_PC
    if (_PcDream > .5) return sum; // the marched fog has the fires in it (PcAir.shader)
#endif
    if (_LookFire.y <= 0.) return sum;
    float3 v = w - _WorldSpaceCameraPos;
    float d = length(v);
    v /= max(d, 1e-4);
    for (int n = 0; n < (int)_SpotCount; n++)
    {
        float3 to = _SpotLights[n].xyz - _WorldSpaceCameraPos;
        // The point of the sight line nearest the fire, no further than the thing seen.
        float along = clamp(dot(to, v), 0., d);
        float fall = saturate(1. - length(to - v * along) / max(_SpotLights[n].w * 1.3, .1));
        float seen = max(smoothstep(6., 32., length(to)), .05 * _Night);
        sum += _SpotColours[n].rgb * (fall * fall * fall * seen * saturate(along * .12) * saturate(_SpotColours[n].a));
    }
    return sum * _LookFire.y;
}

float3 Hazed(float3 c, float3 w)
{
#ifdef WILDBRUSH_PC
    if (_PcDream > .5) return c; // one fog: PcAir.shader lays it over the finished picture
#endif
    float3 k, mist;
    float f, thick;
    HazeParts(w, k, f, mist, thick);
    return lerp(lerp(c, k, f), mist, thick) + FireInFog(w);
}

// The same as two parts to apply later: colour * a + rgb.
float4 HazeOver(float3 w)
{
#ifdef WILDBRUSH_PC
    if (_PcDream > .5) return float4(0, 0, 0, 1);
#endif
    float3 k, mist;
    float f, thick;
    _RidgeLod = 5.;
    HazeParts(w, k, f, mist, thick);
    _RidgeLod = 0.;
    return float4(lerp(k * f, mist, thick), (1. - f) * (1. - thick));
}

// The same air worked out at the corners of a model and laid over its colour in every pixel: thousands of
// leaves and trunks lie over each other, and the sky behind each of them is far too much to ask per pixel.
struct Haze
{
    float4 distant : TEXCOORD5;
    float4 mist : TEXCOORD6;
    float4 more : TEXCOORD7; // x = the layers, yzw = fires glowing in the fog
};

Haze HazeAt(float3 w)
{
    Haze h;
    _RidgeLod = 5.;
    HazeSlow(w, h.distant, h.mist, h.more.x);
    _RidgeLod = 0.;
    h.more.yzw = FireInFog(w);
    return h;
}

float3 HazedBy(float3 c, float3 w, Haze h)
{
#ifdef WILDBRUSH_PC
    if (_PcDream > .5) return c;
#endif
    float f = saturate(h.distant.a);
    return lerp(lerp(c, h.distant.rgb, f), h.mist.rgb, HazeThick(w, f, h.mist.a, h.more.x)) + h.more.yzw;
}

float3 FoggedBy(float3 c, float3 w, Haze h)
{
    float4 room = RoomAt(w);
    if (room.x <= 0.) return HazedBy(Lit(c), w, h);
    float3 own = lerp(Lit(c), c, room.x);
    float d = distance(w, _WorldSpaceCameraPos);
    float clear = lerp(smoothstep(16., 9., d), .35 + .65 * smoothstep(90., 24., d), room.y);
    return lerp(HazedBy(own, w, h), own, room.x * clear);
}

// In a room the light is the room's own, not the hour's, and seen from close by no mist lies in it.
float3 Fogged(float3 c, float3 w)
{
    float3 done;
    if (_RoomCount < .5) done = Hazed(Lit(c), w);
    else
    {
        float4 room = RoomAt(w);
        float3 own = lerp(Lit(c), c, room.x);
        float d = distance(w, _WorldSpaceCameraPos);
        // A lit room shines through the mist of the evening; a dark one sinks into it like the trees round it.
        float clear = lerp(smoothstep(16., 9., d), .35 + .65 * smoothstep(90., 24., d), room.y);
        done = lerp(Hazed(own, w), own, room.x * clear);
    }
    return done;
}

// What fires and lamps add to a thing of colour c: warm whatever the hour's own light is, so a night fire
// is orange on the ground and the trunks, not blue.
// n = 0 for something lit from every side.
float3 Firelight(float3 c, float3 w, float3 n)
{
    float3 glow = SoftLight(SpotGlow(w, n));
    float3 keep = lerp(float3(1, 1, 1), 1. / max(_LandTint.rgb, .2), saturate(_LookFire.x));
    if (_RoomCount > .5)
    {
        // In a room the hour's light is not laid over it afterwards: nothing to make up for.
        keep = lerp(keep, float3(1, 1, 1), RoomAt(w).x);
        glow *= UnderFloor(w);
    }
#ifdef WILDBRUSH_PC
    if (_PcDream > .5) glow *= 1. + .2 * _Night; // as PcAir.shader counts on; more would burn out to white
#endif
    return (c + .03 * saturate(_LookFire.x)) * glow * keep;
}

// On the PC the sun and the moon cast real shadows. In Dreamy what they do not reach turns navy, what they do turns
// warm; in Classic the lit side stays as it is and the shaded one is a gentle, slightly cooler shade of its own.
float3 Sunned(float3 c, float3 w)
{
#ifdef WILDBRUSH_PC
    float out_ = _RoomCount > .5 ? 1. - RoomAt(w).x : 1.;
    if (_PcDream > .5) return c * lerp(float3(1, 1, 1), lerp(_PcShade.rgb, _PcSunned.rgb, PcSunSeen(w)), out_);
    if (_PcShadows.w < .5) return c;
    // Where tree shade is painted already, the real one counts less: not darkened twice.
    float dark = (1. - PcSunSeen(w)) * (1. - PaintedShade(w.xz) * _PcClassicShade.a) * out_;
    return c * lerp(float3(1, 1, 1), _PcClassicShade.rgb, dark);
#else
    return c;
#endif
}

// The foreground sinks into blue shade: the darkest thing in the picture is what is nearest.
// Only the shade of it; Foreground adds the light of fires and lamps.
float3 Fronted(float3 c, float3 w)
{
    float3 from = w - _WorldSpaceCameraPos;
    float far = length(from);
    // Looking down at one's own boots the whole picture is foreground: the shade lifts, so ground, boots and grass show.
    float down = 1. - _LookNear.a * smoothstep(.35, .85, -from.y / max(far, 1e-3));
    // Snow keeps its light near the eye: the dark foreground mostly lifts in winter.
    // In a room nothing of the forest's dark front.
    if (_RoomCount > .5) down *= 1. - RoomAt(w).x;
    float near = smoothstep(11., 3., far) * _NearShade * (1. - .65 * SeasonWeights().y) * down;
    float3 done = lerp(c, c * float3(.42, .64, .84) + float3(0., .008, .02), near);
    if (_DeepNear > 0.)
    {
        float3 deep = dot(_LookNear.rgb, float3(1, 1, 1)) > 0. ? _LookNear.rgb : float3(.36, .50, .78);
        // Snow keeps more of its light in the dreamy look, so that winter is not all dusk.
        float snow = 1. - .4 * SeasonWeights().y * _DreamAir.z;
        done = lerp(done, done * deep + float3(0., .004, .016), smoothstep(24., 3., far) * _DeepNear * down * snow);
    }
    return Sunned(done, w);
}

// Light added to a colour that the hour is still to be laid over (Lit, out of doors): held under the limit as it
// will look on screen (ClassicPc.cs).
float3 Held(float3 lit, float3 add, float3 w)
{
#ifdef WILDBRUSH_PC
    if (_PcBurn.y > 0.)
    {
        float3 hour = max(_LandTint.rgb, .2);
        if (_RoomCount > .5) hour = lerp(hour, float3(1, 1, 1), RoomAt(w).x);
        return NoBurn(lit * hour, add * hour) / hour;
    }
#endif
    return lit + add;
}

// The light of a fire on something the sky lights already: the brighter it is, the less of the fire shows, so by
// day pale stones round a fire turn warm and not white.
float3 WithFire(float3 lit, float3 fire, float3 w)
{
#ifdef WILDBRUSH_PC
    // In Dreamy the warm light takes the place of the blue one where it falls, or a fire by night is pink.
    float warm = saturate(max(fire.r, fire.g) * 1.6) * _Night * step(.5, _PcDream);
    lit *= lerp(float3(1, 1, 1), float3(1., .62, .34), warm);
#endif
    return Held(lit, fire * saturate(1. - lit * _LandTint.rgb), w);
}

float3 Foreground(float3 c, float3 w) { return WithFire(Fronted(c, w), Firelight(c, w, float3(0, 0, 0)), w); }

// Wet from the rain: a little darker and deeper, with a soft sheen of the sky on what looks up, most where
// water stands in the hollows. n = 0 for something with no face of its own. Dry under a roof.
float3 WetOver(float3 c, float3 w, float3 n)
{
    float wet = _Weather.y;
    if (wet <= 0.) return c;
    if (_RoomCount > .5) wet *= 1. - RoomAt(w).x;
#ifdef WILDBRUSH_PHONE
    // A phone keeps the darker colour and leaves the sheen.
    return lerp(c, c * _WetLook.rgb, wet);
#else
    float3 v = normalize(_WorldSpaceCameraPos - w);
    float faced = dot(n, n) > .5 ? 1. : 0.;
    float3 up = lerp(float3(0, 1, 0), n, faced);
    float graze = 1. - saturate(dot(up, v));
    float pool = smoothstep(.52, .74, ns(w.xz * .3 + 4.)) * smoothstep(.88, .97, up.y) * faced * _RainLook.w;
    float3 sky = Air(normalize(float3(-v.x, abs(v.y) + .08, -v.z)));
    float sheen = graze * graze * graze * lerp(.12, saturate(up.y), faced) * _WetLook.a * (1. + 1.5 * pool);
#ifdef WILDBRUSH_PC
    // Dreamy: a thin mirror on what lies flat, most in the puddles and at a slant, and the fires and windows in it.
    if (_PcDream > .5)
    {
        float flatness = smoothstep(.8, .97, up.y) * faced;
        float mirror = (.10 + .55 * graze * graze * graze) * (1. + 1.4 * pool) * flatness;
        float3 glint = SpotGlow(w + float3(0., 1.2, 0.), float3(0, 0, 0)) * (pool * .5 * flatness);
        return lerp(c, c * _WetLook.rgb, wet) + (sky * (sheen * .5 + mirror) + glint) * wet;
    }
#endif
    return lerp(c, c * _WetLook.rgb, wet) + sky * (sheen * wet);
#endif
}

// r = shade under trees, g = golden meadow, b = bare or stony ground.
float3 ShadeAt(float2 world)
{
    return SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, WindowUv(world), 0).rgb * InWindow(WindowUv(world));
}

float3 GroundColor(float2 world)
{
    float2 p = float2(world.x, -world.y);
    float above = Above();
    float a = fb(p * .16), b = fb(p * .55 + 9.);
    float3 c = lerp(float3(.07, .20, .27), float3(.13, .33, .30), smoothstep(.3, .65, a));
    c = lerp(c, float3(.30, .38, .22), smoothstep(.45, .75, b) * .55);
    float2 q = float2(dot(p, float2(.83, -.55)), dot(p, float2(.55, .83)));
    float sketchOnly = smoothstep(3., -6., p.y) * smoothstep(9., -3., p.x);
    // In the sketch the sun lies in long streaks near the eye; a whole world, seen from above, wants
    // broken patches instead, or the streaks read as stripes.
    float su = _SunPatch > .5
        ? smoothstep(.50, .66, fb(float2(q.x * .055 + 2., q.y * .36))) * sketchOnly
        : smoothstep(.52, .70, fb(float2(q.x * .075 + 2., q.y * .15))) * .7;
    c = lerp(c, float3(.80, .56, .34), su * .62);
    if (above > 0.)
    {
        // From above: broad, close colours that run into each other, not patches.
        float3 wash = lerp(float3(.10, .26, .29), float3(.17, .36, .29), smoothstep(.2, .8, fb(p * .021 + 5.)));
        wash = lerp(wash, float3(.28, .39, .25), smoothstep(.25, .85, fb(p * .055)) * .45);
        wash = lerp(wash, float3(.46, .40, .28), smoothstep(.35, .85, fb(p * .017 + 31.)) * .4);
        c = lerp(c, wash, above);
    }
    float3 shade = ShadeAt(world);
    float shore = Shore(world), inland = 40.;
    if (shore > -13.)
    {
        // Sand along the sea, running out into the grass in a ragged edge.
        inland = -shore + 3. * (fb(p * .45) - .5) + 1.2 * (ns(p * 1.7) - .5);
        float3 sand = lerp(float3(.62, .48, .46), float3(.93, .73, .54), smoothstep(.25, .7, fb(p * float2(.35, .9) + 3.)));
        sand *= 1. + (ns(float2(p.x * .7 + ns(p * .2) * 3., p.y * 3.)) - .5) * .16 + (ns(p * 9.) - .5) * .10 * saturate(1.4 - WB_FWIDTH(p.x) * 6.);
        c = lerp(sand, c, smoothstep(6.5, 10.5, inland));
        c = lerp(float3(.66, .52, .50), c, smoothstep(-.2, 2.2, inland));
        shade.r *= smoothstep(4., 8., inland);
    }
    c = lerp(c, float3(.66, .52, .28), shade.g * smoothstep(.35, .7, fb(p * .4 + 3.)) * .6);
    c = lerp(c, float3(.25, .22, .30), shade.b * .5);
    c = PaintedGround(c, world);
    float leaves = _HasLeafMap > .5
        ? SAMPLE_TEXTURE2D_LOD(_LeafMap, sampler_ShadeMap, WindowUv(world), 0).r * InWindow(WindowUv(world)) : shade.r;
    c = SeasonGround(c, world, float3(leaves, shade.g, shade.b), inland);
    return lerp(c, c * float3(.42, .50, .72), shade.r);
}

// Mist lying in drifts, seen from above between the rows of trees.
float3 RowMist(float3 c, float3 w, float amount)
{
    float drift = smoothstep(.48, .78, ns(w.xz * .045 + _Now * .012));
    float x = AirX(normalize(w - _WorldSpaceCameraPos));
    float3 mist = MistTint(x) * lerp(float3(.8, .74, .84), float3(.765, .767, .83), smoothstep(-.8, .7, x));
    return lerp(c, mist, drift * amount * .5 * Above());
}

// The broad colours of the floor on foot, needles and moss: also what the tufts that stand on it take, so that
// they are of the ground they grow from. No derivatives: a vertex asks too.
float3 FloorCover(float3 c, float2 world)
{
    float2 p = float2(world.x, -world.y);
    float3 shade = ShadeAt(world);
    float big = fb(p * .09 + 21.), mid = fb(p * .31 + 5.), fine = ns(p * 1.9 + 13.);
    // Under the trees and on bare earth; the meadow keeps its grass.
    float under = saturate(shade.r * 1.2 + shade.b) * (1. - .7 * shade.g);
    float3 needles = lerp(float3(.30, .19, .13), float3(.47, .31, .17), mid);
    float3 f = lerp(c, needles, under * smoothstep(.22, .55, big + (fine - .5) * .25) * .85);
    float3 moss = lerp(float3(.15, .29, .12), float3(.35, .45, .16), fine);
    return lerp(f, moss, smoothstep(.50, .66, mid + (fine - .5) * .22) * (.3 + .55 * under) * _LookFloor.y);
}

// The forest floor on foot: brown needles under the trees, cushions of moss, fallen leaves in warm colours
// lying in drifts, darker damp soil by the water. All from noise and the shade map, with soft edges.
float3 ForestFloor(float3 c, float3 w, float wet)
{
    float2 p = float2(w.x, -w.z);
    float3 shade = ShadeAt(w.xz);
    float mid = fb(p * .31 + 5.);
    float under = saturate(shade.r * 1.2 + shade.b) * (1. - .7 * shade.g);
    float3 f = FloorCover(c, w.xz);
    // Close by the earth is dabs of a flat brush that follow each other's way, not a blur; gone before they would shimmer.
    float close = saturate(1.5 - WB_FWIDTH(p.x) * 45.);
    if (close > 0.)
    {
        float way = fb(p * .23 + 60.) * 14.;
        for (int j = 0; j < 3; j++)
        {
            float2 net = p * (2.3 + j * 1.45) + j * 9.1 + 31., to = frac(net) - .5;
            float mine = Hash21(int2(floor(net)) + int2(j * 31, 5)), si, co;
            to += (float2(frac(mine * 23.7), frac(mine * 61.3)) - .5) * .5;
            sincos(way + (mine - .5) * 1.4, si, co);
            to = float2(to.x * co - to.y * si, to.x * si + to.y * co);
            f *= 1. + smoothstep(.19, .15, abs(to.y) * 1.25 + to.x * to.x * .75) * (frac(mine * 37.1) - .48) * .42 * close;
        }
        // Leaves: pointed ovals of a hand's width, each turned its own way, many where they have drifted together.
        float drift = smoothstep(.42, .68, fb(p * .21 + 40.)) * (.35 + .65 * under);
        for (int k = 0; k < 2; k++)
        {
            float2 grid = p * (k == 0 ? 7.5 : 5.2) + k * 13.7, at = frac(grid) - .5;
            float own = Hash21(int2(floor(grid)) + int2(k * 57, 11)), s, turn;
            at += (float2(frac(own * 17.3), frac(own * 43.7)) - .5) * .45;
            sincos(own * 25., s, turn);
            at = float2(at.x * turn - at.y * s, at.x * s + at.y * turn);
            float shape = smoothstep(.15, .12, abs(at.y) + at.x * at.x * 2.3) * step(1. - .75 * drift, frac(own * 91.7));
            float3 leaf = lerp(float3(.70, .33, .12), float3(.86, .60, .20), frac(own * 57.1)) * (at.y > 0. ? 1. : .84);
            f = lerp(f, leaf, shape * close * _LookFloor.z);
        }
    }
    float3 soil = lerp(float3(.12, .10, .10), float3(.22, .16, .13), mid);
    f = lerp(f, soil, smoothstep(.05, .45, wet + (mid - .5) * .2) * _LookFloor.w);
    // The shade of the trees lies on it, lighter than on the old bare earth.
    return f * lerp(float3(1, 1, 1), float3(.62, .66, .80), shade.r);
}

// The ground as painted: patches, grain, and purple-brown banks near the water.
// (The shade map's alpha is how near painted water is.)
float3 GroundPaint(float3 w)
{
    float2 p = float2(w.x, -w.z);
    float3 c = GroundColor(w.xz);
    float3 bank = lerp(float3(.24, .17, .26), float3(.46, .31, .33), fb(p * float2(1.3, 2.6)));
    float wet = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, WindowUv(w.xz), 0).a * InWindow(WindowUv(w.xz)) * (1. - _SunPatch);
    // By the sea the beach is sand, not a river's dark bank.
    float river = 1. - smoothstep(-11., -7., Shore(w.xz)) * (1. - smoothstep(.04, .3, wet));
    c = lerp(c, bank, river * max(smoothstep(-.15, -.62, w.y), smoothstep(.04, .5, wet) * smoothstep(.55, -.1, w.y + .35 * fb(p * .9))));
    // On foot the earth is a painted forest floor; the sea's sand stays sand.
    if (_LookFloor.x > 0.)
        c = lerp(c, ForestFloor(c, w, wet), _LookFloor.x * (_HasSea > .5 ? smoothstep(-6., -11., Shore(w.xz)) : 1.));
    float above = Above();
#ifndef WILDBRUSH_PHONE
    c *= lerp(.82 + .36 * fb(p * float2(2.2, 5.)), 1., above);
#endif
    if (above > 0.)
    {
        // Brush marks and blades big enough to be seen from the air; the finest fade out before
        // they would shimmer.
        float fine = saturate(1.4 - WB_FWIDTH(p.x) * 4.);
        float blades = ns(float2(p.x * 3.1 + ns(p * .8) * 2.5, p.y * .8));
        float brush = ns(float2(p.x * .9 + ns(p * .22) * 3. + 17., p.y * .3));
        c *= 1. + ((blades - .5) * .55 * fine + (brush - .5) * .32 - smoothstep(.62, .9, ns(p * .55)) * .18) * above;
        c += smoothstep(.66, .92, blades) * fine * above * float3(.06, .10, .05);
    }
    return c;
}

#endif
