using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The caves of the map: one at every Cave place, with a hole in the land to walk in by. Inside, daylight
    /// goes softly over the first ten metres into a cool dimness that is never black (Cave.hlsl); the glows shine by
    /// themselves, and the lantern lights the rock round the walker warm, to about nine metres.
    /// Crystals and iron for the pick, glowing caps, one find, a place to sit, still water and falling drops.
    /// The rules are in CavePlan, CaveBuilding and CaveRules; this is what one sees and does.
    /// </summary>
    public sealed partial class Caves : Part, ICaves
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("caves", 25, () => new Caves());

        private static readonly string[] Looks = { "CaveSmall", "CaveWater", "CaveDeep" };
        private const float Near = 160f, Girth = .23f;
        private const int Drops = 8;

        private sealed class Spot
        {
            public string Kind, Item, Model, Words;
            public Vector3 At;
            public float Yaw;
            public int Key;
            /// <summary>Do: what E starts. Stroke: every time the hand or pick meets it. Done: once, when the deed is over.</summary>
            public Action Do, Stroke, Done;
        }

        private sealed class Cave
        {
            public int Index;
            public CaveBuilding Building;
            public readonly List<Spot> Spots = new List<Spot>();
            public Vector3[] GlowAt;
            public Color[] GlowColour;
            public float[] GlowReach;
            /// <summary>Where it is hollow, slice by slice (<see cref="CavePlan.Hollow"/>): only there the day goes out.</summary>
            public readonly Vector4[] Hollow = new Vector4[CavePlan.Slices];
            public bool Greeted, Warned, Sat;
        }

        private struct Drop
        {
            public Vector3 At;
            public float Top, Age, Fall;
            public bool Live, Ring, Heard;
            public Color Colour;
        }

        private readonly List<Cave> caves = new List<Cave>();
        private readonly CaveVeins veins = new CaveVeins();
        private readonly Drop[] drops = new Drop[Drops];
        private readonly Vector3[] dropAt = new Vector3[Drops * 8];
        private readonly Vector2[] dropUv = new Vector2[Drops * 8];
        private readonly Vector4[] dropOffset = new Vector4[Drops * 8];
        private readonly Color[] dropColour = new Color[Drops * 8];
        private readonly Vector4[] holeBoxes = new Vector4[CaveHole.Most], holeTurns = new Vector4[CaveHole.Most];
        private readonly List<Cave> byFar = new List<Cave>();
        private Instances things = new Instances();
        private Explorer walker;
        private Cave near;
        private Mesh glows, rings;
        private Material glow;
        private float lantern, more, ask, nextDrop = 2f;
        private bool anyDrop;
        private Vector3 from;

        public bool Inside { get; private set; }
        public float Depth { get; private set; }

        private static readonly int HoleBoxes = Shader.PropertyToID("_HoleBoxes"), HoleTurns = Shader.PropertyToID("_HoleTurns"),
            HoleCount = Shader.PropertyToID("_HoleCount"), CaveAt = Shader.PropertyToID("_CaveAt"),
            CaveTurn = Shader.PropertyToID("_CaveTurn"), CaveBox = Shader.PropertyToID("_CaveBox"), CaveHollow = Shader.PropertyToID("_CaveHollow"),
            CaveDay = Shader.PropertyToID("_CaveDay");
        /// <summary>From how far the dark in a mouth is drawn.</summary>
        private const float LitWithin = 180f;
        /// <summary>A landing drop is heard where it lands, quietly.</summary>
        private const float DropLoud = .16f;
        private static readonly Color Still = new Color(.3f, .85f, .8f), Pale = new Color(1f, .95f, .82f);
        private static readonly Color Warm = new Color(1f, .78f, .5f), Cool = new Color(.6f, .76f, .95f);

        public override void Read(BinaryReader from) => veins.Read(from);

        public override void Write(BinaryWriter to)
        {
            if (veins.Any) veins.Write(to, Play.State.Day);
        }

        public override void Begin()
        {
            int index = 0;
            foreach (MapPlace place in Spots.Of(Play.World, PlaceType.Cave)) Place(place, index++);
            Shader found = Resources.Load<Shader>("CaveGlow");
            if (found != null) glow = new Material(found);
            glows = new Mesh { name = "CaveGlows" };
            rings = new Mesh { name = "CaveDrops" };
            RingMesh();
            Refill();
            Join(Play.Walker);
            // Whoever wakes up in the rock of a hole stands before the threshold.
            foreach (Cave cave in caves)
                if (cave.Building.Covers(walker.Position) && cave.Building.Blocked(walker.Position, Girth, false))
                {
                    Vector3 before = cave.Building.Out(new Vector3(0f, 0f, cave.Building.Plan.HoleZ1 + 2f));
                    before.y = Play.World.Height(before.x, before.z);
                    walker.Put(before, cave.Building.Yaw + 180f, 0f, false);
                }
            Nearest();
        }

        private void Place(in MapPlace place, int index)
        {
            string name = Looks[Mathf.Clamp(place.Look, 0, Looks.Length - 1)];
            float sin = Mathf.Sin(place.Yaw * Mathf.Deg2Rad), cos = Mathf.Cos(place.Yaw * Mathf.Deg2Rad);
            // The threshold meets the land: its height across the way in.
            float y = 0f;
            for (int i = -1; i <= 1; i++) y += Play.World.Height(place.X + i * cos, place.Z - i * sin) / 3f;
            var at = new Vector3(place.X, y, place.Z);
            Play.Props.Add(Models.Get(name + "Mouth"), at, place.Yaw, 1f, 400f);
            CavePlan plan = CavePlan.Of(Plan.Load("Plan" + name));
            if (plan == null)
            {
                Debug.LogWarning($"caves: no plan for {name} yet, its mouth stands closed");
                return;
            }
            for (int i = 1; i <= 9; i++)
            {
                if (i > 1 && Resources.Load<GameObject>("Models/" + name + "Inside" + i) == null) break;
                Play.Props.Add(Models.Get(name + "Inside" + i), at, place.Yaw, 1f, 140f);
            }
            if (plan.HasWater) Play.Props.Add(Models.Get(name + "Water"), at, place.Yaw, 1f, 140f);
            WorldData world = Play.World;
            var cave = new Cave { Index = index, Building = new CaveBuilding(plan, at, place.Yaw, world.Height) };
            for (int i = 0; i < CavePlan.Slices; i++)
            {
                plan.Hollow(i, out float left, out float right, out float over);
                cave.Hollow[i] = new Vector4(left, right, over);
            }
            int count = plan.Glows.Count;
            cave.GlowAt = new Vector3[count];
            cave.GlowColour = new Color[count];
            cave.GlowReach = new float[count];
            for (int i = 0; i < count; i++)
            {
                CaveGlow g = plan.Glows[i];
                cave.GlowAt[i] = cave.Building.Out(g.At);
                cave.GlowColour[i] = new Color(g.R, g.G, g.B);
                cave.GlowReach[i] = Mathf.Max(1f, g.Radius);
            }
            for (int i = 0; i < plan.Spots.Count; i++)
            {
                PlanPlace p = plan.Spots[i];
                var spot = new Spot { Kind = p.Kind, At = cave.Building.Out(p.At), Yaw = p.Yaw + place.Yaw, Key = CaveVeins.Key(index, i) };
                switch (p.Kind)
                {
                    case "crystal": Vein(spot, "crystal", "CaveCrystal", "mine crystal"); break;
                    case "iron": Vein(spot, "iron", "CaveIron", "mine iron"); break;
                    case "glow":
                        spot.Item = "mush_glow";
                        spot.Model = "CaveMushroomGlow";
                        spot.Words = "pick glow cap";
                        spot.Stroke = () => Taken(spot);
                        spot.Do = () => Hand("pickup", spot);
                        break;
                    case "find":
                        spot.Model = "Blueprint";
                        spot.Words = "look closer";
                        spot.Done = () => Found(spot);
                        spot.Do = () => Hand("pickup", spot);
                        break;
                    case "rest":
                        spot.Words = "sit a while";
                        spot.Do = () => Rest(cave, spot);
                        break;
                    default: continue;
                }
                cave.Spots.Add(spot);
            }
            caves.Add(cave);
        }

        private void Vein(Spot spot, string item, string model, string words)
        {
            spot.Item = item;
            spot.Model = model;
            spot.Words = words;
            // Every stroke of the pick strikes a spark; the piece comes loose with the last.
            spot.Stroke = () => Flash(spot.At + Vector3.up * .3f, item == "iron" ? Warm : Cool);
            spot.Done = () => Taken(spot);
            spot.Do = () =>
            {
                // The hands take the pick out by themselves, if there is one.
                if (Held != "pick" && Play.Me.Bag.Count("pick") <= 0) Play.Say("This needs a pick");
                else Hand("mine", spot);
            };
        }

        private string Held => Play.Get<IHands>()?.Held ?? Play.Me.Held;

        /// <summary>The hands do it; without the hands part it simply happens.</summary>
        private void Hand(string deed, Spot spot)
        {
            IHands hands = Play.Get<IHands>();
            if (hands != null) hands.Do(deed, spot.At, spot.Stroke, spot.Done);
            else
            {
                spot.Stroke?.Invoke();
                spot.Done?.Invoke();
            }
        }

        private bool There(Spot spot) =>
            spot.Kind == "rest" || (spot.Kind == "find" ? !veins.Taken(spot.Key) : veins.There(spot.Key, Play.State.Day));

        /// <summary>The pick or the hand met it: into the bag, and the place is bare until it grows back.</summary>
        private void Taken(Spot spot)
        {
            if (!There(spot)) return;
            // A full bag says so by itself, and it stays.
            if (Play.Gather(spot.Item, CaveVeins.Gives(spot.Kind), spot.At) == 0) return;
            veins.Mine(spot.Key, Play.State.Day);
            Flash(spot.At + Vector3.up * .25f, spot.Kind == "iron" ? Warm : Cool);
            Refill();
        }

        private void Found(Spot spot)
        {
            if (veins.Taken(spot.Key)) return;
            veins.Take(spot.Key);
            Play.Tell("found", "Cave", 1f, spot.At);
            Flash(spot.At + Vector3.up * .2f, Warm);
            Refill();
            Blueprint plan = Blueprints.Next(Play.State, PlaceType.Cave);
            if (plan != null)
            {
                Play.State.Known.Add(plan.Id);
                if (!Play.Open("letter", plan.Id)) Play.Say("A plan somebody left here: " + plan.Name);
                return;
            }
            IPlants plants = Play.Get<IPlants>();
            if (plants != null) plants.Drop("letter", 1, spot.At);
            else Play.Gain("letter", 1, spot.At);
        }

        private void Rest(Cave cave, Spot spot)
        {
            Play.Walker.SitAt(spot.At + Vector3.up * 1.05f, spot.Yaw, 3f, false);
            if (cave.Sat) return;
            cave.Sat = true;
            Play.Say("So quiet. Only the drops.", 4f);
        }

        /// <summary>The walker of now knows the caves (the host may make a new one).</summary>
        private void Join(Explorer now)
        {
            walker = now;
            if (now == null) return;
            foreach (Cave cave in caves) now.Add(cave.Building);
        }

        /// <summary>What stands in the caves today, and the lights that go with it.</summary>
        private void Refill()
        {
            things = new Instances();
            var at = new List<Vector3>();
            var uv = new List<Vector2>();
            var offset = new List<Vector4>();
            var colour = new List<Color>();
            var corners = new List<int>();
            foreach (Cave cave in caves)
            {
                for (int i = 0; i < cave.GlowAt.Length; i++)
                    Light(cave, cave.GlowAt[i], Mathf.Min(cave.GlowReach[i] * .3f, 1.5f), cave.GlowColour[i], .5f, at, uv, offset, colour, corners);
                // The day falling in: a soft patch on the floor behind the threshold and a faint shaft in the air.
                // Both go out with the day (CaveGlow: w = 2).
                float lies = cave.Building.Plan.FloorNear(0f, -4f, 3f);
                if (!float.IsNaN(lies))
                {
                    Color day = Pale;
                    day.a = .16f;
                    Quad(cave.Building.Out(new Vector3(0f, lies + .04f, -4f)), 3f, 1f, 2f, day, at, uv, offset, colour, corners);
                    day.a = .09f;
                    Quad(cave.Building.Out(new Vector3(0f, lies + 1.3f, -2.5f)), 2.2f, 0f, 2f, day, at, uv, offset, colour, corners);
                }
                foreach (CaveDress one in cave.Building.Plan.Dress(cave.Index))
                    things.Add(Models.Get(one.Model), cave.Building.Out(one.At), cave.Building.Yaw + one.Yaw, one.Size, 90f);
                foreach (Spot spot in cave.Spots)
                {
                    if (spot.Model == null || !There(spot)) continue;
                    things.Add(Models.Get(spot.Model), spot.At, spot.Yaw, 1f, 90f);
                    if (spot.Kind == "glow") Light(cave, spot.At + Vector3.up * .15f, .5f, new Color(.35f, .95f, .8f), .5f, at, uv, offset, colour, corners);
                    else if (spot.Kind == "crystal") Light(cave, spot.At + Vector3.up * .3f, .55f, Cool, .38f, at, uv, offset, colour, corners);
                    else if (spot.Kind == "find") Light(cave, spot.At + Vector3.up * .15f, .4f, Warm, .3f, at, uv, offset, colour, corners);
                }
            }
            glows.Clear();
            glows.SetVertices(at);
            glows.SetUVs(0, uv);
            glows.SetUVs(1, offset);
            glows.SetColors(colour);
            glows.SetTriangles(corners, 0);
            glows.bounds = new Bounds(Vector3.zero, Vector3.one * 8000f);
        }

        /// <summary>A halo, and where it hangs over still water its light lying on it.</summary>
        private static void Light(Cave cave, Vector3 at, float size, Color colour, float strength,
            List<Vector3> ats, List<Vector2> uvs, List<Vector4> offsets, List<Color> colours, List<int> corners)
        {
            colour.a = strength;
            Quad(at, size, 0f, 0f, colour, ats, uvs, offsets, colours, corners);
            CavePlan plan = cave.Building.Plan;
            if (!plan.HasWater) return;
            Vector3 own = cave.Building.In(at);
            if (own.y < plan.WaterY || own.x < plan.WaterX0 - 2f || own.x > plan.WaterX1 + 2f || own.z < plan.WaterZ0 - 2f || own.z > plan.WaterZ1 + 2f) return;
            own.x = Mathf.Clamp(own.x, plan.WaterX0 + .3f, plan.WaterX1 - .3f);
            own.z = Mathf.Clamp(own.z, plan.WaterZ0 + .3f, plan.WaterZ1 - .3f);
            own.y = plan.WaterY + .02f;
            colour.a = strength * .45f;
            Quad(cave.Building.Out(own), size * 1.6f, 1f, 0f, colour, ats, uvs, offsets, colours, corners);
        }

        private static void Quad(Vector3 at, float size, float flat, float ring, Color colour,
            List<Vector3> ats, List<Vector2> uvs, List<Vector4> offsets, List<Color> colours, List<int> corners)
        {
            int first = ats.Count;
            for (int i = 0; i < 4; i++)
            {
                float x = i == 0 || i == 3 ? -1f : 1f, y = i < 2 ? -1f : 1f;
                ats.Add(at);
                uvs.Add(new Vector2(x * .5f + .5f, y * .5f + .5f));
                offsets.Add(new Vector4(x * size, y * size, flat, ring));
                colours.Add(colour);
            }
            corners.Add(first);
            corners.Add(first + 1);
            corners.Add(first + 2);
            corners.Add(first);
            corners.Add(first + 2);
            corners.Add(first + 3);
        }

        /// <summary>The drops' own mesh: for each a falling speck and a ring, written anew while any is live.</summary>
        private void RingMesh()
        {
            var corners = new int[Drops * 12];
            for (int q = 0; q < Drops * 2; q++)
            {
                int v = q * 4, c = q * 6;
                for (int i = 0; i < 4; i++) dropUv[v + i] = new Vector2(i == 0 || i == 3 ? 0f : 1f, i < 2 ? 0f : 1f);
                corners[c] = v;
                corners[c + 1] = v + 1;
                corners[c + 2] = v + 2;
                corners[c + 3] = v;
                corners[c + 4] = v + 2;
                corners[c + 5] = v + 3;
            }
            rings.SetVertices(dropAt);
            rings.SetUVs(0, dropUv);
            rings.SetUVs(1, dropOffset);
            rings.SetColors(dropColour);
            rings.SetTriangles(corners, 0);
            rings.bounds = new Bounds(Vector3.zero, Vector3.one * 8000f);
            rings.MarkDynamic();
        }

        /// <summary>A short soft light where something was taken.</summary>
        private void Flash(Vector3 at, Color colour)
        {
            for (int i = 0; i < Drops; i++)
            {
                if (drops[i].Live) continue;
                drops[i] = new Drop { At = at, Top = at.y, Fall = 0f, Age = 0f, Live = true, Ring = false, Colour = colour };
                return;
            }
        }

        private void Nearest()
        {
            if (walker == null) return;
            Vector3 feet = walker.Position;
            byFar.Clear();
            near = null;
            float best = Near * Near;
            foreach (Cave cave in caves)
            {
                float far = (cave.Building.At - feet).sqrMagnitude;
                if (far > 600f * 600f) continue;
                byFar.Add(cave);
                if (far >= best) continue;
                best = far;
                near = cave;
            }
            from = feet;
            if (byFar.Count > CaveHole.Most) byFar.Sort((a, b) => (a.Building.At - from).sqrMagnitude.CompareTo((b.Building.At - from).sqrMagnitude));
            int count = Mathf.Min(byFar.Count, CaveHole.Most);
            for (int i = 0; i < count; i++)
            {
                CaveHole hole = CaveHole.Of(byFar[i].Building);
                holeBoxes[i] = new Vector4(hole.X, hole.Z, hole.HalfX, hole.HalfZ);
                holeTurns[i] = new Vector4(hole.Cos, hole.Sin, 0f, 0f);
            }
            Shader.SetGlobalVectorArray(HoleBoxes, holeBoxes);
            Shader.SetGlobalVectorArray(HoleTurns, holeTurns);
            Shader.SetGlobalFloat(HoleCount, count);
            more = Play.Kind("night");
        }

        public override void Tick(float step)
        {
            if (Play.Walker != walker) Join(Play.Walker);
            if (walker == null) return;
            if ((ask -= step) <= 0f)
            {
                ask = .2f;
                Nearest();
            }
            lantern = Mathf.MoveTowards(lantern, Held == "lantern" ? 1f : 0f, step * 1.6f);
            Vector3 feet = walker.Position;
            float deep = near != null ? near.Building.Depth(feet) : 0f;
            bool holds = near != null && near.Building.Holds(feet);
            // Softly, also when one is set down somewhere else all at once.
            Depth = Mathf.MoveTowards(Depth, deep, step * 1.5f);
            if (!Inside && holds && deep > .06f) Enter(true);
            else if (Inside && (!holds || deep < .01f)) Enter(false);
            Dim();
            if (near == null) return;
            // A phone does nothing for a cave far off: nothing of its inside can be seen from there.
            if (PhoneLook.On && !Inside && !anyDrop && (near.Building.At - feet).sqrMagnitude > PhoneDetail.CaveWithin * PhoneDetail.CaveWithin) return;
            things.Draw(Play.Camera);
            if (glow != null && OnDemandRendering.willCurrentFrameRender) Graphics.DrawMesh(glows, Matrix4x4.identity, glow, 0, Play.Camera);
            if (Depth <= 0f && !anyDrop) return;

            if (lantern > .01f && Depth > 0f)
            {
                Transform eye = Play.Camera.transform;
                // The hall of the lake is thrice as wide as any other: there the light carries further over the water.
                float hall = near.Building.Plan.HasWater ? CaveLight.OverWater : 1f;
                Play.Lamps.Shine(eye.position + eye.forward * .5f - eye.up * .35f, Warm, CaveLight.LanternThrow * hall * (1f + more), CaveLight.LanternStrength * lantern * Depth, true);
            }
            for (int i = 0; i < near.GlowAt.Length; i++)
                if ((near.GlowAt[i] - feet).sqrMagnitude < 40f * 40f)
                    Play.Lamps.Shine(near.GlowAt[i], near.GlowColour[i], near.GlowReach[i], .9f);
            // Still water glows a little by itself and lights the rock round it, up to the walls of its hall.
            CavePlan plan = near.Building.Plan;
            if (plan.HasWater)
            {
                float wide = Mathf.Max(plan.WaterX1 - plan.WaterX0, plan.WaterZ1 - plan.WaterZ0);
                Vector3 over = near.Building.Out(new Vector3((plan.WaterX0 + plan.WaterX1) * .5f, plan.WaterY + .8f, (plan.WaterZ0 + plan.WaterZ1) * .5f));
                if ((over - feet).sqrMagnitude < 40f * 40f) Play.Lamps.Shine(over, Still, Mathf.Clamp(wide * .5f + 6f, 5f, 20f), .8f);
            }
            if (Inside && Depth > .6f && lantern < .5f && !near.Warned)
            {
                near.Warned = true;
                Play.Say("Too dark to see far. A lantern would help.", 3.5f);
            }
            Drip(step, feet);
        }

        private void Enter(bool into)
        {
            Inside = into;
            Play.Tell(into ? "entered" : "left", "cave", 1f, near != null ? near.Building.At : walker.Position);
            if (!into || near == null || near.Greeted) return;
            near.Greeted = true;
            Play.Say("Cool air, and the smell of wet stone", 3f);
        }

        /// <summary>Drops fall from the rock into the water and ring there; on dry floor they only tick.</summary>
        private void Drip(float step, Vector3 feet)
        {
            CaveBuilding cave = near.Building;
            CavePlan plan = cave.Plan;
            if (Inside && (nextDrop -= step) <= 0f)
            {
                nextDrop = .7f + (float)Play.Random.NextDouble() * 2.2f;
                Vector3 own = cave.In(feet);
                bool water = plan.HasWater;
                float x = water ? Mathf.Lerp(plan.WaterX0, plan.WaterX1, (float)Play.Random.NextDouble()) : own.x + ((float)Play.Random.NextDouble() - .5f) * 10f;
                float z = water ? Mathf.Lerp(plan.WaterZ0, plan.WaterZ1, (float)Play.Random.NextDouble()) : own.z + ((float)Play.Random.NextDouble() - .5f) * 10f;
                float floor = plan.FloorAt(x, z), over = plan.CeilingAt(x, z);
                bool wet = water && (float.IsNaN(floor) || floor < plan.WaterY);
                if ((wet || !float.IsNaN(floor)) && !float.IsNaN(over) && (x - own.x) * (x - own.x) + (z - own.z) * (z - own.z) < 20f * 20f)
                    for (int i = 0; i < Drops; i++)
                    {
                        if (drops[i].Live) continue;
                        Vector3 lands = cave.Out(new Vector3(x, wet ? plan.WaterY + .02f : floor + .02f, z));
                        float height = Mathf.Max(.3f, cave.At.y + over - lands.y);
                        drops[i] = new Drop { At = lands, Top = lands.y + height, Fall = Mathf.Sqrt(height / 4.9f), Age = 0f, Live = true, Ring = wet, Colour = Cool };
                        break;
                    }
            }
            anyDrop = false;
            for (int i = 0; i < Drops; i++)
            {
                int speck = i * 8, ring = speck + 4;
                float speckSize = 0f, ringSize = 0f, speckLight = 0f, ringLight = 0f;
                Vector3 falling = drops[i].At;
                if (drops[i].Live)
                {
                    drops[i].Age += step;
                    float age = drops[i].Age, fall = drops[i].Fall, after = age - fall;
                    float lasts = drops[i].Ring ? 1.8f : .5f;
                    if (after < 0f)
                    {
                        // Faster and faster, as water falls.
                        float t = age / fall;
                        falling.y = Mathf.Lerp(drops[i].Top, drops[i].At.y, t * t);
                        speckSize = .035f;
                        speckLight = .55f * Mathf.Min(1f, age * 6f);
                    }
                    else if (after < lasts)
                    {
                        if (!drops[i].Heard)
                        {
                            drops[i].Heard = true;
                            Sounds.Cue("drop", drops[i].At, DropLoud);
                        }
                        float t = after / lasts;
                        if (drops[i].Ring)
                        {
                            ringSize = .1f + .8f * Mathf.Sqrt(t);
                            ringLight = .5f * (1f - t) * (1f - t);
                        }
                        else
                        {
                            speckSize = .12f + .5f * t;
                            speckLight = .45f * (1f - t) * (1f - t);
                        }
                    }
                    else drops[i].Live = false;
                    anyDrop |= drops[i].Live;
                }
                Color colour = drops[i].Colour;
                for (int c = 0; c < 4; c++)
                {
                    float x = c == 0 || c == 3 ? -1f : 1f, y = c < 2 ? -1f : 1f;
                    dropAt[speck + c] = falling;
                    dropOffset[speck + c] = new Vector4(x * speckSize, y * speckSize * (ringSize > 0f || speckSize > .1f ? 1f : 2.2f), 0f, 0f);
                    dropColour[speck + c] = new Color(colour.r, colour.g, colour.b, speckLight);
                    dropAt[ring + c] = drops[i].At;
                    dropOffset[ring + c] = new Vector4(x * ringSize, y * ringSize, 1f, 1f);
                    dropColour[ring + c] = new Color(colour.r, colour.g, colour.b, ringLight);
                }
            }
            rings.SetVertices(dropAt);
            rings.SetUVs(1, dropOffset);
            rings.SetColors(dropColour);
            if (glow != null && OnDemandRendering.willCurrentFrameRender) Graphics.DrawMesh(rings, Matrix4x4.identity, glow, 0, Play.Camera);
        }

        /// <summary>
        /// Says where the nearest cave's rock is and how deep the eye stands: Cave.hlsl takes the day from each point
        /// under the hill by that. The hour's light, sky and mist stay as they are, so the wood is day in the mouth.
        /// </summary>
        /// <summary>For staged pictures: over how many metres the day goes out, when not the usual.</summary>
        private float? fall;

        internal void StageDark(float metres) => fall = metres;

        private void Dim()
        {
            Play.Lamps.Under = Off ? 0f : CaveLight.Shade(Depth);
            // Only near one: from further off its mouth is a few points, and every model would pay for it.
            if (near == null || Off || walker == null || (near.Building.At - walker.Position).sqrMagnitude > LitWithin * LitWithin)
            {
                Shader.SetGlobalVector(CaveAt, Vector4.zero);
                return;
            }
            CaveBuilding cave = near.Building;
            float turn = cave.Yaw * Mathf.Deg2Rad;
            cave.Plan.Box(out float middle, out float half, out float ends, out float top);
            Shader.SetGlobalVector(CaveAt, new Vector4(cave.At.x, cave.At.y, cave.At.z, 1f));
            Shader.SetGlobalVector(CaveTurn, new Vector4(Mathf.Cos(turn), Mathf.Sin(turn), fall ?? CaveLight.Fall, CaveLight.Shade(Depth)));
            Shader.SetGlobalVector(CaveBox, new Vector4(middle, half, ends, top));
            Shader.SetGlobalVectorArray(CaveHollow, near.Hollow);
            Shader.SetGlobalFloat(CaveDay, 1f - Atmosphere.Night);
        }

        public override bool Offers(out Offer offer)
        {
            offer = default;
            if (near == null || walker == null || (near.Building.At - walker.Position).sqrMagnitude > 90f * 90f) return false;
            Spot best = null;
            float nearest = float.PositiveInfinity;
            foreach (Spot spot in near.Spots)
            {
                if ((spot.At - walker.Position).sqrMagnitude > 16f || !There(spot)) continue;
                float far = Play.Aim(spot.At + Vector3.up * (spot.Kind == "rest" ? .4f : .2f));
                if (far >= nearest) continue;
                nearest = far;
                best = spot;
            }
            if (best == null) return false;
            offer = new Offer { At = best.At + Vector3.up * .25f, Words = best.Words, Do = best.Do, Far = nearest };
            return true;
        }

        public override void Heard(in Happening what)
        {
            // Over night things grow back.
            if (what.What == "morning") Refill();
        }

        public override void End()
        {
            Shader.SetGlobalVector(CaveAt, Vector4.zero);
            Shader.SetGlobalFloat(HoleCount, 0f);
            if (glows != null) UnityEngine.Object.Destroy(glows);
            if (rings != null) UnityEngine.Object.Destroy(rings);
            if (glow != null) UnityEngine.Object.Destroy(glow);
        }
    }
}
