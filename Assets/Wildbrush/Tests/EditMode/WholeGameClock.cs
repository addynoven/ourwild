using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Adventure.Play.Wild;
using Wildbrush.World;
using Growth = Wildbrush.Adventure.Play.Growth;

namespace Wildbrush.Tests
{
    /// <summary>
    /// The whole game in fast motion: a player of rules without a picture, with walking and the time of each deed,
    /// on real maps. It tells when each goal, card and place comes, and how long nothing new happens.
    /// </summary>
    public sealed class WholeGameClock
    {
        private const string Models = "Assets/Wildbrush/Features/Scenery/Models/Resources/Models/";
        private static readonly string[] Looks = { "PlanCaveSmall", "PlanCaveWater", "PlanCaveDeep" };

        public enum Kind { Follows, Wanders, Builds }

        /// <summary>What a map holds, worked out once for all who play on it.</summary>
        private sealed class Land
        {
            public WorldData World;
            public MapPlace Cabin;
            public List<Treasure> Treasures;
            public readonly List<(int key, string kind, MapPlace cave)> Veins = new List<(int, string, MapPlace)>();
            private readonly Dictionary<int, Dictionary<string, List<(int key, Grown thing)>>> grown = new Dictionary<int, Dictionary<string, List<(int, Grown)>>>();
            public float WaterX, WaterZ;
            private Growth growth;
            private const float Reach = 420f;

            public Land(int seed)
            {
                World = AdventureMaker.Whole(seed);
                Assert.IsTrue(Spots.First(World, PlaceType.Cabin, out Cabin));
                growth = new Growth(World);
                Treasures = Wildbrush.Adventure.Play.Treasures.Spread(World.Seed, World.Spots);
                int index = 0;
                foreach (MapPlace cave in Spots.Of(World, PlaceType.Cave))
                {
                    CavePlan plan = CavePlan.Of(Plan.Read(File.ReadAllText(Models + Looks[Mathf.Clamp(cave.Look, 0, 2)] + ".json")));
                    for (int i = 0; i < plan.Spots.Count; i++) Veins.Add((CaveVeins.Key(index, i), plan.Spots[i].Kind, cave));
                    index++;
                }
                for (float ring = 10f; ring < 700f && WaterX == 0f && WaterZ == 0f; ring += 8f)
                    for (int a = 0; a < 48; a++)
                    {
                        float x = Cabin.X + (float)Math.Sin(a * Math.PI / 24) * ring, z = Cabin.Z + (float)Math.Cos(a * Math.PI / 24) * ring;
                        if (World.Height(x, z) >= WorldData.WaterLevel - .4f) continue;
                        (WaterX, WaterZ) = (x, z);
                        break;
                    }
            }

            public Dictionary<string, List<(int key, Grown thing)>> Grown(int day)
            {
                int rain = Growth.LastRain(World.Seed, day, 0);
                if (grown.TryGetValue(rain, out var land)) return land;
                grown[rain] = land = new Dictionary<string, List<(int, Grown)>>();
                var cell = new List<Grown>();
                for (int cz = Growth.CellOf(Cabin.Z - Reach); cz <= Growth.CellOf(Cabin.Z + Reach); cz++)
                for (int cx = Growth.CellOf(Cabin.X - Reach); cx <= Growth.CellOf(Cabin.X + Reach); cx++)
                {
                    growth.Fill(cx, cz, rain, cell);
                    foreach (Grown one in cell)
                    {
                        if (one.Living) continue;
                        if (!land.TryGetValue(one.Item, out List<(int, Grown)> same)) land[one.Item] = same = new List<(int, Grown)>();
                        same.Add((Growth.Key(cx, cz, one.Number), one));
                    }
                }
                return land;
            }
        }

        private sealed class Walker
        {
            public float X, Z;
            public double At;
            public bool Abed;
        }

        private sealed class Run
        {
            /// <summary>Metres a second (walking 2.8, running 5.5), and how much longer a way is than the straight line.</summary>
            private const float Pace = 3.6f, Round = 1.25f;
            /// <summary>Seconds to see a thing, turn to it and reach it, besides the deed itself.</summary>
            private const float Aim = 2.5f;
            private const float Bedtime = 22f;

            public readonly AdventureState State;
            private readonly Land land;
            private readonly Kind kind;
            private readonly System.Random random;
            private readonly Friendship fox;
            private readonly List<Walker> walkers = new List<Walker>();
            private readonly Dictionary<int, int> picked = new Dictionary<int, int>();
            private readonly CaveVeins veins = new CaveVeins();
            private readonly HashSet<int> visited = new HashSet<int>();
            private readonly HashSet<string> made = new HashSet<string>();
            private readonly Bed[] beds = Enumerable.Range(0, 8).Select(_ => new Bed()).ToArray();
            private Walker me;
            private int tended, foxed;
            private double light, news;

            /// <summary>Play seconds of everything new, and its name.</summary>
            public readonly List<(double at, string what)> News = new List<(double, string)>();
            public readonly Dictionary<string, double> Took = new Dictionary<string, double>();
            public readonly Dictionary<string, int> Waited = new Dictionary<string, int>();
            public double Hole, HoleAt, End = -1, Half = -1, Room = -1, Time;
            public string HoleBefore = "";
            /// <summary>What one did and how long, to tell what filled the longest hole.</summary>
            public readonly List<(double at, string what, double seconds)> Done = new List<(double, string, double)>();
            public string InHole => string.Join(" ", Done.Where(d => d.at > HoleAt && d.at <= HoleAt + Hole).GroupBy(d => d.what)
                .OrderByDescending(g => g.Sum(d => d.seconds)).Take(5).Select(g => g.Key + ":" + Minutes(g.Sum(d => d.seconds))));

            public Run(Land land, int players, Kind kind)
            {
                this.land = land;
                this.kind = kind;
                random = new System.Random(land.World.Seed * 7 + players);
                State = AdventureState.Begin("a", players);
                Garden.Starter(State);
                Goals.Begin(State, land.World);
                fox = new Friendship(State.Numbers);
                for (int i = 0; i < players; i++) walkers.Add(new Walker { X = land.Cabin.X, Z = land.Cabin.Z });
            }

            private float Hour(double at)
            {
                // Two real minutes to an hour of light, 72 seconds to an hour of the dark.
                double start = State.Day == 1 ? 17.5 : 6.0, seconds = at - light;
                double toDusk = (20 - start) * 120;
                return (float)(seconds < toDusk ? start + seconds / 120 : 20 + (seconds - toDusk) / 72);
            }

            private void New(string what)
            {
                if (News.Exists(n => n.what == what)) return;
                News.Add((me.At, what));
                if (me.At - news > Hole)
                {
                    Hole = me.At - news;
                    HoleAt = news;
                    HoleBefore = what;
                }
                news = Math.Max(news, me.At);
            }

            private void Keep(string item, int count)
            {
                int kept = State.Store.Add(item, count);
                if (kept < count) State.Me.Bag.Add(item, count - kept);
                State.Note(item, count);
                New("item " + item);
            }

            private void Told(string what, string which, float x = 0f, float z = 0f) => Goals.Heard(State, land.World, what, which, x, z);

            private void Settle()
            {
                foreach (Goal goal in Goals.Reach(State)) New("goal " + goal.Id);
                if (State.Number("fox") >= Friendship.Follows) New("fox follows");
                if (State.Number("fox") >= Friendship.Guest) New("fox guest");
                if (Room < 0 && State.Built.Count > 0) Room = me.At;
                if (Half < 0 && State.Built.Count >= Book.Cards.Count / 2) Half = me.At;
                bool through = kind == Kind.Builds
                    // Without water before the house there is no pier: the game offers neither its goal nor its cards.
                    ? Book.Cards.All(c => State.Built.Contains(c.Id) || State.Pierless(c))
                    : Goals.All.All(g => g.Id == "all" || g.Id == "pier" && State.Number(AdventureState.NoPier) > 0 || Goals.IsDone(State, g));
                if (through && End < 0) End = me.At;
            }

            private double Far(float x, float z) => Math.Sqrt((x - me.X) * (x - me.X) + (z - me.Z) * (z - me.Z));

            private void Go(float x, float z)
            {
                me.At += Far(x, z) * Round / Pace;
                (me.X, me.Z) = (x, z);
            }

            private void Home() => Go(land.Cabin.X, land.Cabin.Z);

            public void Play(double most)
            {
                while (End < 0)
                {
                    me = null;
                    foreach (Walker one in walkers)
                        if (!one.Abed && (me == null || one.At < me.At)) me = one;
                    if (me == null)
                    {
                        Morning();
                        continue;
                    }
                    // An hour with nothing new has failed the test long since (20 and 35 minutes): a stuck game is not played on.
                    if (me.At > most || me.At - news > 3600) break;
                    if (Hour(me.At) >= Bedtime)
                    {
                        Home();
                        me.Abed = true;
                        continue;
                    }
                    Act();
                    Settle();
                }
                Time = walkers.Max(w => w.At);
                if (Time - news > Hole && End < 0) (Hole, HoleAt, HoleBefore) = (Time - news, news, "(nothing)");
            }

            private void Morning()
            {
                me = walkers.OrderByDescending(w => w.At).First();
                double at = me.At + 10;
                int day = State.Day++;
                foreach (Bed bed in beds) bed.Night(day, State.Known.Contains("grow_warm"));
                light = at;
                foreach (Walker one in walkers) (one.At, one.Abed) = (at, false);
                Settle();
            }

            // ---- what one wants ----

            private bool Can(Recipe recipe) =>
                recipe != null && State.Learned(recipe.Behind) && State.Learned(Book.Brings(recipe.At)) && !(recipe.Gives == null && State.Known.Contains(recipe.Learns));

            private int Have(string item) => State.Have(State.Me, item);

            /// <summary>Cards, tools and learnings that are open, and the things the goals ask for, broken down to what lies in the land.</summary>
            private Dictionary<string, int> Wanted(out List<Recipe> ready, bool focus)
            {
                var raw = new Dictionary<string, int>();
                var spare = new Dictionary<string, int>();
                var makes = new List<Recipe>();
                void Want(string item, int count, int depth)
                {
                    if (!spare.TryGetValue(item, out int left)) left = Have(item);
                    int used = Math.Min(left, count);
                    spare[item] = left - used;
                    count -= used;
                    if (count <= 0) return;
                    Recipe recipe = depth < 5 ? Book.Recipes.Where(r => r.Gives == item && Can(r) && Items.Of(item).Kind != ItemKind.Fish).OrderByDescending(r => r.Count).FirstOrDefault() : null;
                    // Seeds come back from the beds, crops only from them.
                    if (recipe == null || Items.Of(item).Kind == ItemKind.Food && item.StartsWith("berry"))
                    {
                        raw[item] = (raw.TryGetValue(item, out int n) ? n : 0) + count;
                        return;
                    }
                    makes.Add(recipe);
                    int batches = (count + recipe.Count - 1) / recipe.Count;
                    foreach (Need need in recipe.Needs) Want(need.Item, need.Count * batches, depth + 1);
                }
                void Also(Recipe recipe)
                {
                    if (!Can(recipe)) return;
                    makes.Add(recipe);
                    foreach (Need need in recipe.Needs) Want(need.Item, need.Count, 1);
                }
                bool all = kind != Kind.Builds;
                foreach (string tool in new[] { "rod", "pick", "basket", "map", "compass" })
                    if (!made.Contains(tool) && (all || tool == "pick" || tool == "basket")) Also(Book.Recipe(tool));
                // Who follows or builds sees one card through before the next: the one that lacks least.
                IEnumerable<UpgradeCard> open = Book.Cards.Where(State.Open);
                if (focus && kind != Kind.Wanders)
                    open = open.OrderBy(c => c.Needs.Sum(n => Math.Max(0, State.Cost(n) - Have(n.Item)) / (double)State.Cost(n))).Take(1);
                foreach (UpgradeCard card in open)
                    foreach (Need need in card.Needs)
                        Want(need.Item, State.Cost(need), 0);
                foreach (Recipe recipe in Book.Recipes)
                    if (recipe.Gives == null && (all || !recipe.Id.StartsWith("draw_"))) Also(recipe);
                    else if (recipe.Gives == null && !State.Known.Contains(recipe.Learns)) Also(recipe);
                if (all)
                {
                    if (!Goals.IsDone(State, Goals.Of("berries"))) Want("berry_red", 6, 0);
                    // A berry for the fox, every day until it is a friend.
                    if (State.Day > 1 && foxed != State.Day && !Goals.IsDone(State, Goals.Of("fox"))) Want("berry_blue", 1, 0);
                    // Whoever follows cooks one new dish after another, as far as the fire and the stove can.
                    foreach (Recipe recipe in Book.Recipes)
                        if (recipe.Gives != null && Items.Of(recipe.Gives).Kind == ItemKind.Meal && !made.Contains(recipe.Id) && State.CanPay(State.Me, recipe.Needs, false))
                            Also(recipe);
                }
                ready = makes;
                return raw;
            }

            // ---- one thing done ----

            private void Act()
            {
                if (walkers.IndexOf(me) == 0 && tended != State.Day && Tend()) return;
                if (Build()) return;
                Dictionary<string, int> raw = Wanted(out List<Recipe> makes, true);
                foreach (Recipe recipe in makes)
                    if (Can(recipe) && State.CanPay(State.Me, recipe.Needs, false))
                    {
                        Make(recipe);
                        return;
                    }
                bool fishing = kind != Kind.Builds && !Goals.IsDone(State, Goals.Of("fish")) && Have("rod") > 0;
                if (fishing) { Cast(); return; }
                if (walkers.IndexOf(me) == 0 && kind != Kind.Builds && foxed != State.Day && State.Day > 1 && FeedFox()) return;
                if (kind != Kind.Builds && State.Day > 1 && State.MendTower(State.Me))
                {
                    Home();
                    me.At += 60;
                    Told("found", "tower");
                    New("tower mended");
                    return;
                }
                // Somebody looks round: the one who wanders always, the last of several while there is something to find.
                bool looks = kind == Kind.Wanders || walkers.Count > 1 && walkers.IndexOf(me) == walkers.Count - 1;
                if (State.Day > 1 && (looks || PlanWanted()) && Visit()) return;
                // Nothing to be had for that one card: something for the others.
                if (Gather(raw) || Gather(raw = Wanted(out _, false))) return;
                if (Have("rod") > 0 && raw.Keys.Any(k => Items.Of(k).Kind == ItemKind.Fish)) { Cast(); return; }
                if (State.Day > 1 && kind != Kind.Builds && Visit()) return;
                // Nothing to be had today: lie down (a bed may be had at any hour) until the others do too.
                Waited["idle"] = (Waited.TryGetValue("idle", out int n) ? n : 0) + 1;
                Home();
                me.At += 10;
                me.Abed = true;
            }

            private bool PlanWanted()
            {
                int cards = Book.Cards.Count(State.Open);
                int hidden = Book.Cards.Count(c => !State.Built.Contains(c.Id) && c.Behind != null && !State.Known.Contains(c.Behind) && c.After.All(State.Built.Contains));
                if (hidden == 0) return false;
                return cards == 0 || walkers.IndexOf(me) == walkers.Count - 1;
            }

            private bool Build()
            {
                foreach (UpgradeCard card in Book.Cards)
                    if (State.Open(card) && State.CanPay(State.Me, card.Needs, true))
                    {
                        Home();
                        me.At += 15;
                        Assert.IsTrue(State.Build(State.Me, card));
                        New("card " + card.Id);
                        return true;
                    }
                return false;
            }

            private void Make(Recipe recipe)
            {
                Home();
                me.At += 4 + recipe.Seconds;
                Assert.IsTrue(State.Pay(State.Me, recipe.Needs, false));
                if (made.Add(recipe.Id)) New("made " + recipe.Id);
                State.Made(recipe);
                if (recipe.Gives != null) Keep(recipe.Gives, recipe.Count);
                if (recipe.At == Station.Campfire) State.Numbers["fire"] = 1;
                Told(recipe.At == Station.Campfire || recipe.At == Station.Stove ? "cooked" : "crafted", recipe.Gives ?? recipe.Id);
            }

            private void Cast()
            {
                Go(land.WaterX, land.WaterZ);
                var cast = new Cast
                {
                    Water = random.Next(3) == 0 ? WaterKind.BigLake : WaterKind.SmallLake, Reeds = random.Next(2) == 0, Hour = Hour(me.At) % 24f,
                    Depth = State.Built.Contains("pier_1") ? .8f : .4f, Season = Season.Autumn
                };
                me.At += 1.4 + Fishes.Wait(cast, random) / (1 + (State.Known.Contains("rod_fine") ? .3 : 0)) + 20;
                Keep(Fishes.Pick(cast, random).Id, 1);
                Told("caught", "fish");
            }

            private bool FeedFox()
            {
                if (Have("berry_blue") < 1 || !State.Pay(State.Me, new[] { new Need("berry_blue", 1) }, false)) return false;
                foxed = State.Day;
                Home();
                me.At += 40;
                fox.Day(State.Day);
                fox.Saw();
                fox.Fed();
                fox.Quiet();
                // One that follows can be led a way, one that stays at home stroked.
                if (fox.WillFollow) fox.Led();
                if (fox.AtHome) fox.Stroked();
                New("fox seen");
                return true;
            }

            /// <summary>The beds, once in the morning.</summary>
            private bool Tend()
            {
                tended = State.Day;
                int step = Book.Cards.Count(c => c.Shows == "greenhouse" && State.Built.Contains(c.Id));
                Home();
                for (int i = 0; i < 2 + step * 2; i++)
                {
                    Bed bed = beds[i];
                    if (bed.Ripe)
                    {
                        me.At += 4;
                        foreach (Need got in bed.Harvest(random.NextDouble(), random.NextDouble())) Keep(got.Item, got.Count);
                        Told("harvested", "");
                        New("harvest");
                    }
                    if (bed.Empty)
                    {
                        string[] takes = i < 2 ? Garden.Outside : Garden.Seeds;
                        string seed = takes.Where(s => Have(s) > 0).OrderBy(s => Have(Garden.Crop(s))).FirstOrDefault();
                        if (seed == null || !State.Pay(State.Me, new[] { new Need(seed, 1) }, false)) continue;
                        me.At += 4;
                        bed.Sow(seed);
                        Told("planted", seed);
                    }
                    if (bed.Water(State.Day)) me.At += 5;
                }
                return true;
            }

            /// <summary>The nearest place not yet seen, and all that lies there.</summary>
            private bool Visit()
            {
                int best = -1;
                double least = double.PositiveInfinity;
                for (int i = 0; i < land.World.Spots.Count; i++)
                {
                    MapPlace place = land.World.Spots[i];
                    if (visited.Contains(i) || place.Type == PlaceType.Cabin || place.Type == PlaceType.Start) continue;
                    double far = Far(place.X, place.Z);
                    if (far < least) (best, least) = (i, far);
                }
                if (best < 0) return false;
                visited.Add(best);
                MapPlace at = land.World.Spots[best];
                Go(at.X, at.Z);
                me.At += 20;
                bool cave = at.Type == PlaceType.Cave;
                Told(cave ? "entered" : "found", cave ? "cave" : at.Type.ToString(), at.X, at.Z);
                New("place " + best + " " + at.Type);
                foreach (Treasure one in land.Treasures.Where(t => t.Place == best))
                {
                    me.At += 8;
                    Keep(one.Item, 1);
                    string id = one.Id;
                    if (one.Item == "blueprint" && Blueprints.Next(State, at.Type) is Blueprint plan) State.Known.Add(id = plan.Id);
                    Told("found", id, at.X, at.Z);
                    New("find " + id);
                }
                if (cave)
                {
                    me.At += 40;
                    foreach ((int _, string what, MapPlace where) in land.Veins)
                        if (what == "find" && where.X == at.X && where.Z == at.Z && Blueprints.Next(State, PlaceType.Cave) is Blueprint found)
                        {
                            State.Known.Add(found.Id);
                            New("find " + found.Id);
                        }
                }
                return true;
            }

            /// <summary>The nearest thing of those wanted that is there now.</summary>
            private bool Gather(Dictionary<string, int> raw)
            {
                var grown = land.Grown(State.Day);
                double best = double.PositiveInfinity;
                string item = null;
                (int key, Grown thing) on = default;
                (int key, string kind, MapPlace cave) vein = default;
                bool wild = false;
                foreach (string want in raw.Keys)
                {
                    bool any = false;
                    if (Items.Of(want).Kind == ItemKind.Fish)
                    {
                        continue;
                    }
                    if (grown.TryGetValue(want, out var there))
                        foreach ((int key, Grown one) in there)
                        {
                            if (picked.TryGetValue(key, out int back) && State.Day < back) continue;
                            if (one.By == GrownBy.Axe && Have("axe") == 0 || one.By == GrownBy.Pick && Have("pick") == 0) continue;
                            any = true;
                            // Far from home counts too: it is all carried back.
                            double far = Far(one.X, one.Z) + .3 * Math.Sqrt((one.X - land.Cabin.X) * (one.X - land.Cabin.X) + (one.Z - land.Cabin.Z) * (one.Z - land.Cabin.Z));
                            if (far >= best) continue;
                            (best, item, on, wild) = (far, want, (key, one), true);
                        }
                    string what = want == "mush_glow" ? "glow" : want;
                    foreach ((int key, string kindOf, MapPlace cave) in land.Veins)
                    {
                        if (kindOf != what || !veins.There(key, State.Day) || what != "glow" && Have("pick") == 0) continue;
                        any = true;
                        double far = Far(cave.X, cave.Z);
                        if (far >= best) continue;
                        (best, item, vein, wild) = (far, want, (key, kindOf, cave), false);
                    }
                    if (!any) Waited[want] = (Waited.TryGetValue(want, out int n) ? n : 0) + 1;
                }
                if (item == null) return false;
                double from = me.At;
                int more = (int)Math.Floor(Perks.Yield(State, item) + random.NextDouble());
                if (wild)
                {
                    Go(on.thing.X, on.thing.Z);
                    me.At += Aim + on.thing.Times * (on.thing.By == GrownBy.Hand ? 1.4 : 3.6);
                    picked[on.key] = State.Day + Growth.Back(on.key);
                    Keep(item, on.thing.Count * on.thing.Times * more);
                }
                else
                {
                    Go(vein.cave.X, vein.cave.Z);
                    // In from the mouth and out again.
                    me.At += Aim + 3 * 3.6 + 30;
                    veins.Mine(vein.key, State.Day);
                    if (visited.Add(land.World.Spots.ToList().FindIndex(s => s.X == vein.cave.X && s.Z == vein.cave.Z)))
                    {
                        Told("entered", "cave", vein.cave.X, vein.cave.Z);
                        New("place cave");
                    }
                    Keep(item, more * CaveVeins.Gives(vein.kind));
                }
                Took[item] = (Took.TryGetValue(item, out double s) ? s : 0) + me.At - from;
                Done.Add((me.At, item, me.At - from));
                return true;
            }
        }

        private static string Minutes(double seconds) => seconds < 0 ? "never" : (seconds / 60).ToString("0");

        private static Run Once(Land land, int players, Kind kind)
        {
            var run = new Run(land, players, kind);
            run.Play(30 * 3600);
            return run;
        }

        /// <summary>
        /// Ten maps, two players, all three kinds: everybody comes to the end, and there is never long nothing new.
        /// Who only wanders is let off more lightly: over fifty maps their longest stretch is 34 minutes, the
        /// others' 20.
        /// </summary>
        [Test]
        public void TenMapsInFastMotion()
        {
            var wrong = new List<string>();
            int maps = int.Parse(Environment.GetEnvironmentVariable("WHOLE_MAPS") ?? "10");
            for (int seed = 1; seed <= maps; seed++)
            {
                var land = new Land(seed * 101);
                foreach (Kind kind in new[] { Kind.Follows, Kind.Wanders, Kind.Builds })
                {
                    Run run = Once(land, 2, kind);
                    if (run.End < 0 || run.Hole > (kind == Kind.Wanders ? 35 : 20) * 60)
                        wrong.Add($"map {seed * 101} {kind}: end {Minutes(run.End)}, nothing new for {Minutes(run.Hole)} minutes from {Minutes(run.HoleAt)}: {run.InHole}; water ahead {Goals.WaterAhead(land.World)}; " +
                            $"open {string.Join(" ", Goals.All.Where(g => g.Id != "all" && !Goals.IsDone(run.State, g)).Select(g => g.Id))}; " +
                            $"cards {string.Join(" ", Book.Cards.Where(c => !run.State.Built.Contains(c.Id)).Select(c => c.Id))}");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>For looking: WHOLE_MAPS=50 WHOLE_OUT=folder. One line per run, and a summary.</summary>
        [Test, Explicit]
        public void TableOfManyMaps()
        {
            int maps = int.Parse(Environment.GetEnvironmentVariable("WHOLE_MAPS") ?? "3");
            string folder = Environment.GetEnvironmentVariable("WHOLE_OUT") ?? Path.GetTempPath();
            var lines = new List<string>();
            var all = new List<(int players, Kind kind, Run run, int seed)>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int seed = 1; seed <= maps && watch.Elapsed.TotalSeconds < 540; seed++)
            {
                var land = new Land(seed * 101);
                foreach (int players in new[] { 1, 2, 4 })
                    foreach (Kind kind in new[] { Kind.Follows, Kind.Wanders, Kind.Builds })
                    {
                        Run run = Once(land, players, kind);
                        all.Add((players, kind, run, seed * 101));
                        lines.Add($"map {seed * 101} p{players} {kind}: room {Minutes(run.Room)} half {Minutes(run.Half)} end {Minutes(run.End)} day {run.State.Day}; " +
                            $"hole {Minutes(run.Hole)} from {Minutes(run.HoleAt)} before {run.HoleBefore} in it {run.InHole}; open {string.Join(" ", Goals.All.Where(g => g.Id != "all" && !Goals.IsDone(run.State, g)).Select(g => g.Id))} " +
                            $"| cards open {string.Join(" ", Book.Cards.Where(c => !run.State.Built.Contains(c.Id)).Select(c => c.Id))} " +
                            $"| short {string.Join(" ", run.Waited.OrderByDescending(w => w.Value).Take(4).Select(w => w.Key + ":" + w.Value))} " +
                            $"| took {string.Join(" ", run.Took.OrderByDescending(w => w.Value).Take(5).Select(w => w.Key + ":" + Minutes(w.Value)))} " +
                            $"| hundreds {string.Join(" ", Items.All.Where(i => run.State.Store.Count(i.Id) >= 100).Select(i => i.Id + ":" + run.State.Store.Count(i.Id)))}");
                        lines.Add("    " + string.Join(", ", run.News.Where(n => n.what.StartsWith("goal") || n.what.StartsWith("card")).Select(n => n.what.Substring(5) + " " + Minutes(n.at))));
                    }
            }
            var table = new List<string> { $"maps {all.Count / 9}" };
            foreach (var group in all.GroupBy(a => (a.players, a.kind)))
            {
                string Middle(Func<Run, double> of)
                {
                    var sorted = group.Select(g => of(g.run)).Select(v => v < 0 ? 1e9 : v).OrderBy(v => v).ToList();
                    double mid = sorted[sorted.Count / 2];
                    return Minutes(mid >= 1e9 ? -1 : mid);
                }
                table.Add($"p{group.Key.players} {group.Key.kind}: room {Middle(r => r.Room)} half {Middle(r => r.Half)} end {Middle(r => r.End)} hole {Middle(r => r.Hole)} " +
                    $"worst {Minutes(group.Max(g => g.run.Hole))} unfinished {group.Count(g => g.run.End < 0)} over15 {group.Count(g => g.run.Hole > 900)} " +
                    $"holes before {string.Join(" ", group.Where(g => g.run.Hole > 900).GroupBy(g => g.run.HoleBefore).OrderByDescending(g => g.Count()).Take(4).Select(g => g.Key + " x" + g.Count() + ";"))}");
            }
            File.WriteAllLines(Path.Combine(folder, "runs.txt"), lines);
            File.WriteAllLines(Path.Combine(folder, "table.txt"), table);
        }
    }
}
