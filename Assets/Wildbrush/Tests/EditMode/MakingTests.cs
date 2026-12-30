using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>Worlds made from a code or a sentence.</summary>
    public sealed class MakingTests
    {
        [Test]
        public void AMadeWorldKeepsItsSeasonAndCodeThroughAFile()
        {
            WorldCode code = WorldCode.Of(WorldKind.Valley, 7);
            code.Season = CodeSeason.Winter;
            WorldData world = WorldMaker.Make(code);
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wildbrush-made-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                WorldStore.Save(world, path);
                WorldData read = WorldStore.Load(path);
                Assert.AreEqual(Season.Winter, read.Season);
                Assert.AreEqual(code.ToString(), read.MadeFrom);
                Assert.IsTrue(world.SameAs(read));
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        private static readonly WorldKind[] Kinds = (WorldKind[])Enum.GetValues(typeof(WorldKind));

        [Test]
        public void ACodeReadsBackAsItWasWritten()
        {
            var random = new Random(1);
            T Any<T>() where T : Enum
            {
                Array all = Enum.GetValues(typeof(T));
                return (T)all.GetValue(random.Next(all.Length));
            }
            for (int i = 0; i < 2000; i++)
            {
                var code = WorldCode.Of(Any<WorldKind>(), random.Next(WorldCode.Seeds));
                if (i % 2 == 1)
                {
                    code.Season = Any<CodeSeason>(); code.Time = Any<CodeTime>(); code.Trees = Any<Amount>();
                    code.Flowers = Any<Amount>(); code.Rocks = Any<Amount>(); code.Lakes = Any<Amount>(); code.Hills = Any<Hills>();
                    code.LakeSize = Any<LakeSize>(); code.River = Any<Choice>(); code.Lighthouse = Any<Choice>();
                    code.Cabin = Any<CabinCount>(); code.LakePlace = Any<Place>(); code.CabinPlace = Any<Place>();
                    code.LighthousePlace = Any<Place>(); code.HillPlace = Any<Place>(); code.Sea = Any<Side>();
                    code.Shape = Any<IslandShape>();
                }
                string text = code.ToString();
                Assert.That(WorldCode.TryParse(text.ToUpperInvariant().Replace('-', ' '), out WorldCode read), Is.True, text);
                Assert.That(read, Is.EqualTo(code), text);
                Assert.That(read.Seed, Is.EqualTo(code.Seed));
                Assert.That(read.Sea, Is.EqualTo(code.Sea));
                Assert.That(text.Length, Is.LessThan(70));
            }
        }

        [Test]
        public void TheWordsOfCodesStayAsTheyAre()
        {
            Assert.That(WorldCode.Words.Count, Is.EqualTo(256));
            Assert.That(new HashSet<string>(WorldCode.Words).Count, Is.EqualTo(256));
            Assert.That(WorldCode.Of(WorldKind.Island, 4821).ToString(), Is.EqualTo("alder-acorn-4821"));
            foreach (string bad in new[] { "", "fern", "fern-lantern", "fern-lantern-48", "xyzzy-lantern-4821", "fern-lantern-48a1" })
                Assert.That(WorldCode.TryParse(bad, out _), Is.False, bad);
        }

        [Test]
        public void TheSameCodeMakesTheSameWorld()
        {
            foreach (WorldKind kind in Kinds)
            {
                var code = WorldCode.Of(kind, 77);
                WorldData a = WorldMaker.Make(code), b = WorldMaker.Make(code);
                Assert.That(a.SameAs(b), Is.True, kind.ToString());
                Assert.That(Fingerprint(a), Is.EqualTo(Fingerprint(b)));
                Assert.That(Fingerprint(WorldMaker.Make(WorldCode.Of(kind, 78))), Is.Not.EqualTo(Fingerprint(a)));
            }
        }

        [Test]
        public void ItIsMadeInStepsThatOnlyGoForward()
        {
            var made = new Made();
            float last = 0f;
            int steps = 0;
            foreach (float done in WorldMaker.Steps(WorldCode.Of(WorldKind.Valley, 5), made))
            {
                Assert.That(done, Is.GreaterThan(last));
                last = done;
                steps++;
            }
            Assert.That(last, Is.EqualTo(1f));
            Assert.That(steps, Is.GreaterThan(8));
            Assert.That(made.World.SameAs(WorldMaker.Make(made.Code)), Is.True);
        }

        /// <summary>A code means this world for ever. If a rule of the maker changes, people's codes change too.</summary>
        [Test]
        public void FrozenWorldOfEachKind()
        {
            var found = new List<string>();
            foreach (WorldKind kind in Kinds) found.Add(kind + " " + Fingerprint(WorldMaker.Make(WorldCode.Of(kind, 4821))).ToString("X16"));
            string now = string.Join("; ", found);
            Assert.That(now == string.Join("; ", Frozen), Is.True, "the worlds are now: " + now);
        }

        private static readonly string[] Frozen =
        {
            "Valley 136319977F2E6D5F",
            "Island AE84EDFAAA653608",
            "Lakes 4E36EB8778FAD2B9",
            "Mountains E751599F641ECE1C",
            "Coast 7B68353EC5A968A5",
            "DeepWoods 000CA6990283C1E4",
            "Surprise 085733F0B4156133",
        };

        [Test]
        public void AMadeWorldSavesAndCanBePaintedOn()
        {
            WorldData world = WorldMaker.Make(WorldCode.Of(WorldKind.Coast, 3));
            string path = Path.Combine(Path.GetTempPath(), "made-" + Guid.NewGuid().ToString("N"));
            try
            {
                WorldStore.Save(world, path);
                Assert.That(WorldStore.Load(path).SameAs(world), Is.True);
            }
            finally
            {
                File.Delete(path);
            }
            WorldData before = world.Clone();
            var brush = new Painting(world);
            brush.Begin(Tool.Raise, 8f, 0f, 0f);
            brush.End();
            Assert.That(world.SameAs(before), Is.False);
            brush.Undo();
            Assert.That(world.SameAs(before), Is.True);
        }

        [Test]
        public void SettingsAreObeyed()
        {
            var code = WorldCode.Of(WorldKind.Valley, 11);
            code.Cabin = CabinCount.None;
            code.Trees = Amount.None;
            code.Lakes = Amount.None;
            code.River = Choice.No;
            code.Time = CodeTime.Night;
            WorldData bare = WorldMaker.Make(code);
            Assert.That(bare.Cabins, Is.Empty);
            Assert.That(bare.Find("forest"), Is.Null);
            Assert.That(Array.TrueForAll(bare.Maps[(int)Layer.Water], v => v == 0), Is.True);
            Assert.That(bare.Hour, Is.EqualTo(22.5f));

            code = WorldCode.Of(WorldKind.Valley, 11);
            code.Lighthouse = Choice.Yes;
            code.Cabin = CabinCount.Few;
            WorldData busy = WorldMaker.Make(code);
            Assert.That(busy.Things.Exists(t => t.Kind == ThingKind.Lighthouse), Is.True);
            Assert.That(busy.Cabins.Count, Is.EqualTo(3));
        }

        [Test]
        public void EveryPlaceCanBeReachedAndTheNumbersHold() => Survey(15, 1);

        [Test, Explicit("Minutes long, on three threads: tools/check.sh --only OverTwoHundredSeeds")]
        public void OverTwoHundredSeeds() => Survey(200, 3);

        private sealed class Range
        {
            public float Low = float.MaxValue, High = float.MinValue, Sum;
            public int Count;

            public void Add(float v)
            {
                Low = Math.Min(Low, v);
                High = Math.Max(High, v);
                Sum += v;
                Count++;
            }

            public override string ToString() => $"{Low:0.00}..{High:0.00}, mean {Sum / Count:0.00}";
        }

        /// <summary>What one made world measures, and what is wrong with it.</summary>
        private sealed class Result
        {
            public readonly List<string> Wrong = new List<string>();
            public float Land, Wood, Flat = -1f, Milliseconds;
            public bool Seen;
        }

        private static void Survey(int seeds, int threads)
        {
            var results = new Result[Kinds.Length * seeds];
            var options = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads };
            System.Threading.Tasks.Parallel.For(0, results.Length, options,
                i => results[i] = Measure(WorldCode.Of(Kinds[i / seeds], i % seeds * 104729 + 17)));

            var wrong = new List<string>();
            var numbers = new System.Text.StringBuilder();
            float spent = 0f, slowest = 0f;
            foreach (WorldKind kind in Kinds)
            {
                Range land = new Range(), water = new Range(), wood = new Range(), flat = new Range();
                int seen = 0;
                for (int seed = 0; seed < seeds; seed++)
                {
                    Result r = results[(int)kind * seeds + seed];
                    wrong.AddRange(r.Wrong);
                    land.Add(r.Land);
                    water.Add(1f - r.Land);
                    wood.Add(r.Wood);
                    if (r.Flat >= 0f) flat.Add(r.Flat);
                    if (r.Seen) seen++;
                    spent += r.Milliseconds;
                    slowest = Math.Max(slowest, r.Milliseconds);
                }
                numbers.AppendLine($"{kind}: land {land}; water {water}; wood {wood}; rise under cabin {flat} m; landmark seen {seen}/{seeds}");
                if (seen < seeds * 9 / 10) wrong.Add($"{kind}: landmark seen from the start in only {seen} of {seeds}");
            }
            float each = spent / results.Length;
            numbers.AppendLine($"{each:0} ms a world, the slowest {slowest:0} ms, {threads} at a time");
            string report = Environment.GetEnvironmentVariable("WM_NUMBERS");
            if (report != null) File.WriteAllText(report, numbers + string.Join("\n", wrong));
            Assert.That(each, Is.LessThan(1000f));
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong) + "\n" + numbers);
        }

        private static Result Measure(WorldCode code)
        {
            var result = new Result();
            var clock = Stopwatch.StartNew();
            Made made = WorldMaker.Build(code);
            result.Milliseconds = clock.ElapsedMilliseconds;
            WorldData world = made.World;
            var walk = new Walk(world, made.StartX, made.StartZ, false);
            // With a boat at hand, water is a way too.
            if (world.Things.Exists(t => t.Kind == ThingKind.Boat && walk.Near(t.X, t.Z, 25f)))
                walk = new Walk(world, made.StartX, made.StartZ, true);
            void Check(bool right, string what)
            {
                if (!right) result.Wrong.Add($"{code}: {what}");
            }

            int cells = 0, dry = 0, woods = 0;
            for (int z = -165; z <= 165; z += 3)
            for (int x = -165; x <= 165; x += 3)
            {
                if (x * x + z * z > 165 * 165) continue;
                cells++;
                if (world.Underwater(x, z)) continue;
                dry++;
                if (world.Sample("forest", x, z) > 128f) woods++;
            }
            float landShare = dry / (float)cells, woodShare = woods / (float)Math.Max(1, dry);
            result.Land = landShare;
            result.Wood = woodShare;
            Check(landShare > (made.Kind == WorldKind.Island ? .12f : .4f), "too little land " + landShare);
            if (made.Kind == WorldKind.DeepWoods) Check(woodShare > .5f, "too few trees " + woodShare);
            else Check(woodShare > .08f && woodShare < .75f, "trees " + woodShare);
            Check(made.Kind != WorldKind.Lakes || 1f - landShare > .04f, "no lakes to speak of");
            Check(made.Kind != WorldKind.Island && made.Kind != WorldKind.Coast || made.Lighthouse, "no lighthouse by the sea");

            Check(world.Cabins.Count == 1 || world.Cabins.Count == 2 && made.Sights.Exists(f => f.Kind == SightKind.Hermit), "cabins " + world.Cabins.Count);
            Check(made.Sights.Count >= 1 && made.Sights.Count <= 2, "finds " + made.Sights.Count);
            foreach (Sight f in made.Sights)
            {
                float away = (float)Math.Sqrt((f.X - made.StartX) * (f.X - made.StartX) + (f.Z - made.StartZ) * (f.Z - made.StartZ));
                Check(away >= 60f, f.Kind + " is next to the start");
                Check(walk.Near(f.X, f.Z, 20f), f.Kind + " cannot be reached");
                Check(world.Underwater(f.X, f.Z) == (f.Kind == SightKind.Boat), f.Kind + " is wet or dry, wrongly");
            }
            if (world.Cabins.Count >= 1)
            {
                Cabin c = world.Cabins[0];
                float low = float.MaxValue, high = float.MinValue;
                for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    float h = world.Height(c.X + i * 3.5f, c.Z + j * 3.5f);
                    low = Math.Min(low, h);
                    high = Math.Max(high, h);
                }
                result.Flat = high - low;
                Check(low > WorldData.WaterLevel + .25f, "cabin is wet");
                Check(high - low < 1.9f, "cabin is on a slope " + (high - low));
                Check(walk.Near(c.X, c.Z, 6f), "cabin cannot be reached");
                bool view = false;
                for (float far = 6f; far <= 70f && !view; far += 2f)
                for (int turn = 0; turn < 32 && !view; turn++)
                {
                    double a = turn * Math.PI / 16;
                    view = world.Underwater(c.X + (float)Math.Sin(a) * far, c.Z + (float)Math.Cos(a) * far);
                }
                Check(view, "no water near the cabin");
            }
            Check(!world.Underwater(made.StartX, made.StartZ), "the start is wet");
            Check(walk.Near(made.LandmarkX, made.LandmarkZ, 8f), "landmark cannot be reached");
            foreach (Thing t in world.Things)
                if (t.Kind == ThingKind.Boat)
                {
                    Check(world.Underwater(t.X, t.Z), "boat on land");
                    Check(walk.Near(t.X, t.Z, 25f), "boat cannot be reached");
                }
            result.Seen = Sees(world, made);
            return result;
        }

        private static bool Sees(WorldData world, Made made)
        {
            float eye = world.Height(made.StartX, made.StartZ) + 1.65f, top;
            if (made.Lighthouse)
            {
                Thing tower = world.Things.Find(t => t.Kind == ThingKind.Lighthouse);
                top = LighthousePlan.Base(world, tower) + LighthousePlan.Top + 1f;
            }
            else top = world.Height(made.LandmarkX, made.LandmarkZ) + 1.2f;
            float dx = made.LandmarkX - made.StartX, dz = made.LandmarkZ - made.StartZ, length = (float)Math.Sqrt(dx * dx + dz * dz);
            for (float s = 2f; s < length - 6f; s += 2f)
                if (world.Height(made.StartX + dx * s / length, made.StartZ + dz * s / length) > eye + (top - eye) * s / length)
                    return false;
            return true;
        }

        /// <summary>Where one can get to on foot, by the walker's own rules: no cliff's face, no deep water.</summary>
        private sealed class Walk
        {
            private const int R = 170, W = R * 2 + 1;
            private readonly bool[] reached = new bool[W * W];

            public Walk(WorldData world, float fromX, float fromZ, bool boat)
            {
                var height = new float[W * W];
                for (int i = 0; i < height.Length; i++) height[i] = float.NaN;
                float Height(int x, int z)
                {
                    int i = (z + R) * W + x + R;
                    if (float.IsNaN(height[i])) height[i] = world.Height(x, z);
                    return height[i];
                }
                var line = new Queue<(int x, int z)>();
                var start = ((int)Math.Round(fromX), (int)Math.Round(fromZ));
                reached[(start.Item2 + R) * W + start.Item1 + R] = true;
                line.Enqueue(start);
                while (line.Count > 0)
                {
                    var (x, z) = line.Dequeue();
                    float here = Height(x, z);
                    foreach (var (a, b) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                    {
                        if (a * a + b * b > 165 * 165 || reached[(b + R) * W + a + R]) continue;
                        float there = Height(a, b);
                        if (there - here > .6f && world.CliffAt(a, b) > .25f) continue;
                        if (!boat && there < WorldData.WaterLevel - 1.1f && there < here) continue;
                        reached[(b + R) * W + a + R] = true;
                        line.Enqueue((a, b));
                    }
                }
            }

            public bool Near(float x, float z, float within)
            {
                for (int b = (int)(z - within); b <= z + within; b++)
                for (int a = (int)(x - within); a <= x + within; a++)
                    if (Math.Abs(a) <= R && Math.Abs(b) <= R && (a - x) * (a - x) + (b - z) * (b - z) <= within * within && reached[(b + R) * W + a + R])
                        return true;
                return false;
            }
        }

        [Test]
        public void ASentenceBecomesSettings()
        {
            WorldWords.Reading read = WorldWords.Read("A foggy island with a lake in the middle and an old lighthouse");
            Assert.That(read.Code.Kind, Is.EqualTo(WorldKind.Island));
            Assert.That(read.Code.Lakes, Is.EqualTo(Amount.Few));
            Assert.That(read.Code.LakePlace, Is.EqualTo(Place.Middle));
            Assert.That(read.Code.Lighthouse, Is.EqualTo(Choice.Yes));
            Assert.That(read.Code.Time, Is.EqualTo(CodeTime.Dawn));
            Assert.That(read.Unused, Is.EqualTo(new[] { "old" }));
            Assert.That(read.Understood.Count, Is.EqualTo(5), string.Join("; ", read.Understood));

            read = WorldWords.Read("autumn mountains, many trees, a big lake on the left, no cabin, at sunset, with purple dragons");
            Assert.That(read.Code.Kind, Is.EqualTo(WorldKind.Mountains));
            Assert.That(read.Code.Season, Is.EqualTo(CodeSeason.Autumn));
            Assert.That(read.Code.Trees, Is.EqualTo(Amount.Many));
            Assert.That(read.Code.LakeSize, Is.EqualTo(LakeSize.Big));
            Assert.That(read.Code.LakePlace, Is.EqualTo(Place.West));
            Assert.That(read.Code.Cabin, Is.EqualTo(CabinCount.None));
            Assert.That(read.Code.Time, Is.EqualTo(CodeTime.Evening));
            Assert.That(read.Unused, Is.EqualTo(new[] { "purple", "dragons" }));

            read = WorldWords.Read("a northern lighthouse, few flowers and lots of lakes");
            Assert.That(read.Code.Kind, Is.EqualTo(WorldKind.Coast));
            Assert.That(read.Code.LighthousePlace, Is.EqualTo(Place.North));
            Assert.That(read.Code.Flowers, Is.EqualTo(Amount.Few));
            Assert.That(read.Code.Lakes, Is.EqualTo(Amount.Many));

            Assert.That(WorldWords.Read("deep woods with a small cabin in the north").Code.Kind, Is.EqualTo(WorldKind.DeepWoods));
            Assert.That(WorldWords.Read("").Code.Kind, Is.EqualTo(WorldKind.Surprise));
            Assert.That(WorldWords.Read("a quiet valley").Code, Is.EqualTo(WorldWords.Read("a quiet valley").Code));
        }

        [Test]
        public void IslandsDifferInShape()
        {
            foreach (IslandShape shape in (IslandShape[])Enum.GetValues(typeof(IslandShape)))
            {
                if (shape == IslandShape.Auto) continue;
                var code = WorldCode.Of(WorldKind.Island, 4);
                code.Shape = shape;
                WorldData world = WorldMaker.Make(code);
                if (shape == IslandShape.Isles || shape == IslandShape.Skerries) Assert.That(Pieces(world), Is.GreaterThan(1), shape.ToString());
                if (shape == IslandShape.Lagoon) Assert.That(world.Underwater(0f, 0f), Is.True, "a lagoon in the middle");
                if (shape == IslandShape.Round) Assert.That(Pieces(world), Is.EqualTo(1));
            }
            Assert.That(WorldWords.Read("islands").Code.Shape, Is.EqualTo(IslandShape.Isles));
            Assert.That(WorldWords.Read("a lagoon").Code.Shape, Is.EqualTo(IslandShape.Lagoon));
            Assert.That(WorldWords.Read("a lagoon").Code.Kind, Is.EqualTo(WorldKind.Island));
            Assert.That(WorldWords.Read("a sheltered bay").Code.Shape, Is.EqualTo(IslandShape.Crescent));
            Assert.That(WorldWords.Read("a coast with a bay").Code.Kind, Is.EqualTo(WorldKind.Coast));
        }

        /// <summary>Pieces of dry land of some size.</summary>
        private static int Pieces(WorldData world)
        {
            var seen = new HashSet<(int, int)>();
            int pieces = 0;
            for (int z = -160; z <= 160; z += 3)
            for (int x = -160; x <= 160; x += 3)
            {
                if (seen.Contains((x, z)) || world.Underwater(x, z)) continue;
                var line = new Stack<(int x, int z)>();
                line.Push((x, z));
                seen.Add((x, z));
                int size = 0;
                while (line.Count > 0)
                {
                    var (a, b) = line.Pop();
                    size++;
                    foreach (var (c, d) in new[] { (a + 3, b), (a - 3, b), (a, b + 3), (a, b - 3) })
                        if (Math.Abs(c) <= 165 && Math.Abs(d) <= 165 && !seen.Contains((c, d)) && !world.Underwater(c, d))
                        {
                            seen.Add((c, d));
                            line.Push((c, d));
                        }
                }
                if (size >= 6) pieces++;
            }
            return pieces;
        }

        [Test]
        public void ASentencesCodeMakesAWorld()
        {
            WorldWords.Reading read = WorldWords.Read("an island with a big lake in the middle and a lighthouse on the right");
            Made made = WorldMaker.Build(read.Code);
            Assert.That(made.World.Underwater(0f, 0f), Is.True, "the lake in the middle");
            Assert.That(made.LandmarkX, Is.GreaterThan(40f), "the lighthouse in the east");
        }

        private static ulong Fingerprint(WorldData world)
        {
            ulong h = 1469598103934665603UL;
            void Add(long v) => h = unchecked((h ^ (ulong)v) * 1099511628211UL);
            Add(world.Seed);
            Add((long)(world.Hour * 16f));
            foreach (short v in world.Land) Add(v);
            foreach (byte[] map in world.Maps)
                foreach (byte v in map)
                    Add(v);
            foreach (PaintLayer layer in world.Painted)
            {
                foreach (char c in layer.Id) Add(c);
                for (int i = 0; i < layer.Tiles.Length; i++)
                    if (layer.Tiles[i] != null)
                        foreach (byte v in layer.Tiles[i])
                            Add(v);
            }
            foreach (Cabin c in world.Cabins)
            {
                Add((long)(c.X * 4f));
                Add((long)(c.Z * 4f));
                Add((long)c.Yaw);
            }
            foreach (Thing t in world.Things)
            {
                Add((int)t.Kind);
                Add((long)(t.X * 4f));
                Add((long)(t.Z * 4f));
                Add((long)t.Yaw);
                Add((long)(t.Size * 4f));
                Add(t.Seed);
            }
            return h;
        }
    }
}
