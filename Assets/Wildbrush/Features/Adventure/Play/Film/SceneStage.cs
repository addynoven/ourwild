#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Adventure.Play.Wild;
using Wildbrush.Core;
using Wildbrush.Explore;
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
            Animal = "animal", Forage = "forage", Woods = "woods", Ruin = "ruin";

        public Vector3 Eye { get; private set; }
        public Vector3 At { get; private set; }
        public float Fov { get; private set; } = 55f;
        /// <summary>Middle and half size in metres of what the picture is of; 0 size: of the whole view.</summary>
        public Vector3 Subject { get; private set; }
        public float SubjectSize { get; private set; }

        private readonly AdventurePlay play;
        private readonly System.Random dice;
        private readonly List<GameObject> made = new List<GameObject>();
        private BeastView beast;
        private Beast shown;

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
                case Ruin: StageRuin(); break;
                case Drive: StageDrive(arg); break;
                default: throw new InvalidOperationException("no stage called " + stage);
            }
            yield break;
        }

        /// <summary>Every frame until the picture is taken.</summary>
        public void Tick()
        {
            if (beast == null) return;
            shown.Far = Vector3.Distance(Eye, shown.At);
            beast.Tick(shown, Time.deltaTime, Atmosphere.Night);
        }

        public void Dispose()
        {
            beast?.Hide();
            beast?.Dispose();
            beast = null;
            foreach (GameObject one in made)
                if (one != null) UnityEngine.Object.Destroy(one);
            made.Clear();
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

        private MapPlace Home()
        {
            if (Spots.First(World, PlaceType.Cabin, out MapPlace home) || Spots.First(World, PlaceType.Start, out home)) return home;
            throw new InvalidOperationException("no cabin on this map");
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
        /// A dry, fairly level spot with nothing between the eye and it, <paramref name="far"/> metres off, ring by
        /// ring round home. <paramref name="eye"/> is where to look from.
        /// </summary>
        private Vector3 Open(float far, float high, out Vector3 eye)
        {
            MapPlace home = Home();
            float start = Roll(0f, 360f);
            for (int i = 0; i < 400; i++)
            {
                Vector3 spot = Ground(home.X, home.Z) + Way(start + i * 47f) * (25f + i * .7f);
                if (World.Height(spot.x, spot.z) < WorldData.WaterLevel + .3f) continue;
                spot = Ground(spot.x, spot.z);
                List<Vector2> trunks = Trunks(spot, far + 12f);
                for (int k = 0; k < 8; k++)
                {
                    Vector3 from = spot - Way(start + k * 45f) * far;
                    if (World.Height(from.x, from.z) < WorldData.WaterLevel + .2f) continue;
                    from = Ground(from.x, from.z, high);
                    if (Mathf.Abs(from.y - high - spot.y) > far * .2f) continue;
                    // A little past the spot too: nothing may stand right behind it.
                    if (!AdRules.Sees(from, spot + (spot - from).normalized * 3f, trunks, 1.3f)) continue;
                    eye = from;
                    return spot;
                }
            }
            throw new InvalidOperationException("no open spot near home");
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
            Subject = fire;
            SubjectSize = .55f;
            Fov = 52f;
        }

        private void StageCave(string look, bool inside)
        {
            var caves = play.Get<Caves>() ?? throw new InvalidOperationException("no caves");
            CaveBuilding cave = caves.StageCave(look) ?? throw new InvalidOperationException("no cave on this map");
            if (!inside)
            {
                float side = Roll(-2.5f, 2.5f);
                Vector3 stand = cave.Out(new Vector3(side, 0f, cave.Plan.HoleZ1 + 7f));
                Vector3 mouth = cave.Out(new Vector3(0f, 1.3f, 0f));
                Look(Ground(stand.x, stand.z, 1.7f), mouth);
                Subject = mouth;
                SubjectSize = 2.2f;
                Fov = 55f;
                return;
            }
            // Down the middle of the floor: a third of the way in, looking on into the hall.
            float deep = cave.Plan.Z0;
            Vector3 from = Middle(cave.Plan, deep * .3f), to = Middle(cave.Plan, deep * .65f);
            Vector3 feet = cave.Out(from);
            play.Get<IHands>()?.Hold("lantern");
            Look(feet + Vector3.up * 1.55f, cave.Out(to) + Vector3.up * .9f, feet, false);
            Fov = 65f;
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
            float far = species == Species.Bear ? 7.5f : species == Species.Deer ? 5.5f : species == Species.Fox ? 3f : 1.8f;
            float high = species == Species.Bear || species == Species.Deer ? 1.4f : species == Species.Fox ? .8f : .55f;
            Vector3 spot = Open(far, high, out Vector3 eye);
            Nature nature = Nature.Of(species);
            Model model = Models.Get(stag && Models.Get("Stag") != null ? "Stag" : nature.Model) ?? throw new InvalidOperationException("no model of " + name);
            Vector3 way = spot - eye;
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + (dice.Next(2) == 0 ? 1f : -1f) * Roll(90f, 125f);
            Mood mood = species == Species.Deer && dice.Next(2) == 0 ? Mood.Graze : Mood.Idle;
            shown = new Beast { Species = species, Nature = nature, Stag = stag, At = spot, Yaw = yaw, Mood = mood, Seed = (float)dice.NextDouble() };
            shown.Heading = yaw;
            beast = new BeastView(model, play.Root, play.Kit);
            beast.Begin(shown);
            float tall = model.Bounds.size.y;
            Subject = spot + Vector3.up * tall * .5f;
            SubjectSize = Mathf.Max(model.Bounds.size.x, tall, model.Bounds.size.z) * .6f;
            Look(eye, Subject);
            Fov = 42f;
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
            }
            Vector3 foot = new Vector3(spot.x, World.Height(spot.x, spot.z), spot.z);
            Subject = foot + Vector3.up * tall * .55f;
            SubjectSize = Mathf.Max(tall, model.Bounds.size.x) * .7f;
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
                    if (!AdRules.Sees(eye, eye + way * 9f, trunks, 1.6f)) continue;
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

        private void StageRuin()
        {
            foreach (MapPlace place in Spots.Of(World, PlaceType.Ruin))
            {
                Vector3 middle = Ground(place.X, place.Z, 2f);
                List<Vector2> trunks = Trunks(middle, 30f);
                foreach (float far in new[] { 15f, 19f, 12f })
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 from = middle + Way(place.Yaw + k * 45f) * far;
                        if (World.Height(from.x, from.z) < WorldData.WaterLevel + .2f) continue;
                        from = Ground(from.x, from.z, 2.2f);
                        // Up to the ruin's own edge: its walls are not trunks.
                        if (!AdRules.Sees(from, Vector3.Lerp(from, middle, .75f), trunks, 1.5f)) continue;
                        Look(from, middle);
                        Subject = middle;
                        SubjectSize = 4f;
                        Fov = 55f;
                        return;
                    }
            }
            throw new InvalidOperationException("no ruin in the open on this map");
        }
    }

    public sealed partial class CabinHome
    {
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
