#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Adventure.Play.Wild;
using Wildbrush.Core;
using Wildbrush.Explore;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The scenes of <c>tools/maker.sh</c>, each set up straight in a begun adventure: where the walker stands,
    /// where the eye is and what it looks at, and what the picture is of. Nobody plays. Which scene goes with which
    /// season and hour is in tools/maker_scenes.json; a stage here only reads its one word.
    /// </summary>
    public sealed partial class SceneStage : IDisposable
    {
        public const string Hearth = "hearth", CaveMouth = "cave-mouth", CaveInside = "cave-inside",
            Animal = "animal", Forage = "forage", Woods = "woods", Ruin = "ruin", Chop = "chop", Fishing = "fishing",
            Lake = "lake", Pier = "pier", Camp = "camp", Tower = "tower", Lighthouse = "lighthouse", Room = "room";

        public Vector3 Eye { get; private set; }
        public Vector3 At { get; private set; }
        public float Fov { get; private set; } = 55f;
        /// <summary>Middle and half size in metres of what the picture is of; 0 size: of the whole view.</summary>
        public Vector3 Subject { get; private set; }
        public float SubjectSize { get; private set; }
        /// <summary>Is this point of the picture the main thing? Null when the picture is of the whole view.</summary>
        public Func<Vector3, bool> Belongs { get; private set; }
        /// <summary>What goes with the main thing and so blocks nothing, near as it may be.</summary>
        public Func<Vector3, bool> Own { get; private set; }
        /// <summary>The main thing is drawn on <see cref="Alone"/> too, so that how much of it is seen can be counted.</summary>
        public bool Solo { get; private set; }
        public const int Alone = 31;

        private readonly AdventurePlay play;
        private readonly System.Random dice;
        private readonly List<GameObject> made = new List<GameObject>();
        private BeastView beast;
        private Beast shown;
        private FriendsPerson person;
        private Transform tool;
        private Bounds toolBox;
        private FishingLine line;
        private Vector3? cut, bobber;
        private Sitter? seat;
        private Action every;
        private Vector3 stands;
        private float faces, struck;
        private string holds, does;
        private bool posed;

        public SceneStage(AdventurePlay play, int seed)
        {
            this.play = play;
            dice = new System.Random(unchecked(seed * 486187739));
        }

        /// <summary>The first number from this one on whose adventure has this kind of land.</summary>
        public static int SeedFor(int seed, string land)
        {
            if (!Enum.TryParse(land, true, out LandKind wanted)) return seed;
            while (BigMaker.LandOf(AdventureMaker.Fold(seed)) != wanted) seed++;
            return seed;
        }

        private WorldData World => play.World;
        private float Floor(float x, float z) => Mathf.Max(World.Height(x, z), WorldData.WaterLevel);
        private Vector3 Ground(float x, float z, float up = 0f) => new Vector3(x, Floor(x, z) + up, z);
        private static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        private float Roll(float from, float to) => from + (to - from) * (float)dice.NextDouble();

        public IEnumerator Set(string stage, string arg)
        {
            WalkerBody body = play.Root.GetComponentInChildren<WalkerBody>(true);
            if (body != null) body.gameObject.SetActive(false);
            play.Get<IHands>()?.Hold(null);
            switch (stage)
            {
                case Hearth: StageHearth(); break;
                case CaveMouth: StageCave(arg, false); break;
                case CaveInside: StageCave(arg, true); break;
                case Animal: StageAnimal(arg); break;
                case Forage: StageForage(arg); break;
                case Woods: StageWoods(); break;
                case Ruin: StageRuin(arg); break;
                case Chop: StageChop(); break;
                case Fishing: StageFishing(); break;
                case Lake: StageLake(); break;
                case Pier: StagePier(); break;
                case Camp: StageCamp(); break;
                case Tower: StageTower(); break;
                case Lighthouse: StageLighthouse(); break;
                case Room: StageRoom(arg); break;
                case Sunward: StageSunward(arg); break;
                case Drive: StageDrive(arg); break;
                default:
                    if (!StagePc(stage, arg)) throw new InvalidOperationException("no stage called " + stage);
                    break;
            }
            if (stage != Hearth && stage != CaveInside && stage != Room) Tidy(stage);
            yield break;
        }

        /// <summary>Every frame until the picture is taken.</summary>
        public void Tick()
        {
            if (person != null) Pose();
            every?.Invoke();
            if (beast == null) return;
            shown.Far = Vector3.Distance(Eye, shown.At);
            beast.Tick(shown, Time.deltaTime, Atmosphere.Night);
        }

        public void Dispose()
        {
            beast?.Hide();
            beast?.Dispose();
            beast = null;
            person?.Destroy();
            person = null;
            line?.End();
            line = null;
            ForestView.Cleared = null;
            ForestView.Staged = null;
            GatherView.Cleared = null;
            foreach (GameObject one in made)
                if (one != null) UnityEngine.Object.Destroy(one);
            made.Clear();
        }

        /// <summary>A step on and a little round, for who watches whether the picture stays calm on the way.</summary>
        public void Stroll(float seconds)
        {
            Vector3 way = At - Eye;
            way = Quaternion.Euler(0f, Mathf.Cos(seconds * .9f) * 18f * Time.deltaTime, 0f) * way;
            var on = new Vector3(way.x, 0f, way.z).normalized * (1.4f * Time.deltaTime);
            Vector3 eye = Eye + on;
            eye.y = Floor(eye.x, eye.z) + 1.9f;
            Look(eye, eye + way);
        }

        /// <summary>The eye here, and the walker under it, so that land, light and sound are of this place.</summary>
        private void Look(Vector3 eye, Vector3 at, Vector3? feet = null, bool flying = false)
        {
            Eye = eye;
            At = at;
            Vector3 to = at - eye;
            play.Walker.Put(feet ?? Ground(eye.x, eye.z), Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, flying);
        }

        /// <summary>
        /// Nothing small of the floor between the eye and the main thing, and no dead wood lying about near: it
        /// comes up at the eye's corner or runs through a trunk.
        /// </summary>
        private void Tidy(string stage)
        {
            var from = new Vector2(Eye.x, Eye.z);
            var to = SubjectSize > 0f ? new Vector2(Subject.x, Subject.z) : from;
            float wide = stage == Camp ? 2.5f : Mathf.Clamp(SubjectSize, .6f, 1.2f);
            ForestView.Cleared = (x, z, model) =>
            {
                var at = new Vector2(x, z);
                bool lies = model.StartsWith("Branches", StringComparison.Ordinal) || model == "RootArch" || model == "Stump";
                if (lies && (at - from).sqrMagnitude < 14f * 14f) return true;
                bool high = model.StartsWith("Bush", StringComparison.Ordinal) || model.StartsWith("Fern", StringComparison.Ordinal) || model.StartsWith("Flower", StringComparison.Ordinal);
                if (stage == Sunward && high && (at - from).sqrMagnitude < 9f * 9f) return true;
                return SubjectSize > 0f && AdRules.Off(at, from, to) < wide;
            };
            GatherView.Cleared = at => (new Vector2(at.x, at.z) - from).sqrMagnitude < 16f * 16f;
            play.Land?.Touch(Area.Around(Eye.x, Eye.z, 30f));
            play.Get<Gathering>()?.Filmed?.Redraw();
        }

        private MapPlace Home()
        {
            if (Spots.First(World, PlaceType.Cabin, out MapPlace home) || Spots.First(World, PlaceType.Start, out home)) return home;
            throw new InvalidOperationException("no cabin on this map");
        }

        private void Of(Vector3 middle, float size, Func<Vector3, bool> belongs = null, Func<Vector3, bool> own = null)
        {
            Subject = middle;
            SubjectSize = size;
            Belongs = belongs ?? (p => (p - middle).sqrMagnitude < size * size);
            Own = own ?? Belongs;
        }

        /// <summary>What stands on a place: within this far of its middle, and this high over the ground.</summary>
        private Func<Vector3, bool> Standing(Vector3 middle, float reach, float lift) => p =>
            new Vector2(p.x - middle.x, p.z - middle.z).sqrMagnitude < reach * reach && p.y > Floor(p.x, p.z) + lift;

        /// <summary>A camp somebody left, with its tent, would be in the picture.</summary>
        private bool Tent(Vector3 eye, Vector3 at)
        {
            var way = new Vector2(at.x - eye.x, at.z - eye.z).normalized;
            foreach (MapPlace camp in Spots.Of(World, PlaceType.Camp))
            {
                var to = new Vector2(camp.X - eye.x, camp.Z - eye.z);
                if (to.magnitude < 8f || to.magnitude < 90f && Vector2.Dot(to.normalized, way) > .6f) return true;
            }
            return false;
        }

        /// <summary>A rock or another big thing stands in the view behind: it would be cut by the edge.</summary>
        private bool Rocks(Boulders boulders, Vector3 eye, Vector3 spot)
        {
            Vector3 way = spot - eye;
            way.y = 0f;
            way.Normalize();
            foreach (float turn in new[] { -42f, -31f, -20f, -10f, 0f, 10f, 20f, 31f, 42f })
                for (float far = 1f; far < 16f; far += 1f)
                {
                    Vector3 at = eye + Quaternion.Euler(0f, turn, 0f) * way * far;
                    if (boulders.Covers(at.x, at.z, .4f)) return true;
                }
            foreach (Thing thing in World.Things)
            {
                var to = new Vector2(thing.X - eye.x, thing.Z - eye.z);
                if (thing.Kind != ThingKind.Pier && to.magnitude < 30f && Vector2.Dot(to.normalized, new Vector2(way.x, way.z)) > .8f) return true;
            }
            return false;
        }

        private List<Vector2> Trunks(Vector3 at, float reach)
        {
            var plants = new List<Plant>();
            Scatter.Trees(World, at.x - reach, at.z - reach, reach * 2f, plants);
            var found = new List<Vector2>();
            foreach (Plant tree in plants) found.Add(new Vector2(tree.X, tree.Z));
            return found;
        }

        /// <summary>
        /// A dry, fairly level spot with nothing between the eye and it, <paramref name="far"/> metres off, and no
        /// rock behind: of the first that fit, the one with the most water behind it. <paramref name="eye"/> is where
        /// to look from.
        /// </summary>
        private Vector3 Open(float far, float high, out Vector3 eye)
        {
            MapPlace home = Home();
            var boulders = new Boulders(World);
            float start = Roll(0f, 360f);
            Vector3 best = default;
            eye = default;
            int most = -1, fit = 0;
            for (int i = 0; i < 500 && fit < 60; i++)
            {
                Vector3 spot = Ground(home.X, home.Z) + Way(start + i * 47f) * (20f + i * .6f);
                if (World.Height(spot.x, spot.z) < WorldData.WaterLevel + .25f) continue;
                spot = Ground(spot.x, spot.z);
                List<Vector2> trunks = Trunks(spot, far + 12f);
                for (int k = 0; k < 8; k++)
                {
                    Vector3 way = Way(start + k * 45f), from = spot - way * far;
                    if (World.Height(from.x, from.z) < WorldData.WaterLevel + .1f) continue;
                    from = Ground(from.x, from.z, high);
                    if (Mathf.Abs(from.y - high - spot.y) > far * .2f) continue;
                    // Some way past the spot too: nothing may stand right behind it.
                    if (!AdRules.Sees(from, spot + way * 6f, trunks, 1.1f) || Tent(from, spot) || Rocks(boulders, from, spot)) continue;
                    int water = 0;
                    for (float past = 8f; past <= 56f; past += 6f)
                        if (World.Height(spot.x + way.x * past, spot.z + way.z * past) < WorldData.WaterLevel) water++;
                    fit++;
                    if (water <= most) continue;
                    most = water;
                    best = spot;
                    eye = from;
                }
            }
            if (most < 0) throw new InvalidOperationException("no open spot near home");
            return best;
        }

        /// <summary>A place on a lake's rim, and the way from it to the water.</summary>
        private Vector3 Shore(out Vector3 out_)
        {
            var lakes = new List<MapPlace>(Spots.Of(World, PlaceType.Lake));
            float start = Roll(0f, 360f);
            foreach (MapPlace lake in lakes)
                for (int k = 0; k < 24; k++)
                {
                    Vector3 way = Way(start + k * 15f);
                    for (float far = 3f; far < 120f; far += .75f)
                    {
                        float x = lake.X + way.x * far, z = lake.Z + way.z * far;
                        if (World.Height(x, z) < WorldData.WaterLevel + .12f) continue;
                        var at = new Vector3(x, World.Height(x, z), z);
                        Vector3 back = at + way * 6f;
                        if (!AdRules.Sees(back, at - way * 8f, Trunks(at, 20f), .9f) || Tent(back, at)) break;
                        out_ = -way;
                        return at;
                    }
                }
            throw new InvalidOperationException("no open lake shore on this map");
        }

        private void Flowers(Vector3 spot, Vector3 way)
        {
            string name = World.Season == Season.Spring ? "FlowerBlue" : World.Season == Season.Summer ? "FlowerWhite"
                : World.Season == Season.Autumn ? "MushroomFly" : null;
            Model model = name == null ? null : Models.Get(name);
            if (model == null) return;
            Vector3 side = Vector3.Cross(Vector3.up, way);
            for (int i = 0; i < 14; i++) Grow(model, spot + side * Roll(-2.2f, 2.2f) + way * Roll(1.5f, 4.5f), Roll(.7f, 1f));
        }

        private void Grow(Model model, Vector3 at, float scale)
        {
            if (World.Height(at.x, at.z) < WorldData.WaterLevel) return;
            at.y = World.Height(at.x, at.z);
            GameObject one = Models.Spawn(model, play.Root, true);
            one.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Roll(0f, 360f), 0f) * one.transform.rotation);
            one.transform.localScale *= scale;
            made.Add(one);
        }

        private void StageHearth()
        {
            var cabin = play.Get<CabinHome>() ?? throw new InvalidOperationException("no cabin");
            if (!cabin.StageHearth(out Vector3 fire)) throw new InvalidOperationException("no stove or fire in the cabin");
            Vector3 middle = cabin.Out(new Vector3(0f, 0f, 0f));
            Vector3 into = new Vector3(middle.x - fire.x, 0f, middle.z - fire.z).normalized;
            Vector3 eye = fire + into * 2f + Quaternion.Euler(0f, 90f, 0f) * into * Roll(-.35f, .35f);
            eye.y = fire.y + .55f;
            Look(eye, fire + Vector3.up * .15f, eye - Vector3.up * Explorer.EyeHeight, true);
            Of(fire, .55f);
            Fov = 52f;
        }

        private void StageCave(string look, bool inside)
        {
            var caves = play.Get<Caves>() ?? throw new InvalidOperationException("no caves");
            CaveBuilding cave = caves.StageCave(look) ?? throw new InvalidOperationException("no cave on this map");
            if (!inside)
            {
                Vector3 mouth = cave.Out(new Vector3(0f, 1.3f, 0f));
                float first = Roll(-2.5f, 2.5f);
                foreach (float side in new[] { first, -first, 5f, -5f })
                foreach (float back in new[] { 7f, 5f, 10f })
                {
                    Vector3 stand = cave.Out(new Vector3(side, 0f, cave.Plan.HoleZ1 + back));
                    stand = Ground(stand.x, stand.z, 1.7f);
                    if (Tent(stand, mouth)) continue;
                    Look(stand, mouth);
                    Of(mouth, 2.2f);
                    caves.StageDark(1.6f);
                    Vector3 deep = cave.Out(new Vector3(0f, 1f, -4.5f));
                    every = () => play.Lamps.Shine(deep, new Color(.45f, .6f, .85f), 4f, .45f);
                    Fov = 55f;
                    return;
                }
                throw new InvalidOperationException("a camp stands in view of the cave");
            }
            // Before something that glows, from a few steps off on the side of the mouth.
            var glows = new List<PlanPlace>();
            foreach (string kind in new[] { "crystal", "glow", "iron" })
            {
                foreach (PlanPlace spot in cave.Plan.Spots)
                    if (spot.Kind == kind) glows.Add(spot);
                if (glows.Count > 0) break;
            }
            if (glows.Count == 0) throw new InvalidOperationException("nothing glows in this cave");
            PlanPlace seen = glows[dice.Next(glows.Count)];
            foreach (float back in new[] { 3.2f, 2.4f, 1.6f })
            {
                Vector3 from;
                try { from = Middle(cave.Plan, seen.At.z + back); }
                catch (InvalidOperationException) { continue; }
                Vector3 feet = cave.Out(from), thing = cave.Out(seen.At) + Vector3.up * .35f;
                play.Get<IHands>()?.Hold("lantern");
                Look(feet + Vector3.up * 1.35f, thing, feet);
                Of(thing, .8f);
                Fov = 62f;
                return;
            }
            throw new InvalidOperationException("no floor before the crystals");
        }

        /// <summary>The middle of the widest floor in the row of the grid at this depth, in the cave's own metres.</summary>
        private static Vector3 Middle(CavePlan plan, float z)
        {
            for (int step = 0; step < 40; step++)
            {
                float at = z + (step % 2 == 0 ? 1f : -1f) * (step / 2) * plan.Step;
                float best = 0f, middle = 0f, began = float.NaN;
                for (float x = plan.X0; x <= plan.X0 + plan.Nx * plan.Step; x += plan.Step)
                {
                    bool floor = !float.IsNaN(plan.FloorAt(x, at));
                    if (floor && float.IsNaN(began)) began = x;
                    if (floor || float.IsNaN(began)) continue;
                    if (x - began > best)
                    {
                        best = x - began;
                        middle = (began + x - plan.Step) * .5f;
                    }
                    began = float.NaN;
                }
                if (best > 0f && !float.IsNaN(plan.FloorAt(middle, at))) return new Vector3(middle, plan.FloorAt(middle, at), at);
            }
            throw new InvalidOperationException("no floor in the cave");
        }

        private void StageAnimal(string name)
        {
            bool stag = name == "Stag";
            if (!Enum.TryParse(stag ? "Deer" : name, out Species species)) throw new InvalidOperationException("no animal called " + name);
            bool large = species == Species.Bear || species == Species.Deer;
            float far = species == Species.Bear ? 5.5f : species == Species.Deer ? 4f : species == Species.Fox ? 2.1f : species == Species.Owl ? 1.5f : 1.25f;
            float high = large ? 1f : species == Species.Fox ? .5f : .32f;
            Vector3 spot, eye;
            if (species == Species.Duck)
            {
                Vector3 rim = Shore(out Vector3 out_);
                spot = rim + out_ * 2.2f;
                spot.y = WorldData.WaterLevel;
                eye = rim - out_ * .4f;
                eye.y = Floor(eye.x, eye.z) + .55f;
            }
            else spot = Open(far, high, out eye);
            Nature nature = Nature.Of(species);
            Model model = Models.Get(stag && Models.Get("Stag") != null ? "Stag" : nature.Model) ?? throw new InvalidOperationException("no model of " + name);
            Vector3 way = new Vector3(spot.x - eye.x, 0f, spot.z - eye.z).normalized;
            if (species != Species.Duck) Flowers(spot, way);
            if (species == Species.Owl)
            {
                Model stump = Models.Get("Stump") ?? throw new InvalidOperationException("no stump");
                Grow(stump, spot, 1f);
                spot.y += stump.Bounds.max.y;
                eye.y = spot.y + .25f;
            }
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + (dice.Next(2) == 0 ? 1f : -1f) * Roll(100f, 135f);
            Mood mood = species == Species.Deer && dice.Next(2) == 0 ? Mood.Graze : Mood.Idle;
            shown = new Beast { Species = species, Nature = nature, Stag = stag, At = spot, Yaw = yaw, Mood = mood, Seed = (float)dice.NextDouble() };
            shown.Heading = yaw;
            beast = new BeastView(model, play.Root, play.Kit);
            beast.Begin(shown);
            beast.OnLayer(Alone);
            Solo = true;
            float tall = model.Bounds.size.y;
            Vector3 middle = spot + Vector3.up * tall * .5f;
            float size = Mathf.Max(model.Bounds.size.x, tall, model.Bounds.size.z) * .6f;
            Of(middle, size, p => (p - middle).sqrMagnitude < size * size && p.y > spot.y + .03f);
            Look(eye, middle);
            Fov = 40f;
        }

        private void StageForage(string name)
        {
            Model model = Models.Get(name) ?? throw new InvalidOperationException("no model " + name);
            // Before a lake where the map has one: far shore and sky behind the small thing.
            Vector3 spot = default, way = default;
            bool found = false;
            if (Spots.First(World, PlaceType.Lake, out MapPlace lake))
                for (int k = 0; k < 24 && !found; k++)
                {
                    Vector3 out_ = Way(k * 15f + Roll(0f, 15f));
                    for (float far = 4f; far < 90f; far += 1.5f)
                    {
                        float x = lake.X + out_.x * far, z = lake.Z + out_.z * far;
                        if (World.Height(x, z) < WorldData.WaterLevel + .25f) continue;
                        Vector3 here = new Vector3(x, World.Height(x, z), z) + out_ * 1.5f;
                        here = Ground(here.x, here.z);
                        if (!AdRules.Sees(here + out_ * 1.5f, new Vector3(lake.X, here.y, lake.Z), Trunks(here, 20f), .8f)) break;
                        spot = here;
                        way = -out_;
                        found = true;
                        break;
                    }
                }
            if (!found)
            {
                spot = Open(6f, 1f, out Vector3 eye);
                way = new Vector3(spot.x - eye.x, 0f, spot.z - eye.z).normalized;
            }
            float tall = Mathf.Max(.12f, model.Bounds.size.y);
            float near = Mathf.Clamp(tall * 3.2f, .65f, 1.6f);
            Vector3 side = Vector3.Cross(Vector3.up, way);
            // One in front, a few more round and behind it.
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = spot + (i == 0 ? Vector3.zero : side * Roll(-.6f, .6f) + way * Roll(.05f, 1.1f));
                at.y = World.Height(at.x, at.z);
                GameObject one = Models.Spawn(model, play.Root, true);
                one.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Roll(0f, 360f), 0f) * one.transform.rotation);
                if (i > 0) one.transform.localScale *= Roll(.75f, 1.05f);
                made.Add(one);
                foreach (Transform part in one.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = Alone;
            }
            Solo = true;
            Vector3 foot = new Vector3(spot.x, World.Height(spot.x, spot.z), spot.z);
            Vector3 bloom = foot + Vector3.up * tall * .55f;
            float round = Mathf.Max(tall, model.Bounds.size.x) * .7f;
            // All of the group goes with it, and blocks nothing.
            Of(bloom, round, null, p => (p - foot).sqrMagnitude < 1.7f * 1.7f);
            Vector3 from = foot - way * near;
            from.y = Mathf.Max(World.Height(from.x, from.z) + .2f, foot.y + tall + near * .28f);
            // Looking a little over it, so that it sits low in the picture and the land shows.
            Look(from, Subject + Vector3.up * near * .2f, Ground(from.x - way.x * .4f, from.z - way.z * .4f));
            Fov = 48f;
        }

        private void StageWoods()
        {
            MapPlace home = Home();
            Vector3 best = default, ahead = default;
            int most = -1;
            float start = Roll(0f, 360f);
            for (int i = 0; i < 160; i++)
            {
                Vector3 eye = Ground(home.X, home.Z) + Way(start + i * 47f) * (60f + i * 1.5f);
                if (World.Height(eye.x, eye.z) < WorldData.WaterLevel + .3f) continue;
                eye = Ground(eye.x, eye.z, 1.6f);
                List<Vector2> trunks = Trunks(eye, 32f);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 way = Way(start + k * 60f);
                    // A way in: nothing on it for the first metres.
                    if (!AdRules.Sees(eye, eye + way * 9f, trunks, 1.6f) || Tent(eye, eye + way * 9f)) continue;
                    int seen = 0;
                    foreach (Vector2 trunk in trunks)
                    {
                        var to = new Vector2(trunk.x - eye.x, trunk.y - eye.z);
                        if (Vector2.Dot(to.normalized, new Vector2(way.x, way.z)) > .8f) seen++;
                    }
                    if (seen <= most) continue;
                    most = seen;
                    best = eye;
                    ahead = way;
                }
            }
            if (most < 6) throw new InvalidOperationException("no deep woods on this map");
            Vector3 at = best + ahead * 10f;
            at.y = Floor(at.x, at.z) + 1.9f;
            Look(best, at);
            Fov = 58f;
        }

        private void StageRuin(string look)
        {
            foreach (MapPlace place in Spots.Of(World, PlaceType.Ruin))
            {
                if (look.Length > 0 && place.Look.ToString() != look) continue;
                Vector3 middle = Ground(place.X, place.Z, 1.8f);
                List<Vector2> trunks = Trunks(middle, 30f);
                foreach (float far in new[] { 13f, 17f, 11f })
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 from = middle + Way(place.Yaw + k * 45f) * far;
                        if (World.Height(from.x, from.z) < WorldData.WaterLevel + .2f) continue;
                        from = Ground(from.x, from.z, 2f);
                        // Up to the ruin's own edge: its walls are not trunks.
                        if (!AdRules.Sees(from, Vector3.Lerp(from, middle, .65f), trunks, 1.5f) || Tent(from, middle)) continue;
                        Look(from, middle);
                        Of(middle, 4f, Standing(middle, 8f, .5f));
                        Fov = 55f;
                        return;
                    }
            }
            throw new InvalidOperationException("no such ruin in the open on this map");
        }

        private void Person(Vector3 at, float yaw, string held, string deed, float moment)
        {
            person = FriendsPerson.Make(dice.Next(4), 1, false, play.Root, play.Kit);
            person.OnLayer(Alone);
            Solo = true;
            stands = at;
            faces = yaw;
            holds = held;
            does = deed;
            struck = moment;
            posed = false;
            if (held.Length == 0) return;
            Model model = Models.Get(Items.Of(held).Model) ?? throw new InvalidOperationException("no model of " + held);
            toolBox = model.Bounds;
            GameObject shown = Models.Spawn(model, play.Root, true);
            made.Add(shown);
            foreach (Transform part in shown.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = Alone;
            tool = shown.transform;
        }

        private Vector3 ToolEnd() => tool.TransformPoint(new Vector3(toolBox.center.x, toolBox.max.y, toolBox.center.z));

        private void Posed(string deed, float step)
        {
            person.Place(stands, faces, 0f, seat.HasValue ? TogetherFlags.Sitting : TogetherFlags.None, deed, holds, Eye, step, Floor);
            if (seat.HasValue) person.Seat(seat.Value, Eye);
            if (tool != null) person.Hold(tool, toolBox, holds);
        }

        /// <summary>
        /// Held at one moment of the deed: the deed begins and is stepped that far once. With something to cut, the
        /// moment is the one at which the blade is nearest it.
        /// </summary>
        private void Pose()
        {
            person.Show(true);
            if (!posed)
            {
                posed = true;
                // The weights of the movements come up whole.
                Posed(does, 1f);
                if (cut.HasValue && tool != null)
                {
                    float near = float.MaxValue;
                    for (float t = .05f; t < 2f; t += .05f)
                    {
                        Posed("", 0f);
                        Posed(does, 0f);
                        Posed(does, t);
                        float far = (ToolEnd() - cut.Value).sqrMagnitude;
                        if (far >= near) continue;
                        near = far;
                        struck = t;
                    }
                }
                Posed("", 0f);
                Posed(does, 0f);
                Posed(does, struck);
                if (bobber.HasValue && tool != null)
                {
                    line = new FishingLine(play.Root);
                    line.Show(true);
                    line.Draw(ToolEnd(), bobber.Value, .5f, 0f, WorldData.WaterLevel, Eye, 1f);
                }
            }
            else Posed(does, 0f);
            line?.Float(bobber.Value, Vector3.zero, Eye);
        }

        private Func<Vector3, bool> Body(Vector3 at) => p =>
            new Vector2(p.x - at.x, p.z - at.z).sqrMagnitude < 1.1f && p.y > at.y + .15f && p.y < at.y + 2.1f;

        private void StageChop()
        {
            MapPlace home = Home();
            var plants = new List<Plant>();
            Scatter.Trees(World, home.X - 150f, home.Z - 150f, 300f, plants);
            float start = Roll(0f, 360f);
            for (int i = dice.Next(Mathf.Max(1, plants.Count)), n = 0; n < plants.Count; i++, n++)
            {
                Plant tree = plants[i % plants.Count];
                if (tree.Height < 15f || new Vector2(tree.X - home.X, tree.Z - home.Z).magnitude < 20f || World.Height(tree.X, tree.Z) < WorldData.WaterLevel + .4f) continue;
                Vector3 foot = Ground(tree.X, tree.Z);
                List<Vector2> trunks = Trunks(foot, 12f);
                trunks.RemoveAll(p => Vector2.Distance(p, new Vector2(foot.x, foot.z)) < .5f);
                for (int k = 0; k < 8; k++)
                {
                    Vector3 to = Way(start + k * 45f), right = Vector3.Cross(Vector3.up, to);
                    // Beside the trunk as the eye sees it: both from the side.
                    Vector3 chopper = Ground(foot.x - right.x, foot.z - right.z), eye = foot + to * 4.2f - right * .5f;
                    eye = Ground(eye.x, eye.z, 1.35f);
                    Vector3 at = foot - right * .5f + Vector3.up;
                    if (Mathf.Abs(chopper.y - foot.y) > .4f || !AdRules.Sees(eye, chopper, trunks, 2f) || !AdRules.Sees(eye, foot, trunks, 1.6f) || Tent(eye, at)) continue;
                    Person(chopper, Mathf.Atan2(right.x, right.z) * Mathf.Rad2Deg, "axe", "chop", .45f);
                    cut = foot - right * .28f + Vector3.up * .95f;
                    Look(eye, at);
                    Of(at, 1.3f, Body(chopper), p => new Vector2(p.x - at.x, p.z - at.z).sqrMagnitude < 2f);
                    Fov = 48f;
                    return;
                }
            }
            throw new InvalidOperationException("no tree with room round it");
        }

        private void StageFishing()
        {
            Vector3 rim = Shore(out Vector3 out_);
            Vector3 right = Vector3.Cross(Vector3.up, out_);
            float side = dice.Next(2) == 0 ? 1f : -1f;
            Vector3 eye = rim + right * (3.8f * side) - out_ * 1.2f;
            eye.y = Floor(eye.x, eye.z) + 1.4f;
            Vector3 at = rim + out_ * 1f + Vector3.up * .9f;
            Person(rim, Mathf.Atan2(out_.x, out_.z) * Mathf.Rad2Deg, "rod", "reelrod", .5f);
            Vector3 far = rim + out_ * 5.5f;
            bobber = new Vector3(far.x, WorldData.WaterLevel + .02f, far.z);
            Look(eye, at);
            Of(rim + Vector3.up, 1.2f, Body(rim));
            Fov = 50f;
        }

        private void StageLake()
        {
            Vector3 rim = Shore(out Vector3 out_);
            Vector3 eye = rim - out_ * 2.5f;
            eye.y = Floor(eye.x, eye.z) + 1.6f;
            Flowers(rim - out_ * 3f, out_);
            Vector3 at = rim + out_ * 20f;
            at.y = WorldData.WaterLevel + .6f;
            Look(eye, at);
            Fov = 58f;
        }

        private void StagePier()
        {
            foreach (Thing thing in World.Things)
            {
                if (thing.Kind != ThingKind.Pier) continue;
                var deck = new Vector3(thing.X, Things.DeckHeight, thing.Z);
                Vector3 across = Vector3.Cross(Vector3.up, Way(thing.Yaw));
                foreach (float far in new[] { 7f, -7f, 11f, -11f })
                {
                    Vector3 eye = deck + across * far + Way(thing.Yaw) * Roll(-3f, 3f);
                    eye.y = Floor(eye.x, eye.z) + 1.5f;
                    if (!AdRules.Sees(eye, deck, Trunks(deck, 20f), 1f) || Tent(eye, deck)) continue;
                    Look(eye, deck);
                    Of(deck, 3f);
                    Fov = 52f;
                    return;
                }
            }
            // Every cabin can have its own.
            var cabin = play.Get<CabinHome>() ?? throw new InvalidOperationException("no cabin");
            cabin.StageRoom("pier");
            Vector3 own = cabin.Out(new Vector3(3.6f, 2.3f, 6.2f)), boards = cabin.Out(new Vector3(-.8f, 1f, 12.5f));
            Look(own, boards, own - Vector3.up * Explorer.EyeHeight, true);
            Of(boards, 3f);
            Fov = 55f;
        }

        /// <summary>Round a place, the first side from which it is seen.</summary>
        private void Around(Vector3 middle, float yaw, float[] fars, float high, float clear, string what)
        {
            List<Vector2> trunks = Trunks(middle, 50f);
            foreach (float far in fars)
                for (int k = 0; k < 16; k++)
                {
                    Vector3 from = middle + Way(yaw + k * 22.5f) * far;
                    if (World.Height(from.x, from.z) < WorldData.WaterLevel + .2f) continue;
                    from = Ground(from.x, from.z, high);
                    if (!AdRules.Sees(from, Vector3.Lerp(from, middle, clear), trunks, 1.2f)) continue;
                    Look(from, middle);
                    return;
                }
            throw new InvalidOperationException("no " + what + " in the open");
        }

        private void StageCamp()
        {
            if (!Spots.First(World, PlaceType.Camp, out MapPlace camp)) throw new InvalidOperationException("no camp on this map");
            Vector3 fire = Ground(camp.X, camp.Z);
            if (!(play.Get<Craft>()?.Blaze(camp.X, camp.Z) ?? false)) throw new InvalidOperationException("no fire at the camp");
            Vector3 middle = fire + Vector3.up * .55f;
            every = () => play.Lamps.Shine(middle, new Color(1f, .56f, .24f), 7f, 1.3f, true);
            Around(middle, camp.Yaw, new[] { 3.8f, 4.6f }, .95f, .6f, "camp");
            // Beside the fire, seen from the side, turned to it.
            Vector3 side = Vector3.Cross(Vector3.up, new Vector3(middle.x - Eye.x, 0f, middle.z - Eye.z).normalized);
            Vector3 spot = fire + side * (dice.Next(2) == 0 ? 1.2f : -1.2f);
            spot.y = Floor(spot.x, spot.z);
            Quaternion turn = Quaternion.LookRotation(new Vector3(fire.x - spot.x, 0f, fire.z - spot.z));
            Vector3 On(float x, float y, float z) => spot + turn * new Vector3(x, y, z);
            seat = new Sitter
            {
                Cushion = On(0f, .25f, 0f), Turn = turn,
                FootL = On(-.14f, .08f, .6f), FootR = On(.14f, .08f, .6f),
                HandL = On(-.14f, .48f, .42f), HandR = On(.14f, .48f, .42f),
            };
            Person(spot, turn.eulerAngles.y, "", "", 0f);
            // The fire and who sits by it are the thing; only the person is counted alone.
            Of(middle, 2f, Standing(middle, 4f, .15f));
            Fov = 52f;
        }

        private void StageTower()
        {
            if (!Spots.First(World, PlaceType.RadioTower, out MapPlace place)) throw new InvalidOperationException("no radio tower on this map");
            float tall = Models.Get("RadioTower")?.Bounds.max.y ?? 20f;
            Vector3 middle = Ground(place.X, place.Z, tall * .52f);
            Around(middle, place.Yaw, new[] { tall * 1.7f, tall * 1.45f, tall * 2f }, 1.8f, .7f, "radio tower");
            Of(middle, 4f, Standing(Ground(place.X, place.Z), 5f, 1.5f));
            Fov = 60f;
        }

        private void StageLighthouse()
        {
            foreach (Thing thing in World.Things)
            {
                if (thing.Kind != ThingKind.Lighthouse) continue;
                Vector3 middle = Ground(thing.X, thing.Z, 9f);
                Around(middle, thing.Yaw, new[] { 32f, 42f, 24f }, 2f, .7f, "lighthouse");
                Of(middle, 4f, Standing(middle, 6f, 2f));
                Fov = 60f;
                return;
            }
            throw new InvalidOperationException("no lighthouse on this map");
        }

        private void StageRoom(string room)
        {
            var cabin = play.Get<CabinHome>() ?? throw new InvalidOperationException("no cabin");
            // "main:dark" or "main:stove": with the lamps out.
            string[] asked = (room ?? "").Split(':');
            room = asked[0];
            Vector3 from, to;
            switch (room)
            {
                case "main": from = new Vector3(1.2f, 2.15f, -1.7f); to = new Vector3(-2.2f, 1.0f, 1.5f); break;
                case "kitchen": from = new Vector3(.6f, 2.25f, -3.4f); to = new Vector3(-2.5f, 1.5f, -6.4f); break;
                case "workshop": from = new Vector3(1.4f, 2.25f, -3.5f); to = new Vector3(4.8f, 1.5f, -6.4f); break;
                case "greenhouse": from = new Vector3(-4.4f, 2.25f, -3.5f); to = new Vector3(-7.4f, 1.5f, -6.4f); break;
                case "reading": from = new Vector3(-4.4f, 2.25f, .8f); to = new Vector3(-7.6f, 1.6f, -2f); break;
                case "bedroom": from = new Vector3(0f, 4.5f, -3.3f); to = new Vector3(-.4f, 3.8f, -6.8f); break;
                default: throw new InvalidOperationException("no room called " + room);
            }
            if (room != "main") cabin.StageRoom(room);
            if (asked.Length > 1) cabin.StageLights(asked[1]);
            // Past the shelves by the door; in the kitchen under the lamp that hangs before the eye too.
            if (room == "workshop" || room == "kitchen") from = Vector3.Lerp(from, to, .25f);
            if (room == "kitchen") from.y -= .25f;
            Vector3 eye = cabin.Out(from), at = cabin.Out(to);
            Look(eye, at, eye - Vector3.up * Explorer.EyeHeight, true);
            Of(at, 1.4f);
            Fov = 65f;
        }
    }

    public sealed partial class CabinHome
    {
        /// <summary>For the pictures: this room built as far as it goes.</summary>
        internal void StageRoom(string room)
        {
            for (int step = 1; step <= 3; step++) Play.State.Built.Add(room + "_" + step);
            Raise();
        }

        /// <summary>For the pictures: the fire just caught. Where it burns, in the world.</summary>
        internal bool StageHearth(out Vector3 at)
        {
            at = default;
            foreach (Lamp lamp in lamps)
            {
                if (!lamp.Fire) continue;
                fire = new StoveFire(StoveFire.Log * .7f);
                at = lamp.At;
                return true;
            }
            return false;
        }
    }

    public sealed partial class Caves
    {
        /// <summary>For the pictures: the cave of this look (a model's name), else the first there is.</summary>
        internal CaveBuilding StageCave(string look)
        {
            CaveBuilding any = null;
            int index = 0;
            foreach (MapPlace place in Spots.Of(Play.World, PlaceType.Cave))
            {
                Cave cave = caves.Find(c => c.Index == index);
                index++;
                if (cave == null) continue;
                any = any ?? cave.Building;
                if (Looks[Mathf.Clamp(place.Look, 0, Looks.Length - 1)] == look) return cave.Building;
            }
            if (any != null) Debug.Log("maker: no " + look + " on this map, another cave is taken");
            return any;
        }
    }
}
#endif
