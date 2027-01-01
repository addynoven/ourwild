using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Adventure.Play.Wild;
using Wildbrush.Explore;
using Wildbrush.World;
using Growth = Wildbrush.Adventure.Play.Growth;

namespace Wildbrush.Tests
{
    /// <summary>
    /// From a new game to the last goal, on real maps: only what lies there is gathered, and it comes back as it
    /// does in the game. Nothing may be missing, by one player or by four.
    /// </summary>
    public sealed class WholeGameTests
    {
        private const string Models = "Assets/Wildbrush/Features/Scenery/Models/Resources/Models/";
        private static readonly string[] Looks = { "PlanCaveSmall", "PlanCaveWater", "PlanCaveDeep" };

        private static CavePlan CaveOf(int look) => CavePlan.Of(Plan.Read(File.ReadAllText(Models + Looks[Mathf.Clamp(look, 0, 2)] + ".json")));

        /// <summary>One adventure, a day at a time.</summary>
        private sealed class Game
        {
            /// <summary>So far from the cabin one goes for things, metres; and what one does by hand on one day of light.</summary>
            private const float Reach = 300f;
            private const int Deeds = 90;

            public readonly AdventureState State;
            public readonly HashSet<string> Made = new HashSet<string>();
            public readonly List<string> Lost = new List<string>();
            /// <summary>What was looked for and not there, with the day of the last time.</summary>
            public readonly Dictionary<string, int> Missing = new Dictionary<string, int>();
            private readonly WorldData world;
            private readonly Growth growth;
            private readonly MapPlace cabin;
            private readonly Dictionary<string, List<(int key, Grown thing)>> land = new Dictionary<string, List<(int, Grown)>>();
            private readonly Dictionary<int, int> picked = new Dictionary<int, int>();
            private readonly CaveVeins veins = new CaveVeins();
            private readonly List<(int key, string kind, MapPlace cave)> spots = new List<(int, string, MapPlace)>();
            private readonly List<Treasure> treasures;
            private readonly List<int> places;
            private readonly Bed[] beds = Enumerable.Range(0, 8).Select(_ => new Bed()).ToArray();
            private readonly System.Random random = new System.Random(5);
            private readonly Friendship fox;
            private int left, rain = -1, casts;
            /// <summary>Without a pier the deep water is fished from a bank, the rowing boat or a cave's lake: is there such water here?</summary>
            public readonly bool BankWater, BoatWater, CaveWater;

            public Game(WorldData world, int players)
            {
                this.world = world;
                State = AdventureState.Begin("a", players);
                Garden.Starter(State);
                Goals.Begin(State, world);
                growth = new Growth(world);
                fox = new Friendship(State.Numbers);
                Assert.IsTrue(Spots.First(world, PlaceType.Cabin, out cabin));
                int index = 0;
                foreach (MapPlace cave in Spots.Of(world, PlaceType.Cave))
                {
                    CavePlan plan = CaveOf(cave.Look);
                    for (int i = 0; i < plan.Spots.Count; i++) spots.Add((CaveVeins.Key(index, i), plan.Spots[i].Kind, cave));
                    index++;
                }
                // A char takes a hook where the game reads the water as deep (Waters.Read): 1.65 m down, or 14 m out from
                // dry land. A cast goes 17 m; further out one rows.
                bool Wet(float x, float z) => world.Height(x, z) < WorldData.WaterLevel;
                bool Deep(float x, float z, out float shore)
                {
                    WaterShape.Measure(Wet, x, z, out shore);
                    return Mathf.Max((WorldData.WaterLevel - world.Height(x, z)) / 3f, (shore - 2f) / 22f) >= .55f;
                }
                for (float x = -world.WalkRadius; x <= world.WalkRadius && !BankWater; x += 4f)
                for (float z = -world.WalkRadius; z <= world.WalkRadius && !BankWater; z += 4f)
                    BankWater = x * x + z * z <= world.WalkRadius * world.WalkRadius && Wet(x, z) && Deep(x, z, out float shore) && shore <= 17f;
                // Else out in the boat: only over water that joins the one it lies on.
                var seen = new HashSet<(int, int)>();
                var open = new Queue<(int x, int z)>(world.Things.Where(t => t.Kind == ThingKind.Boat).Select(t => (Mathf.RoundToInt(t.X / 4f), Mathf.RoundToInt(t.Z / 4f))));
                while (!BankWater && !BoatWater && open.Count > 0 && seen.Count < 20000)
                {
                    (int x, int z) = open.Dequeue();
                    if (Mathf.Abs(x * 4f) > world.WalkRadius || Mathf.Abs(z * 4f) > world.WalkRadius || !Wet(x * 4f, z * 4f) || !seen.Add((x, z))) continue;
                    BoatWater = Deep(x * 4f, z * 4f, out _);
                    foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) open.Enqueue((x + dx, z + dz));
                }
                CaveWater = Spots.Of(world, PlaceType.Cave).Any(c => c.Look == 1);
                treasures = Treasures.Spread(world.Seed, world.Spots);
                places = Enumerable.Range(0, world.Spots.Count).OrderBy(i => Far(world.Spots[i].X, world.Spots[i].Z)).ToList();
            }

            private double Far(float x, float z) => (x - cabin.X) * (x - cabin.X) + (z - cabin.Z) * (z - cabin.Z);

            public bool Over => Goals.Now(State).Id == "all" && State.Built.Count == Book.Cards.Count(c => !State.Pierless(c)) && Unmade.Count == 0;
            public List<string> Unmade => Book.Recipes.Where(r => !Made.Contains(r.Id) && !(r.Gives == null && State.Known.Contains(r.Learns))).Select(r => r.Id).ToList();

            /// <summary>What lies there on the first day, for the table.</summary>
            public string Supply()
            {
                Look();
                return string.Join(" ", land.OrderBy(l => l.Key).Select(l => l.Key + ":" + l.Value.Sum(o => o.thing.Count * o.thing.Times)))
                    + " | " + string.Join(" ", spots.GroupBy(s => s.kind).Select(g => g.Key + ":" + g.Count()));
            }

            public void Day()
            {
                left = Deeds * State.Players.Count;
                Look();
                Plant();
                Walk();
                Fox();
                // The tools first, then the cards, then whatever was never made.
                foreach (string tool in new[] { "rod", "basket", "pick", "map", "compass" })
                    if (!Made.Contains(tool)) Make(Book.Recipe(tool));
                foreach (Recipe recipe in Book.Recipes)
                    if (recipe.Gives == null && !recipe.Id.StartsWith("draw_")) Make(recipe);
                Fish();
                foreach (UpgradeCard card in Book.Cards)
                    if (State.Open(card)) Build(card);
                foreach (Recipe recipe in Book.Recipes)
                    if (!Made.Contains(recipe.Id)) Make(recipe);
                Goals.Reach(State);
                int day = State.Day++;
                foreach (Bed bed in beds) bed.Night(day, State.Known.Contains("grow_warm"));
                Goals.Reach(State);
            }

            /// <summary>What grows round the cabin; the mushrooms move with the rain.</summary>
            private void Look()
            {
                int now = Growth.LastRain(world.Seed, State.Day, 0);
                if (now == rain) return;
                rain = now;
                land.Clear();
                var cell = new List<Grown>();
                for (int cz = Growth.CellOf(cabin.Z - Reach); cz <= Growth.CellOf(cabin.Z + Reach); cz++)
                for (int cx = Growth.CellOf(cabin.X - Reach); cx <= Growth.CellOf(cabin.X + Reach); cx++)
                {
                    growth.Fill(cx, cz, rain, cell);
                    foreach (Grown one in cell)
                    {
                        if (one.Living) continue;
                        if (!land.TryGetValue(one.Item, out List<(int, Grown)> same)) land[one.Item] = same = new List<(int, Grown)>();
                        same.Add((Growth.Key(cx, cz, one.Number), one));
                    }
                }
                foreach (List<(int key, Grown thing)> same in land.Values)
                    same.Sort((a, b) => Far(a.thing.X, a.thing.Z).CompareTo(Far(b.thing.X, b.thing.Z)));
            }

            private void Keep(string item, int count)
            {
                int kept = State.Store.Add(item, count);
                if (kept < count) kept += State.Me.Bag.Add(item, count - kept);
                if (kept < count) Lost.Add(item + " on day " + State.Day);
                if (kept > 0) State.Note(item, kept);
            }

            private bool Tool(string id) => State.Have(State.Me, id) > 0;

            /// <summary>Until there are so many: gathered, caught, or made of what is gathered.</summary>
            private bool Get(string item, int count)
            {
                while (State.Have(State.Me, item) < count)
                    if (!Gather(item) && !MakeOf(item))
                    {
                        Missing[item] = State.Day;
                        return false;
                    }
                return true;
            }

            private bool Gather(string item)
            {
                if (left <= 0) return false;
                if (Items.Of(item).Kind == ItemKind.Fish)
                    return casts < 30 && Cast(item);
                int more = (int)Math.Floor(Perks.Yield(State, item) + random.NextDouble());
                if (land.TryGetValue(item, out List<(int, Grown)> there))
                foreach ((int key, Grown one) in there)
                {
                    if (picked.TryGetValue(key, out int back) && State.Day < back) continue;
                    if (one.By == GrownBy.Axe && !Tool("axe") || one.By == GrownBy.Pick && !Tool("pick")) continue;
                    picked[key] = State.Day + Growth.Back(key);
                    left -= one.Times;
                    Keep(item, one.Count * one.Times * more);
                    return true;
                }
                string kind = item == "mush_glow" ? "glow" : item;
                foreach ((int key, string what, MapPlace cave) in spots)
                {
                    if (what != kind || !veins.There(key, State.Day) || kind != "glow" && !Tool("pick")) continue;
                    veins.Mine(key, State.Day);
                    left--;
                    Keep(item, more * CaveVeins.Gives(kind));
                    return true;
                }
                return false;
            }

            /// <summary>One cast, at an hour as it comes. The water is asked for by MapsTests: there are lakes on every map.</summary>
            private bool Cast(string wanted = null)
            {
                if (!Tool("rod")) return false;
                casts++;
                left--;
                // A char wants deep water: off the pier, else from the boat, else in a cave.
                bool deep = wanted == "fish_char" && (BankWater || BoatWater || CaveWater);
                var cast = new Cast
                {
                    Water = deep && !(BankWater || BoatWater) ? WaterKind.CaveLake : WaterKind.SmallLake, Reeds = casts % 2 == 0, Hour = new[] { 7f, 12f, 19f, 22f }[casts % 4],
                    Depth = deep || State.Built.Contains("pier_1") ? .8f : .4f, Season = Season.Autumn
                };
                string id = Fishes.Pick(cast, random).Id;
                // What nobody asked for goes back into the water.
                if (wanted == null || id == wanted) Keep(id, 1);
                Goals.Heard(State, world, "caught", id, 0f, 0f);
                return true;
            }

            private void Fish()
            {
                casts = 0;
                if (!Goals.IsDone(State, Goals.Of("fish"))) Cast();
            }

            private bool Can(Recipe recipe) =>
                recipe != null && State.Learned(recipe.Behind) && State.Learned(Book.Brings(recipe.At)) && !(recipe.Gives == null && State.Known.Contains(recipe.Learns));

            private bool Make(Recipe recipe)
            {
                if (!Can(recipe)) return false;
                foreach (Need need in recipe.Needs)
                    if (!Get(need.Item, need.Count)) return false;
                // One need may have eaten up another.
                if (!State.Pay(State.Me, recipe.Needs, false)) return false;
                Made.Add(recipe.Id);
                State.Made(recipe);
                if (recipe.Gives != null) Keep(recipe.Gives, recipe.Count);
                Goals.Heard(State, world, recipe.At == Station.Campfire || recipe.At == Station.Stove ? "cooked" : "crafted", recipe.Gives ?? recipe.Id, 0f, 0f);
                return true;
            }

            private bool MakeOf(string item)
            {
                foreach (Recipe recipe in Book.Recipes.Where(r => r.Gives == item).OrderByDescending(r => r.Count))
                    if (Make(recipe)) return true;
                return false;
            }

            private void Build(UpgradeCard card)
            {
                // Twice, as planks eat the wood that was already there.
                for (int turn = 0; turn < 3 && !State.CanPay(State.Me, card.Needs, true); turn++)
                    foreach (Need need in card.Needs)
                        if (!Get(need.Item, State.Cost(need))) return;
                State.Build(State.Me, card);
            }

            /// <summary>Three new places a day, the nearest first, and all that lies there.</summary>
            private void Walk()
            {
                if (State.Day < 2) return;
                foreach (int i in places.Take(3).ToList())
                {
                    places.RemoveAt(0);
                    MapPlace place = world.Spots[i];
                    Goals.Heard(State, world, place.Type == PlaceType.Cave ? "entered" : "found", place.Type == PlaceType.Cave ? "cave" : place.Type.ToString(), place.X, place.Z);
                    foreach (Treasure one in treasures.Where(t => t.Place == i))
                    {
                        Keep(one.Item, 1);
                        string id = one.Id;
                        if (one.Item == "blueprint" && Blueprints.Next(State, place.Type) is Blueprint plan) State.Known.Add(id = plan.Id);
                        Goals.Heard(State, world, "found", id, place.X, place.Z);
                    }
                    if (place.Type != PlaceType.Cave) continue;
                    foreach ((int _, string kind, MapPlace cave) in spots)
                        if (kind == "find" && cave.X == place.X && cave.Z == place.Z && Blueprints.Next(State, PlaceType.Cave) is Blueprint found)
                            State.Known.Add(found.Id);
                }
                Goals.Reach(State);
                if (!State.Known.Contains("map_wide") && State.Find("radio_part") == null) return;
                if (State.MendTower(State.Me)) Goals.Heard(State, world, "found", "tower", 0f, 0f);
            }

            private void Fox()
            {
                if (State.Day < 2) return;
                fox.Day(State.Day);
                fox.Saw();
                if (Get("berry_blue", 1) && State.Pay(State.Me, new[] { new Need("berry_blue", 1) }, false)) fox.Fed();
                fox.Quiet();
            }

            /// <summary>The two beds outside and those of the greenhouse: harvested, sown, watered.</summary>
            private void Plant()
            {
                int step = Book.Cards.Count(c => c.Shows == "greenhouse" && State.Built.Contains(c.Id));
                for (int i = 0; i < 2 + step * 2; i++)
                {
                    Bed bed = beds[i];
                    if (bed.Ripe)
                    {
                        foreach (Need got in bed.Harvest(random.NextDouble(), random.NextDouble())) Keep(got.Item, got.Count);
                        Goals.Heard(State, world, "harvested", "", 0f, 0f);
                    }
                    if (bed.Empty)
                    {
                        string[] takes = i < 2 ? Garden.Outside : Garden.Seeds;
                        // What there is least of goes in first.
                        string seed = takes.Where(s => State.Have(State.Me, s) > 0).OrderBy(s => State.Have(State.Me, Garden.Crop(s))).FirstOrDefault();
                        if (seed == null || !State.Pay(State.Me, new[] { new Need(seed, 1) }, false)) continue;
                        bed.Sow(seed);
                        Goals.Heard(State, world, "planted", seed, 0f, 0f);
                    }
                    bed.Water(State.Day);
                }
            }
        }

        [Test]
        public void OnePlayerComesToTheLastGoal() => Play(1, 77, 4021);

        [Test]
        public void FourPlayersComeToTheLastGoal() => Play(4, 3);

        /// <summary>For looking over many maps: WHOLE_MAPS=4,81,7 and RULES_TABLE=file for the days it took.</summary>
        [Test, Explicit]
        public void TheseMapsComeToTheLastGoal()
        {
            int[] seeds = (Environment.GetEnvironmentVariable("WHOLE_MAPS") ?? "3").Split(',').Select(int.Parse).ToArray();
            Play(1, seeds);
            Play(4, seeds);
        }

        private static void Play(int players, params int[] seeds)
        {
            foreach (int seed in seeds)
            {
                var game = new Game(AdventureMaker.Whole(seed, players), players);
                string supply = game.Supply();
                while (!game.Over && game.State.Day < 60) game.Day();
                string where = $"map {seed}, {players} players, day {game.State.Day}: pierless {game.State.Number(AdventureState.NoPier)}, bank water {game.BankWater}, boat water {game.BoatWater}, cave water {game.CaveWater}; " +
                    $"goals open {string.Join(" ", Goals.All.Where(g => !Goals.IsDone(game.State, g)).Select(g => g.Id))}; " +
                    $"cards open {string.Join(" ", Book.Cards.Where(c => !game.State.Built.Contains(c.Id)).Select(c => c.Id))}; never made {string.Join(" ", game.Unmade)}; " +
                    $"finds {game.State.Number("finds")}; fox {game.State.Number("fox"):0.00}; missing until day {string.Join(" ", game.Missing.OrderByDescending(m => m.Value).Select(m => m.Key + ":" + m.Value))}; " +
                    $"no room for {string.Join(", ", game.Lost.Take(9))}";
                if (Environment.GetEnvironmentVariable("RULES_TABLE") is string file && file.Length > 0) File.AppendAllText(file, where + "\n   there: " + supply + "\n");
                Assert.IsTrue(game.Over, where);
                if (game.State.Number(AdventureState.NoPier) > 0) Assert.IsTrue(game.BankWater || game.BoatWater || game.CaveWater, "no pier and no other deep water: " + where);
                // A day is forty minutes: whoever has nothing left to do but wait for iron stops playing.
                Assert.LessOrEqual(game.State.Day, players == 1 ? 22 : 34, where);
                Assert.IsEmpty(game.Lost, where);
            }
        }

        /// <summary>Down from the threshold of each cave of a real map, a quarter of a metre at a time, to all that is there.</summary>
        [Test]
        public void EverythingInTheCavesIsReachedOnFoot()
        {
            var wrong = new List<string>();
            foreach (int seed in new[] { 3, 77, 4021 })
            {
                WorldData world = AdventureMaker.Whole(seed);
                foreach (MapPlace place in Spots.Of(world, PlaceType.Cave))
                {
                    float sin = Mathf.Sin(place.Yaw * Mathf.Deg2Rad), cos = Mathf.Cos(place.Yaw * Mathf.Deg2Rad), y = 0f;
                    for (int i = -1; i <= 1; i++) y += world.Height(place.X + i * cos, place.Z - i * sin) / 3f;
                    var cave = new CaveBuilding(CaveOf(place.Look), new Vector3(place.X, y, place.Z), place.Yaw, world.Height);
                    List<Vector3> trodden = Tread(cave, world);
                    foreach (PlanPlace spot in cave.Plan.Spots)
                    {
                        Vector3 at = cave.Out(spot.At);
                        bool near = trodden.Exists(p => (p.x - at.x) * (p.x - at.x) + (p.z - at.z) * (p.z - at.z) < 2.3f * 2.3f && Math.Abs(p.y + Explorer.EyeHeight - at.y) < 2.6f);
                        if (!near) wrong.Add($"map {seed}, {Looks[Mathf.Clamp(place.Look, 0, 2)]} at {place.X:0} {place.Z:0}: {spot.Kind} at {spot.At.x} {spot.At.y} {spot.At.z}, {trodden.Count} steps");
                    }
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        private static List<Vector3> Tread(CaveBuilding cave, WorldData world)
        {
            const float grid = .25f;
            var all = new List<Building> { cave };
            var seen = new HashSet<(int, int)> { (0, 8) };
            var next = new Queue<(int x, int z, float y)>();
            Vector3 start = cave.Out(new Vector3(0f, 0f, 2f));
            next.Enqueue((0, 8, world.Height(start.x, start.z)));
            var trodden = new List<Vector3>();
            while (next.Count > 0)
            {
                (int x, int z, float y) = next.Dequeue();
                Vector3 here = cave.Out(new Vector3(x * grid, 0f, z * grid));
                trodden.Add(new Vector3(here.x, y, here.z));
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    // Not away over the hill.
                    if (z + dz > 12 || z + dz >= 0 && Math.Abs(x + dx) > 24 || seen.Contains((x + dx, z + dz))) continue;
                    Vector3 to = cave.Out(new Vector3((x + dx) * grid, 0f, (z + dz) * grid));
                    float ground = Building.Land(all, to.x, to.z, y, world.Height(to.x, to.z));
                    to.y = Math.Max(y, ground);
                    if (cave.Blocked(to, .23f, false)) continue;
                    to.y = ground;
                    if (z + dz < 0 && !cave.Holds(to)) continue;
                    seen.Add((x + dx, z + dz));
                    next.Enqueue((x + dx, z + dz, ground));
                }
            }
            return trodden;
        }

        private sealed class Fragile : Part
        {
            public int Kept = 1;
            public override void Read(BinaryReader from)
            {
                Kept = from.ReadInt32();
                if (Kept != 7) throw new InvalidDataException("of another time");
            }
        }

        [Test]
        public void APartWithABrokenBlockBeginsAnew()
        {
            Parts.Add("fragile", 999, () => new Fragile());
            Parts.Without.Add("fragile"); // never in a game
            var part = new Fragile { Name = "fragile" };
            Assert.AreSame(part, Parts.Read(part, BitConverter.GetBytes(7)));
            foreach (byte[] block in new[] { BitConverter.GetBytes(8), new byte[1] })
            {
                var fresh = (Fragile)Parts.Read(new Fragile { Name = "fragile" }, block);
                Assert.AreEqual(1, fresh.Kept);
                Assert.AreEqual("fragile", fresh.Name);
            }
        }

        [Test]
        public void EveryMapHasFindsEnoughForTheSketchbook()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                WorldData world = AdventureMaker.Whole(seed * 7919);
                List<Treasure> all = Treasures.Spread(world.Seed, world.Spots);
                Assert.GreaterOrEqual(all.Select(t => t.Id).Distinct().Count(), Goals.AllFinds, "map " + world.Seed);
                Assert.AreEqual(AdventureState.TowerParts, all.Count(t => t.Item == "radio_part"), "map " + world.Seed);
                Assert.AreEqual(Blueprints.All.Count, all.Count(t => t.Item == "blueprint"), "map " + world.Seed);
                CollectionAssert.AllItemsAreUnique(all.Select(t => (t.Place, t.Nook)));
            }
        }
    }
}
