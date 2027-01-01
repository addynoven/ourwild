using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The few real lights all parts share: say every frame which lamps there are, and the nearest four are lit.
    /// Lamps come and go softly and flicker when they are fire. The game's own shaders take the nearest eight
    /// (Scenery/Resources/Light.hlsl): ground, grass, trunks and tents are lit warm, and a fire glows in the fog.
    /// </summary>
    public sealed class Lamps
    {
        private const int Most = 4;
        private struct Wish
        {
            public Vector3 At;
            public Color Colour;
            public float Reach, Strength, Far;
            public bool Fire;
        }

        private readonly List<Wish> wishes = new List<Wish>();
        private readonly Light[] lights = new Light[Most];
        private readonly Vector4[] spots = new Vector4[Painted], colours = new Vector4[Painted];
        private const int Painted = 8;
        private readonly Transform root;

        internal Lamps(Transform root) => this.root = root;

        /// <summary>
        /// How far in the dark under a hill the walker is, 0 to 1 (Caves). In there a lamp is as strong as in the
        /// evening whatever the hour outside: by day it would be the small thing it is in the sun.
        /// </summary>
        public float Under { get; set; }

        /// <summary>The hour the lamps go by: that of the sky, or under a hill always the same evening.</summary>
        public static float Hour(float outside, float under) => Mathf.Lerp(outside, .55f, Mathf.Clamp01(under));

        /// <summary>A lamp here in this frame. <paramref name="reach"/> in metres; <paramref name="fire"/> flickers.</summary>
        public void Shine(Vector3 at, Color colour, float reach, float strength = 1f, bool fire = false) =>
            wishes.Add(new Wish { At = at, Colour = colour, Reach = reach, Strength = strength, Fire = fire });

        private struct Lit
        {
            public Vector3 At, Half;
            public float Yaw, Warmth, Wanted;
            public bool Used;
        }

        private const int Rooms = 8;
        private readonly Lit[] rooms = new Lit[Rooms];
        private readonly Vector4[] roomAt = new Vector4[Rooms], roomSize = new Vector4[Rooms];

        /// <summary>
        /// A room with a roof in this frame: everything in it gets the daylight of its windows and, by
        /// <paramref name="warmth"/> (0 lamps and stove off, 1 all on), a warm fill light; its glass glows from outside.
        /// Give the inner box, to the faces of walls, floor and ceiling: <paramref name="centre"/>, <paramref name="size"/>
        /// (width, height, depth) and <paramref name="yaw"/> in degrees as the building is turned. Eight at most.
        /// Warmth glides by itself: say 1 the moment a lamp is switched on.
        /// </summary>
        public void Room(Vector3 centre, Vector3 size, float yaw, float warmth)
        {
            int free = -1;
            for (int i = 0; i < Rooms; i++)
            {
                if (rooms[i].Used && (rooms[i].At - centre).sqrMagnitude < .25f)
                {
                    free = i;
                    break;
                }
                if (!rooms[i].Used && free < 0) free = i;
            }
            if (free < 0) return;
            rooms[free].At = centre;
            rooms[free].Half = size * .5f;
            rooms[free].Yaw = yaw;
            rooms[free].Wanted = Mathf.Clamp01(warmth);
            rooms[free].Used = true;
            wished |= 1 << free;
        }

        /// <summary>
        /// The inner box over a plan's floors that have a roof, in the plan's own measures: from the lowest
        /// floor to 2.6 m over the highest. False when the plan has none.
        /// </summary>
        public static bool Box(Plan plan, out Vector3 centre, out Vector3 size)
        {
            centre = size = Vector3.zero;
            if (plan == null) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (PlanPiece f in plan.Floors)
            {
                // As PlanBuilding.Roofed has it: decks, steps, piers and paths lie in the open.
                string name = f.Name ?? "";
                if (name.Contains("deck") || name.Contains("step") || name.Contains("pier") || name.Contains("path")) continue;
                x0 = Mathf.Min(x0, f.X0);
                x1 = Mathf.Max(x1, f.X1);
                z0 = Mathf.Min(z0, f.Z0);
                z1 = Mathf.Max(z1, f.Z1);
                y0 = Mathf.Min(y0, f.Y1);
                y1 = Mathf.Max(y1, f.Y1 + 2.6f);
            }
            if (x1 <= x0 || z1 <= z0) return false;
            centre = new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f);
            size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            return true;
        }

        /// <summary>A whole plan of a building as one room: <c>Play.Lamps.Room(building, plan, lampsOn ? 1f : 0f)</c> each frame.</summary>
        public void Room(PlanBuilding building, Plan plan, float warmth)
        {
            if (building != null && Box(plan, out Vector3 centre, out Vector3 size)) Room(building.Out(centre), size, building.Yaw, warmth);
        }

        /// <summary>The same for a room that is not turned.</summary>
        public void Room(Bounds box, float warmth) => Room(box.center, box.size, 0f, warmth);

        private int wished;

        /// <summary>Rooms come and go softly too; one no part names any more is let go.</summary>
        private void PaintRooms(Vector3 eye)
        {
            int n = 0;
            for (int i = 0; i < Rooms; i++)
            {
                if (!rooms[i].Used) continue;
                bool named = (wished & 1 << i) != 0 && (rooms[i].At - eye).sqrMagnitude < 150f * 150f;
                rooms[i].Warmth = Mathf.MoveTowards(rooms[i].Warmth, named ? rooms[i].Wanted : 0f, Time.deltaTime * 1.2f);
                if (!named)
                {
                    rooms[i].Used = false;
                    rooms[i].Warmth = 0f;
                    continue;
                }
                roomAt[n] = new Vector4(rooms[i].At.x, rooms[i].At.y, rooms[i].At.z, rooms[i].Warmth);
                roomSize[n++] = new Vector4(rooms[i].Half.x, rooms[i].Half.y, rooms[i].Half.z, rooms[i].Yaw * Mathf.Deg2Rad);
            }
            wished = 0;
            Shader.SetGlobalVectorArray("_Rooms", roomAt);
            Shader.SetGlobalVectorArray("_RoomSizes", roomSize);
            Shader.SetGlobalFloat("_RoomCount", n);
            Shader.SetGlobalVector("_RoomsAll", Round(roomAt, roomSize, n));
        }

        /// <summary>
        /// One ball round them all, its radius squared: a pixel outside asks no room and no lamp. Rooms are given
        /// by their half sizes, lamps by their reach; walls are asked for up to 0.6 m outside a room.
        /// </summary>
        private static Vector4 Round(Vector4[] at, Vector4[] halves, int n)
        {
            if (n == 0) return new Vector4(0f, -10000f, 0f, .01f);
            Vector3 middle = Vector3.zero;
            for (int i = 0; i < n; i++) middle += (Vector3)at[i] / n;
            float far = 0f;
            for (int i = 0; i < n; i++)
                far = Mathf.Max(far, ((Vector3)at[i] - middle).magnitude + (halves != null ? ((Vector3)halves[i]).magnitude + .7f : at[i].w));
            return new Vector4(middle.x, middle.y, middle.z, far * far);
        }

        internal void Tick(Vector3 eye)
        {
            PaintRooms(eye);
            for (int i = 0; i < wishes.Count; i++)
            {
                Wish w = wishes[i];
                w.Far = (w.At - eye).magnitude - w.Reach;
                wishes[i] = w;
            }
            wishes.Sort(Nearer);
            Paint();
            for (int i = 0; i < Most; i++)
            {
                float fade = !PhoneLook.On && i < wishes.Count ? Look.Fade(wishes[i].Far) : 0f;
                bool on = fade > 0f;
                if (lights[i] == null)
                {
                    if (!on) continue;
                    var made = new GameObject("Lamp").AddComponent<Light>();
                    made.transform.SetParent(root, false);
                    made.type = LightType.Point;
                    made.shadows = LightShadows.None;
                    lights[i] = made;
                }
                lights[i].enabled = on;
                if (!on) continue;
                Wish w = wishes[i];
                float shake = w.Fire ? .86f + .14f * Mathf.PerlinNoise(Time.time * 7f, w.At.x + w.At.z) : 1f;
                lights[i].transform.position = w.At;
                lights[i].color = w.Colour;
                lights[i].range = w.Reach;
                lights[i].intensity = w.Strength * shake * fade;
            }
            wishes.Clear();
        }

        private static readonly System.Comparison<Wish> Nearer = (a, b) => a.Far.CompareTo(b.Far);

        /// <summary>The same lamps for the painted world. A fire reaches at least the look's metres and glows in the fog.</summary>
        private void Paint()
        {
            Look look = Atmosphere.Look;
            // By day a lamp is a small thing; from dusk on it carries the picture.
            float dark = Mathf.Lerp(.55f, 1f, Hour(Atmosphere.Night, Under)), lamp = Mathf.Lerp(look.Get("lamps.day"), look.Get("lamps.lamp"), Hour(Atmosphere.Dusk, Under));
            int n = 0;
            for (int i = 0; i < wishes.Count && n < Painted; i++)
            {
                Wish w = wishes[i];
                float fade = Look.Fade(w.Far);
                if (fade <= 0f) break;
                // A fire flickers softly: slow, and never by much.
                float shake = w.Fire ? .93f + .045f * Mathf.Sin(Time.time * 6.1f + w.At.x) + .025f * Mathf.Sin(Time.time * 13.7f + w.At.z) : 1f;
                float strength = w.Strength * (w.Fire ? look.Get("lamps.fire") * dark : lamp) * shake * fade;
                spots[n] = new Vector4(w.At.x, w.At.y, w.At.z, Mathf.Max(w.Reach, look.Get(w.Fire ? "fire.reach" : "lamps.reach")));
                colours[n++] = new Vector4(w.Colour.r * strength, w.Colour.g * strength, w.Colour.b * strength, w.Fire ? 1f : .2f);
            }
            Shader.SetGlobalVectorArray("_SpotLights", spots);
            Shader.SetGlobalVectorArray("_SpotColours", colours);
            Shader.SetGlobalFloat("_SpotCount", n);
            Shader.SetGlobalVector("_SpotsAll", Round(spots, null, n));
        }
    }
}
