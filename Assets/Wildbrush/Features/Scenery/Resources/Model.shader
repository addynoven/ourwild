// The adventure's models (docs/adventure-models.md): vertex colour (linear, the alpha says how far the wind
// moves a point), Solid, Leaf (cut out by its picture), Glow and Glass, in the haze of Air.hlsl.
Shader "Wildbrush/Model"
{
    Properties
    {
        _Picture ("Leaves", 2D) = "white" {}
        _Kind ("0 solid, 1 leaf, 2 glow, 3 glass", Float) = 0
        _Hand ("The player's own: over every wall", Float) = 0
        _Unlit ("Its light is painted in (far pictures)", Float) = 0
        _Tree ("1 sheds its leaves, 2 evergreen or bush, 3 flower or fern", Float) = 0
        _Src ("Source blend", Float) = 1
        _Dst ("Target blend", Float) = 0
        _Write ("Writes depth", Float) = 1
        // Here so that every material has its own zero, and no house's paint runs on into what is drawn next.
        _DyeWall ("A house's walls, painted anew", Vector) = (0, 0, 0, 0)
        _DyeRoof ("And its roof", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Air.hlsl"
        #include "Cave.hlsl"
        #include "GrassMotion.hlsl"
        #ifdef WILDBRUSH_PC
        #include "PcRoom.hlsl"
        #endif
        #define BOW_START .16 // RodBow.Handle

        TEXTURE2D(_Picture);
        SAMPLER(sampler_Picture);
        float4 _Picture_TexelSize;
        float _Kind, _Hand, _Unlit, _Tree;
        // A house painted anew (CabinHome.Dye): colour in xyz, 1 in w. Zero for everything else.
        float4 _DyeWall, _DyeRoof;

        // A vertex colour that is some shade of `was` becomes the same shade of `dye`.
        float3 Dyed(float3 c, float3 was, float4 dye)
        {
            float k = dot(c, was) / dot(was, was);
            float off = distance(c, was * k);
            return dye.w > .5 && k > .6 && k < 1.6 && off < length(was) * .07 ? dye.xyz * k : c;
        }
        // A fishing rod that its line bends (RodBow.cs): the fist; the way it points and how much of it bends;
        // how far its tip goes aside and comes back. All zero for everything else.
        float4 _BowFrom, _BowAlong, _BowBy;
        // The forest floor (Land/ForestView): 1 grass in the ground's colour, 2 growth that keeps its own above its foot.
        float _Floor;
        float4 _Walker, _LawnEdge;

        struct A
        {
            float4 p : POSITION; float3 n : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct V
        {
            float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 color : COLOR;
            float3 ground : TEXCOORD3; // the forest floor's growth: the colour of the ground under it
            Haze haze;
        };

        V Place(A a)
        {
            UNITY_SETUP_INSTANCE_ID(a);
            V o = (V)0;
            // TIMBER and ROOF of tools/models/cabin/shell.py.
            a.color.rgb = Dyed(Dyed(a.color.rgb, float3(.072, .043, .034), _DyeWall), float3(.012, .016, .026), _DyeRoof);
            o.w = TransformObjectToWorld(a.p.xyz);
            o.n = TransformObjectToWorldNormal(a.n);
            if (_Hand < .5)
            {
                // A slow gust over the land and a quick shiver, each plant in its own time.
                float3 foot = TransformObjectToWorld(float3(0, 0, 0));
                float gust = sin(_Now * .9 + foot.x * .21 + foot.z * .17);
                float shiver = sin(_Now * 2.7 + foot.x * 1.3 + o.w.y * 2. + o.w.z);
                o.w.xz += GrassSway(o.w, float2(.8, .6) * (gust * .09 + shiver * .03)) * (a.color.a * (1. + 1.8 * _Weather2.x));
                // The PC meadow's seed heads (the lawn's blades marked 1 in uv.x) stand in groups only.
                if (_Floor > 2.5 && a.uv.x > .5 && ns(foot.xz * .3 + 11.) < .66) o.w = foot - float3(0., .1, 0.);
                else if (_Floor > .5) o.w = GrassPlace(foot, TransformObjectToWorld(a.p.xyz), o.w, a.color.a * (_Floor > 2.5 ? 2. : 1.));
                // Winter's grass (the tufts, 1, and the lawn, 3): fewer stand out of the snow, and shorter.
                if ((_Floor > 2.5 || (_Floor > .5 && _Floor < 1.5)) && SeasonAny())
                {
                    float winter = SeasonAt(foot.xz).y;
                    float own = frac(sin(dot(foot.xz, float2(39.346, 11.135))) * 24634.6345);
                    // One that is under goes flat into one point: no pixel of it is drawn.
                    if (own < winter * (_Floor > 2.5 ? .65 : .45)) o.w = foot - float3(0., .1, 0.);
                    else o.w.y = lerp(o.w.y, foot.y, winter * .4);
                }
                // Ferns and flowers: none are left in the deep snow.
                else if (_Tree > 2.5 && SeasonAny()
                    && frac(sin(dot(foot.xz, float2(39.346, 11.135))) * 24634.6345) < SeasonAt(foot.xz).y * 1.15) o.w = foot - float3(0., .1, 0.);
                // The season of the whole crown is that at its foot; and one number of its own.
                if (_Tree > .5) o.ground = float3(foot.xz, frac(sin(dot(foot.xz, float2(12.9898, 78.233))) * 43758.5453));
                // The floor's growth leans away from the walker's feet.
                float2 away = foot.xz - _Walker.xz;
                if (_Floor > .5) o.w.xz += normalize(away + 1e-4) * (smoothstep(1.1, .25, length(away)) * .22 * _Walker.w * a.color.a);
                if (_Floor > 2.5)
                {
                    // The near lawn (Land/ForestLawn) sinks into the ground towards its rim, every clump at its own distance.
                    float last = _LawnEdge.x + frac(sin(dot(foot.xz, float2(12.9898, 78.233))) * 43758.5453) * _LawnEdge.y;
                    o.w = lerp(foot, o.w, smoothstep(last, last - _LawnEdge.z, distance(foot.xz, _WorldSpaceCameraPos.xz)));
                }
            }
            else if (_BowAlong.w > 0.)
            {
                // The tip most, the handle not at all.
                float u = saturate((dot(o.w - _BowFrom.xyz, _BowAlong.xyz) - BOW_START) / _BowAlong.w);
                o.w += _BowBy.xyz * (u * u) - _BowAlong.xyz * (_BowBy.w * u * u * u);
            }
            o.cs = TransformWorldToHClip(o.w);
            if (_Hand > .5)
            {
                // Drawn into the nearest hundredth of the depth: in order among themselves, in front of every wall.
                #if UNITY_REVERSED_Z
                o.cs.z = o.cs.w - (o.cs.w - o.cs.z) * .01;
                #else
                o.cs.z = -o.cs.w + (o.cs.z + o.cs.w) * .01;
                #endif
            }
            o.uv = a.uv;
            // The project draws in gamma space; the file's colours are linear.
            o.color = float4(pow(max(a.color.rgb, 0.), 1. / 2.2), a.color.a);
            return o;
        }

        V Vert(A a)
        {
            V o = Place(a);
            if (_Hand < .5) o.haze = HazeAt(o.w);
            if (_Floor > .5) o.ground = GroundColor(o.w.xz);
            // On foot the floor is painted over the bare ground (GroundPaint): a tuft takes that colour too.
            if (_Floor > .5 && _Floor < 1.5 && _LookFloor.x > 0.)
                o.ground = lerp(o.ground, FloorCover(o.ground, o.w.xz),
                    _LookFloor.x * (_HasSea > .5 ? smoothstep(-6., -11., Shore(o.w.xz)) : 1.));
            if (_Floor > .5) o.ground = GrassTurned(o.ground, TransformObjectToWorld(float3(0, 0, 0)));
            return o;
        }

        // Winter's grass: pale straw and blue-grey in the snow's own tones, the tips dusted. up: 0 foot to 1 tip.
        float3 WinterGrass(float3 summer, float3 w, float up)
        {
            float winter = SeasonAt(w.xz).y;
            if (winter <= 0.) return summer;
            float3 snow = SeasonSnowColour(w, float3(0., 1., 0.)) * lerp(float3(1., 1., 1.), float3(.52, .62, .92), ShadeAt(w.xz).r);
            float3 straw = snow * lerp(float3(.90, .84, .72), float3(.76, .82, .93), smoothstep(.35, .65, ns(w.xz * 1.7 + 4.)));
            float3 c = lerp(snow * float3(.94, .95, .99), straw, smoothstep(.05, .5, up));
            c = lerp(c, snow, smoothstep(.62, .92, up + (ns(w.xz * 11.) - .5) * .5));
#ifdef WILDBRUSH_PC
            c = lerp(c, snow, .75 * smoothstep(7., 20., distance(w, _WorldSpaceCameraPos))); // no needles far off
#endif
            return lerp(summer, c, winter);
        }

        // The models' leaves through the year. As modelled, birch and larch are golden: that is their autumn.
        // In winter they stand bare, one clump falling after the other; the evergreens keep their needles under snow.
        // On the far picture the trunk is there too, and is no leaf.
        float LeafShare(float3 c) { return _Unlit > .5 ? smoothstep(.05, .14, c.g - c.b) : 1.; }

        float Stays(float2 uv, float3 ground, float leaf)
        {
            float winter = SeasonAt(ground.xy).y;
            return ns(uv * 40. + ground.z * 31.) + .02 - winter * leaf * 1.02;
        }

        float3 TreeSeason(float3 c, float2 uv, float3 ground, float leaf)
        {
            float3 s = SeasonAt(ground.xy);
            float light = SeasonTone(c);
            float3 green = lerp(float3(.30, .46, .26), float3(.62, .74, .32), smoothstep(.15, .6, light)) * (.30 + light * 1.25);
            float3 fresh = lerp(float3(.42, .60, .36), float3(.78, .86, .42), smoothstep(.15, .6, light)) * (.34 + light * 1.25);
            float3 turned = lerp(lerp(green, fresh, s.z), SeasonAutumnLeaf(ground.z, light * 1.1), saturate(s.x + s.y));
            float over = SAMPLE_TEXTURE2D_LOD(_Picture, sampler_Picture, uv + float2(0., .006), 0).a * SAMPLE_TEXTURE2D_LOD(_Picture, sampler_Picture, uv + float2(0., .014), 0).a;
            float3 pine = _Unlit > .5 ? SeasonPine(c, uv, over, ground.z, float3(ground.x, 0., ground.y), 0.) : c;
            return _Tree > 1.5 ? pine : lerp(c, turned, leaf);
        }

        // Alpha of the leaf picture, held up in the small mips so that a far crown stays as dense as a near one.
        float LeafAlpha(float2 uv, out float3 tint)
        {
            float4 t = SAMPLE_TEXTURE2D(_Picture, sampler_Picture, uv);
            tint = t.rgb;
            float2 px = uv * _Picture_TexelSize.zw;
            float mip = max(0., .5 * log2(max(max(dot(ddx(px), ddx(px)), dot(ddy(px), ddy(px))), 1e-8)));
            // The import keeps the coverage in the mips; this makes up for what filtering still takes.
            return t.a * (1. + mip * .1);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Blend [_Src] [_Dst]
            ZWrite [_Write]
            AlphaToMask Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ WILDBRUSH_PHONE WILDBRUSH_PC

            float4 Frag(V i) : SV_Target
            {
                float3 c = i.color.rgb;
                float3 tint;
                float leaf = LeafAlpha(i.uv, tint);
                if (_Kind > .5 && _Kind < 1.5)
                {
                    clip(leaf - .5);
                    c *= tint;
                    if (_Tree > .5)
                    {
                        float share = LeafShare(c);
                        if (_Tree < 1.5) clip(Stays(i.uv, i.ground, share));
                        c = TreeSeason(c, i.uv, i.ground, share);
                    }
                }
                if (_Floor > 2.5)
                {
                    // The near lawn: the ground's colour at the foot, at most 1.35 times lighter at the tips, a patch
                    // here and there a little yellower or bluer, olive on the wet bank.
                    float2 at = WindowUv(i.w.xz);
                    float wet = SAMPLE_TEXTURE2D_LOD(_ShadeMap, sampler_ShadeMap, at, 0).a * InWindow(at), hue = ns(i.w.xz * .8);
                    float3 g = i.ground;
                    g = lerp(g, g * float3(1.25, 1.05, .55), wet * .7);
                    float3 tip = g * 1.35 * (1. + float3(.09, .04, -.12) * smoothstep(.68, .85, hue) + float3(-.08, 0., .10) * smoothstep(.32, .15, hue));
                    float3 blade = WinterGrass(lerp(g, tip, smoothstep(.1, 1., i.color.a * 2.)), i.w, i.color.a * 2.);
#if defined(WILDBRUSH_PC) && defined(WB_GRASS_MOTION)
                    if (_GrassMotion > .5)
                    {
                        float up = saturate(i.color.a * 2.);
                        float3 fine = GrassTone(g, i.w.xz, up);
                        // Dry seed heads, pale against the mass.
                        if (i.uv.x > .5) fine = lerp(fine, g * float3(3.0, 2.5, 1.4) + float3(.05, .03, 0.), smoothstep(.72, .8, up));
                        blade = WinterGrass(fine, i.w, up);
                    }
#endif
                    return float4(FoggedBy(Foreground(blade, i.w), i.w, i.haze), 1);
                }
                if (_Floor > .5 && _Floor < 1.5)
                {
                    // The ground's own colour at the foot; only the upper half is lighter, warm on the sun's side. Lit as the ground is.
                    float3 g = i.ground;
                    float sunny = (.5 + .5 * dot(normalize(i.n), _LightDir.xyz)) * (1. - .8 * _Night);
                    float3 top = g * (1.05 + .4 * dot(c, float3(.3, .5, .2))) + float3(.06, .04, .01) * sunny * smoothstep(.5, 1., i.color.a);
                    float3 tuft = lerp(g, top, smoothstep(.35, .95, i.color.a));
#if defined(WILDBRUSH_PC) && defined(WB_GRASS_MOTION)
                    if (_GrassMotion > .5) tuft = GrassTone(g, i.w.xz, i.color.a);
#endif
                    tuft = WinterGrass(tuft, i.w, i.color.a);
                    return float4(FoggedBy(Foreground(tuft, i.w), i.w, i.haze), 1);
                }
                if (_Unlit > .5) return float4(FoggedBy(Foreground(c, i.w), i.w, i.haze), 1);
                #ifdef WILDBRUSH_PC
                if (_PcDream > .5 && _Kind > 1.5 && _Kind < 2.5)
                {
                    // Indoors a bulb or flame is only as bright as the room's lamps burn.
                    float4 at = _RoomCount > .5 ? RoomAt(i.w) : 0;
                    float3 burns = c * float3(1.02, .88, .66) * lerp(1., lerp(.5, 1.5, at.y), at.x * _Night);
                    return float4(lerp(burns, FromScreen(HEX(26, 30, 66), i.w), at.x * _Night * (1. - smoothstep(0., .15, at.y))), 1);
                }
#endif
                if (_Kind > 1.5 && _Kind < 2.5) return float4(HazedBy(c * 1.35, i.w, i.haze), 1);
                float3 n = normalize(i.n), view = normalize(_WorldSpaceCameraPos - i.w);
                if (dot(n, view) < 0) n = -n;
                if (_Tree > 1.5 && _Tree < 2.5 && _Kind > .5)
                {
                    // Snow on what looks up, in lumps.
                    float snow = SeasonAt(i.ground.xy).y * smoothstep(.42, .72, n.y * .62 + ns(i.w.xz * 2.6 + i.w.y * 1.7) * .62);
                    c = lerp(c, float3(.84, .87, .95), snow);
                }
                float3 sun = _LightDir.xyz;
                float3 L = lerp(float3(.17, .21, .40), float3(.50, .60, .80), n.y * .5 + .5)
                           + float3(1., .62, .38) * smoothstep(-.05, .6, dot(n, sun)) * .9 * (1. - .8 * _Night);
                // The warm edge of the low sun, which draws every outline.
                float rim = pow(1. - saturate(dot(n, view)), 3.) * saturate(n.y * .5 + .6);
                L += float3(1., .60, .36) * rim * .55 * (1. - .7 * _Night) * (_Kind > .5 && _Kind < 1.5 ? .4 : 1.);
                // What the player holds is lit from their own side too: a map against the evening sun can still be read.
                if (_Hand > .5) L = lerp(L, lerp(float3(1., .93, .84), float3(.42, .47, .62), _Night), .5);
                // Soft shade where crowns and roofs are overhead.
                L *= 1. - .35 * ShadeAt(i.w.xz).r * smoothstep(2.5, 0., i.w.y);
                // In a room: the daylight of its windows and the warm fill of its lamps, not the forest's light.
                // The player's own hands are lit by the room the eye is in.
                float4 room = 0;
                if (_RoomCount > .5) room = RoomAt(_Hand < .5 ? i.w : _WorldSpaceCameraPos);
#ifdef WILDBRUSH_PC
                // Seen from outdoors the outer walls are outdoors, though the room's box takes in the doorway.
                if (_PcDream > .5 && _Hand < .5 && _CabinSky.y > .5 && room.x > 0. && RoomAt(_WorldSpaceCameraPos).x < .5 && CabinOuter(i.w)) room.x = 0.;
#endif
#ifdef WILDBRUSH_PC
                // Snow on the roof of the house; it lies out of doors, though the room's box reaches up to it.
                if (_Hand < .5 && _Kind < .5 && _CabinTurn.z > .5 && SeasonAny())
                {
                    float snow = RoofSnow(i.w, n.y);
                    c = lerp(c, float3(.84, .87, .95), snow * SeasonAt(i.w.xz).y);
                    room.x *= 1. - snow;
                }
#endif
                // Fill and lamps are one light there, so that no wall burns out.
                float3 lamps = SpotGlow(i.w, n);
                float3 within = RoomLight(room, n) + lamps;
                L = lerp(L, SoftLight(within), room.x);
                // Winter out of doors: red-brown bark a little colder, so that no trunk glows in the snow; what is
                // green and looks up (moss, grass on a rock, a cave's brow) lies under frost. Crowns have their own.
                if (_Hand < .5 && _Kind < .5 && SeasonAny())
                {
                    float cold = SeasonAt(i.w.xz).y * (1. - room.x);
                    float bark = smoothstep(1.25, 1.6, c.r / max(c.g, .01)) * smoothstep(.62, .45, c.r);
                    c = lerp(c, SeasonTone(c) * float3(.86, .92, 1.12), cold * bark * .45);
                    float moss = smoothstep(1.12, 1.35, c.g / max(max(c.r, c.b), .01)) * smoothstep(.15, .55, n.y);
                    c = lerp(c, float3(.62, .70, .84) * (.55 + SeasonTone(c)), cold * moss * .8);
                }
                float3 done = c * L;
                float ours = 0.;
#ifdef WILDBRUSH_PC
                // Near the cabin by night its lamps are drawn below, not by the world's firelight (pink on blue).
                if (_PcDream > .5 && _Hand < .5 && _CabinSky.y > .5 && distance(i.w.xz, _CabinAt.xz) < 9.) ours = _Night * (1. - room.x);
                // Classic: no wall burns out under its lamps (ClassicPc.cs).
                done = lerp(done, NoBurn(0, done), room.x);
#endif
                if (_Hand < .5) done = WetOver(done, i.w, n);
                // In the dark front an edge keeps its light, so shapes stay readable: warm from the low sun,
                // pale from the moon, which also lies on what looks up at it.
                // Lamps and fires light the thing's own colour, however dark the hour has made it.
                if (_Hand < .5) done = WithFire(Fronted(done, i.w), Firelight(c, i.w, n) * (1. - room.x) * (1. - ours), i.w) + c * (rim * 2. * _LookRim.rgb + (rim * 2. + saturate(n.y) * .6) * _LookMoon.rgb) * (1. - room.x);
                else done = done * lerp(float3(.88, .90, .97), float3(1, 1, 1), room.x) + c * SoftLight(lamps) * (1. - room.x);
                // Ferns and flowers of the floor rise out of the ground's own colour and keep theirs above the foot.
                if (_Floor > 1.5) done = lerp(Foreground(i.ground, i.w), done, smoothstep(0., .45, i.color.a));
                done = _Hand < .5 ? FoggedBy(done, i.w, i.haze) : lerp(Lit(done), done, room.x);
#ifdef WILDBRUSH_PC
                // Dreamy's own light in a room.
                if (_PcDream > .5 && room.x > 0.) done = lerp(done, PcRoomColour(c, i.w, n, view), room.x);
                // The lit windows' faint warmth on the deck by night. (The lamps' own light: PcAir.shader.)
                if (ours > 0.)
                {
                    float3 q = CabinLocal(i.w);
                    float deck = smoothstep(4.9, 3.0, q.z) * smoothstep(2.9, 3.05, q.z) * smoothstep(4.2, 3.2, abs(q.x))
                               * step(q.y, .75) * _CabinSky.z;
                    done += float3(.16, .08, .0) * deck * ours;
                }
#endif
                // Under a hill the day goes out by how far in the point lies; lamps stay (Cave.hlsl).
                done = _Hand < .5 ? Caved(done, c, n, lamps, i.w) : CavedHand(done, c, n, lamps);
                if (_Kind > 2.5)
                {
                    // Glass: from outside in the evening and at night the lamps of the room glow through it.
                    // The glass of a room that Play.Lamps knows glows by that room's lamps; any other by the hour alone.
                    // From inside a room every pane is clear.
                    float lit = lerp(_WindowWarm, _RoomGlow * room.y, room.w) * (1. - (_RoomCount > .5 ? RoomAt(_WorldSpaceCameraPos).x : 0.));
                    float warm = saturate(lit * exp(-distance(_WorldSpaceCameraPos, i.w) * .012));
                    #ifdef WILDBRUSH_PC
                    // Dreamy: from inside by night the pane is pale with the moon; from outside a deep amber glow.
                    float inside = _RoomCount > .5 ? RoomAt(_WorldSpaceCameraPos).x : 0.;
                    if (_PcDream > .5 && inside > .5)
                    {
                        // From inside: blue-cyan with the moon, brighter up high; by day and evening a pale mist
                        // over the view, so the land outside never burns.
                        float up = saturate((i.w.y - _CabinAt.y - .6) / 2.4);
                        float3 sky = lerp(HEX(30, 70, 134), HEX(21, 47, 120), up);
                        // The far shore by night as soft shapes: a ridge of mountains and the trees before it,
                        // and a few stars over them.
                        float3 far = -view;
                        float high = far.y, round_ = atan2(far.x, far.z);
                        float ridge = .025 + .11 * ns(float2(round_ * 4.5, 3.)) + .03 * ns(float2(round_ * 13., 9.));
                        float wood = .004 + .03 * ns(float2(round_ * 17., 5.)) + .022 * ns(float2(round_ * 75., 1.));
                        sky = lerp(sky, HEX(23, 52, 112), smoothstep(ridge + .008, ridge - .008, high) * smoothstep(-.09, -.02, high));
                        sky = lerp(sky, HEX(16, 36, 88), smoothstep(wood + .006, wood - .006, high) * smoothstep(-.06, -.01, high));
                        float2 cell = float2(round_, high) * 70.;
                        float star = step(.985, frac(sin(dot(floor(cell), float2(12.9898, 78.233))) * 43758.5453))
                                   * smoothstep(.28, .08, length(frac(cell) - .5)) * step(ridge + .04, high);
                        sky = lerp(sky, HEX(120, 148, 206), star);
                        float3 moon = FromScreen(Halo(sky, i.w), i.w);
                        float3 mist = FromScreen(lerp(HEX(146, 190, 192), HEX(224, 164, 138), _CabinSky.x), i.w);
                        return float4(lerp(mist, moon, _Night), saturate(lerp(.52 - .14 * up + .2 * rim, .84, _Night)));
                    }
                    // From outside: pale blue with the moon; warm gold where something burns, the room showing through.
                    float3 outer = lerp(done, float3(.42, .66, .92), _Night);
                    float alpha = saturate(.22 + .3 * rim + .45 * _Night);
                    if (_PcDream > .5) return float4(lerp(outer, float3(.98, .64, .22), warm), lerp(alpha, .56 + .2 * rim, warm));
#endif
                    return float4(lerp(lerp(done, Air(reflect(-view, n)), .5 * (1. - .8 * warm)), float3(1., .66, .32), warm), saturate(.22 + .5 * rim + .3 * warm));
                }
                return float4(done, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite [_Write]
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Depth
            #pragma multi_compile_instancing

            float4 Depth(V i) : SV_Target
            {
                float3 tint;
                if (_Kind > .5 && _Kind < 1.5)
                {
                    clip(LeafAlpha(i.uv, tint) - .5);
                    if (_Tree > .5 && _Tree < 1.5) clip(Stays(i.uv, i.ground, LeafShare(i.color.rgb * tint)));
                }
                clip(2.5 - _Kind);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #include "Pc.hlsl"

            V Cast(A a)
            {
                V o = Place(a);
                o.cs = PcCast(o.w, o.n);
                // The player's own hands and the glass throw nothing.
                if (_Hand > .5 || _Kind > 2.5) o.cs = 0;
                return o;
            }

            float4 Depth(V i) : SV_Target
            {
                float3 tint;
                if (_Kind > .5 && _Kind < 1.5)
                {
                    clip(LeafAlpha(i.uv, tint) - .4);
                    if (_Tree > .5 && _Tree < 1.5) clip(Stays(i.uv, i.ground, LeafShare(i.color.rgb * tint)));
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
