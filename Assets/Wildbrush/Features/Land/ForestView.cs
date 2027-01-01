using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// The woods on foot, as models: trees in squares of 64 m out to the far fog, the larger things of the
    /// floor (bushes, rocks, logs, reeds) in squares of 32 m, grass and the small growth in squares of 16 m
    /// round the walker. Squares are made one at a time, the most wanted first, for at most
    /// <see cref="Budget"/> milliseconds a frame, a little beyond where their copies begin to grow in, so
    /// nothing appears. Where a plant stands is Scatter's word and stays; <see cref="ForestRules"/> says what
    /// it looks like, and adds what no saved game holds.
    /// </summary>
    internal sealed class ForestView
    {
        /// <summary>Milliseconds a frame for making squares. One already begun is finished.</summary>
        public const double Budget = 1.0;
        // The grids of what is added here; Scatter's own kinds are 1 to 8.
        private const int Ferns = 41, Moss = 42, Flowers = 43, ReedBed = 44, Lying = 45, Stones = Boulders.Grid, EdgeBush = 47, Tufts = 48;
        /// <summary>Tall tufts are drawn this far; beyond, the carpet of cards carries the picture alone.</summary>
        private const float TuftFar = 36f;
        private const float WoodStep = 8f;
        private const int WoodAcross = 7;

        private sealed class Ring
        {
            public readonly Instances Shown;
            /// <summary>The floor's tall grass, drawn apart: it is told to take the ground's colour.</summary>
            public Instances Grass;
            public readonly HashSet<Vector2Int> Made = new HashSet<Vector2Int>();
            public readonly float Cell, Far;

            public Ring(float cell, float far, float fade, float detail = 1f)
            {
                Cell = cell;
                Far = far;
                Shown = new Instances(cell) { Fade = fade, Detail = detail };
            }

            /// <summary>Squares are made this far out: before any copy of theirs can be seen.</summary>
            public float Fill => Far + Cell * .5f;

            public float Distance(Vector2Int key, Vector3 focus)
            {
                float dx = Mathf.Max(0f, Mathf.Max(key.x * Cell - focus.x, focus.x - (key.x + 1) * Cell));
                float dz = Mathf.Max(0f, Mathf.Max(key.y * Cell - focus.z, focus.z - (key.y + 1) * Cell));
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
        }

        private readonly Ring trees = new Ring(32f, ForestRules.TreeFar, ForestRules.TreeFade, 1.4f);
        private readonly Ring mid = new Ring(32f, ForestRules.MidFar, ForestRules.MidFade);
        private readonly Ring floor = new Ring(16f, ForestRules.FloorFar, ForestRules.FloorFade, .8f);
        private readonly List<Plant> plants = new List<Plant>(1024);
        private readonly List<Rock> rocks = new List<Rock>(128);
        private readonly List<Vector2Int> gone = new List<Vector2Int>();
        private readonly float[] wood = new float[WoodAcross * WoodAcross];
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Model[] tree = new Model[ForestRules.TreeNames.Length];
        private Model[] boulders, stones, ferns, bushes, lying, tallGrass;
        private Model shortGrass, reeds, moss, flowerTall, flowerSmall, bushBerry, bushLeafy;
        private bool named;
        private WorldData world;
        private ForestPath path;
        private readonly List<HouseFloor> houses = new List<HouseFloor>();
        private int places = -1;
        private readonly ForestLawn lawn = new ForestLawn();
        private float sweepAt;
        /// <summary>The square being made, a piece at a time; it counts as standing once all pieces are in.</summary>
        private Ring making;
        private Vector2Int makingAt;
        private int piece;

        /// <summary>Copies standing, copies drawn last frame and the draw calls they took.</summary>
        public int Count => trees.Shown.Count + mid.Shown.Count + floor.Shown.Count + floor.Grass.Count;
        public int Drawn => trees.Shown.Drawn + mid.Shown.Drawn + floor.Shown.Drawn + floor.Grass.Drawn;
        public int Calls => trees.Shown.Calls + mid.Shown.Calls + floor.Shown.Calls + floor.Grass.Calls;

        // Its finer level reaches to 15 m: where it gives way to the coarser one a tuft is too small to be seen changing.
        public ForestView()
        {
            floor.Grass = new Instances(floor.Cell) { Fade = ForestRules.FloorFade, Detail = .65f };
            trees.Shown.Finest = ForestRules.TreeFine;
            trees.Shown.LeftOut = ForestRules.Shaking;
        }

        /// <summary>
        /// The grass cards of one lawn as they stand on foot: none in the trodden middle of the way or under
        /// the cabin's boards, few deep under old trees.
        /// </summary>
        public void Carpet(List<Plant> grass)
        {
            int kept = 0;
            for (int i = 0; i < grass.Count; i++)
            {
                Plant p = grass[i];
                float keep = ForestRules.Carpet(ForestRules.Wood(world, p.X, p.Z), path.Distance(p.X, p.Z));
                if (ForestRules.Unit(p.Id, 8) >= keep || ForestRules.Roofed(houses, p.X, p.Z) || Bare(p.X, p.Z)) continue;
                grass[kept++] = p;
            }
            grass.RemoveRange(kept, grass.Count - kept);
        }

        private bool Bare(float x, float z)
        {
            foreach ((float X, float Z) spot in world.Trodden)
                if ((x - spot.X) * (x - spot.X) + (z - spot.Z) * (z - spot.Z) < .8f)
                    return true;
            return false;
        }

        private int felledSeen;

        /// <summary>
        /// A tree came down: what <see cref="Touch(Area)"/> took down round it stands again in this same frame,
        /// so that the woods do not blink.
        /// </summary>
        private void Anew(Vector3 focus)
        {
            felledSeen = world.FelledTurn;
            Area area = world.FelledArea;
            // Many trees changed across the map (load, morning, end): let the frame budget rebuild them.
            if (area.Empty || area.MaxX - area.MinX > 64f || area.MaxZ - area.MinZ > 64f) return;
            if (making != null) GiveUp();
            Anew(trees, focus, 2f * WoodStep);
            Anew(mid, focus, 4f);
            Anew(floor, focus, 4f);
        }

        private void Anew(Ring ring, Vector3 focus, float spill)
        {
            Area area = world.FelledArea;
            Vector2Int from = ring.Shown.Key(area.MinX - spill, area.MinZ - spill), to = ring.Shown.Key(area.MaxX + spill, area.MaxZ + spill);
            for (int z = from.y; z <= to.y; z++)
            for (int x = from.x; x <= to.x; x++)
            {
                var key = new Vector2Int(x, z);
                // Far ones can take their time.
                if (ring.Made.Contains(key) || ring.Distance(key, focus) > 80f) continue;
                making = ring;
                makingAt = key;
                piece = 0;
                while (making != null) Step(focus);
            }
        }

        public void Load(WorldData next)
        {
            world = next;
            // The models are asked for again: the look of this world may want others.
            named = false;
            felledSeen = next.FelledTurn;
            Places();
            Clear(trees);
            Clear(mid);
            Clear(floor);
            lawn.Clear();
        }

        /// <summary>Clumps of the near lawn and the triangles they are drawn with.</summary>
        public int LawnCells => lawn.Cells;
        public int LawnTriangles => lawn.Triangles;

        /// <summary>The way and the cabins, from the places of the map as they now are.</summary>
        private void Places()
        {
            places = world.Spots.Count * 64 + world.Cabins.Count;
            path = ForestPath.Of(world);
            ForestRules.Houses(world, houses);
        }

        private void Clear(Ring ring)
        {
            if (making == ring) making = null;
            ring.Made.Clear();
            ring.Shown.Clear();
            ring.Grass?.Clear();
        }

        /// <summary>Something here was painted: its squares are made again.</summary>
        public void Touch(Area area)
        {
            Touch(trees, area, 2f * WoodStep);
            Touch(mid, area, 4f);
            Touch(floor, area, 4f);
            lawn.Clear();
        }

        private void Touch(Ring ring, Area area, float spill)
        {
            Vector2Int from = ring.Shown.Key(area.MinX - spill, area.MinZ - spill), to = ring.Shown.Key(area.MaxX + spill, area.MaxZ + spill);
            if (making == ring && makingAt.x >= from.x && makingAt.x <= to.x && makingAt.y >= from.y && makingAt.y <= to.y) GiveUp();
            if (ring.Made.Count == 0) return;
            for (int z = from.y; z <= to.y; z++)
            for (int x = from.x; x <= to.x; x++)
            {
                var key = new Vector2Int(x, z);
                if (!ring.Made.Remove(key)) continue;
                ring.Shown.Remove(key);
                ring.Grass?.Remove(key);
            }
        }

        /// <summary>Do the trees of this whole square stand as models? Then its painted cards may go.</summary>
        public bool TreesStand(float x0, float z0, float size) => Stand(trees, x0, z0, size);

        public bool FloorStands(float x0, float z0, float size) => Stand(mid, x0, z0, size);

        private static bool Stand(Ring ring, float x0, float z0, float size)
        {
            Vector2Int from = ring.Shown.Key(x0, z0), to = ring.Shown.Key(x0 + size - .01f, z0 + size - .01f);
            for (int z = from.y; z <= to.y; z++)
            for (int x = from.x; x <= to.x; x++)
                if (!ring.Made.Contains(new Vector2Int(x, z)))
                    return false;
            return true;
        }

        /// <summary>Once a frame on foot: make what is wanted, let go what is left behind, draw.</summary>
        public void Tick(Vector3 focus, Camera camera, bool all)
        {
            if (!named) Name();
            // A map maker may put its places down after the world was shown: the floor is then made again.
            if (places != world.Spots.Count * 64 + world.Cabins.Count)
            {
                Places();
                Clear(mid);
                Clear(floor);
                lawn.Clear();
            }
            if (felledSeen != world.FelledTurn) Anew(focus);
            double until = all ? double.MaxValue : clock.Elapsed.TotalMilliseconds + Budget;
            long from = LandCost.Start();
            while (Step(focus) && clock.Elapsed.TotalMilliseconds < until) { }
            LandCost.Stop("land: forest squares", from);
            if (Time.time >= sweepAt || all)
            {
                sweepAt = Time.time + .5f;
                Sweep(trees, focus);
                Sweep(mid, focus);
                Sweep(floor, focus);
            }
            // In the open the far fog of the hour ends the woods; in a cave the dark does, a few steps from the
            // eye, so of the woods only what shows in the mouth is sent, and nothing from deeper in.
            if (calm != GrassTrail.On)
            {
                calm = GrassTrail.On;
                if (making == floor) GiveUp();
                Clear(floor);
            }
            trees.Shown.Veil = mid.Shown.Veil = floor.Shown.Veil = floor.Grass.Veil = AirSeen.Reach(camera);
            from = LandCost.Start();
            trees.Shown.Draw(camera);
            mid.Shown.Draw(camera);
            floor.Shown.Draw(camera);
            floor.Grass.Draw(camera);
            LandCost.Stop("land: forest draw", from);
            lawn.Tick(world, path, houses, focus, camera, all);
        }

        private void Name()
        {
            named = true;
            for (int i = 0; i < tree.Length; i++) tree[i] = Models.Get(ForestRules.TreeNames[i]);
            // Broken and fallen pines give wood: Adventure/Play/Gathering lays them, an old one stands here instead.
            tree[(int)ForestTree.PineBroken] = tree[(int)ForestTree.PineFallen] = null;
            // A tree whose model is not there yet stands as an old pine.
            for (int i = 0; i < tree.Length; i++) tree[i] ??= tree[0] ?? tree[1] ?? tree[2];
            boulders = Some("BoulderA", "BoulderB", "BoulderC");
            stones = Some("RockMossyA", "RockMossyB", "RockMossyC", "RockFlat", "RockSlab", "RockPile");
            ferns = Some("FernA", "FernB");
            lying = Some("BranchesFallen", "RootArch", "BranchesFallen", "Stump");
            tallGrass = Some("GrassTallA", "GrassTallB", "GrassTallC");
            shortGrass = Models.Get("GrassShort");
            reeds = Models.Get("Reeds");
            moss = Models.Get("MossPatch");
            flowerTall = Models.Get("FlowerTall");
            flowerSmall = Models.Get("FlowerSmall");
            bushBerry = Models.Get("BushBerry");
            bushLeafy = Models.Get("BushLeafy");
            bushes = Some("BushLeafy", "BushBerry", "BushLeafy");
            // Model.shader: 1 stands in the ground's colour and lightens upwards, 2 keeps its own colour above its foot.
            floor.Grass.Props = new MaterialPropertyBlock();
            floor.Grass.Props.SetFloat("_Floor", 1f);
            floor.Shown.Props = new MaterialPropertyBlock();
            floor.Shown.Props.SetFloat("_Floor", 2f);
        }

        /// <summary>Those of the names that have a model.</summary>
        private static Model[] Some(params string[] names)
        {
            var found = new List<Model>();
            foreach (string name in names)
                if (Models.Get(name) is Model model)
                    found.Add(model);
            return found.ToArray();
        }

        private static Model Of(Model[] some, float r) => some.Length == 0 ? null : some[Mathf.Min(some.Length - 1, (int)(r * some.Length))];

        /// <summary>One piece of one square, the most wanted; false when all stand.</summary>
        private bool Step(Vector3 focus)
        {
            if (making == null)
            {
                Ring best = null;
                Vector2Int at = default;
                float least = 1f;
                Wanted(floor, focus, ref best, ref at, ref least);
                Wanted(mid, focus, ref best, ref at, ref least);
                Wanted(trees, focus, ref best, ref at, ref least);
                if (best == null) return false;
                making = best;
                makingAt = at;
                piece = 0;
            }
            float x0 = makingAt.x * making.Cell, z0 = makingAt.y * making.Cell;
            long from = LandCost.Start();
            bool done = making == trees ? Trees(makingAt, x0, z0, piece) : making == mid ? Mid(makingAt, x0, z0, piece) : Floor(makingAt, x0, z0, piece);
            LandCost.Stop(making == trees ? "land: forest trees" : making == mid ? "land: forest mid" : "land: forest floor", from);
            piece++;
            if (!done) return true;
            making.Made.Add(makingAt);
            making = null;
            return true;
        }

        /// <summary>The square half made is taken down again.</summary>
        private void GiveUp()
        {
            making.Shown.Remove(makingAt);
            making.Grass?.Remove(makingAt);
            making = null;
        }

        private void Wanted(Ring ring, Vector3 focus, ref Ring best, ref Vector2Int at, ref float least)
        {
            // Nothing grows beyond the far woods.
            float edge = world.Half + 128f, fill = ring.Fill;
            Vector2Int from = ring.Shown.Key(Mathf.Max(focus.x - fill, -edge), Mathf.Max(focus.z - fill, -edge));
            Vector2Int to = ring.Shown.Key(Mathf.Min(focus.x + fill, edge - .01f), Mathf.Min(focus.z + fill, edge - .01f));
            for (int z = from.y; z <= to.y; z++)
            for (int x = from.x; x <= to.x; x++)
            {
                var key = new Vector2Int(x, z);
                float want = ring.Distance(key, focus) / fill;
                if (want >= least || ring.Made.Contains(key)) continue;
                least = want;
                best = ring;
                at = key;
            }
        }

        private void Sweep(Ring ring, Vector3 focus)
        {
            gone.Clear();
            float far = ring.Fill + ring.Cell * 1.5f;
            if (making == ring && ring.Distance(makingAt, focus) > far) GiveUp();
            foreach (Vector2Int key in ring.Made)
                if (ring.Distance(key, focus) > far)
                    gone.Add(key);
            for (int i = 0; i < gone.Count; i++)
            {
                ring.Made.Remove(gone[i]);
                ring.Shown.Remove(gone[i]);
                ring.Grass?.Remove(gone[i]);
            }
        }

        // ---- trees ----

        // Each square's pieces, in this order: the copies are added as they always were. True with the last one.
        private bool Trees(Vector2Int key, float x0, float z0, int step)
        {
            if (step == 0)
            {
                plants.Clear();
                Scatter.Trees(world, x0, z0, trees.Cell, plants);
                Scatter.FarTrees(world, x0, z0, trees.Cell, plants);
                Staged?.Invoke(x0, z0, trees.Cell, plants);
                if (plants.Count > 0) Woods(x0, z0);
                return false;
            }
            if (step == 2)
            {
                // The one big rock of each group of stones is seen from as far as the trees round it.
                Sow(trees, key, x0, z0, Stones, Boulders.Apart);
                return true;
            }
            for (int i = 0; i < plants.Count; i++)
            {
                Plant p = plants[i];
                float edge = EdgeAt(p.X - x0, p.Z - z0);
                // By the water stand the light trees.
                if (world.Sample(Layer.Water, p.X, p.Z) > 30f) edge = Mathf.Max(edge, .8f);
                ForestTree look = ForestRules.Tree(p.Look, p.Height, edge, p.Id);
                Model model = tree[(int)look];
                if (model == null) continue;
                Vector3 size = model.Bounds.size;
                float scale = ForestRules.Tall(look, p.Height, edge, p.Id) / Mathf.Max(.5f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
                trees.Shown.Add(key, model, new Vector3(p.X, p.Y, p.Z), ForestRules.Unit(p.Id, 6) * 360f, scale, ForestRules.TreeReach(look, p.Id));
            }
            return false;
        }

        /// <summary>How thick the woods are, every 8 m of this square and one step beyond, so that the squares agree at their edges.</summary>
        private void Woods(float x0, float z0)
        {
            for (int j = 0; j < WoodAcross; j++)
            for (int i = 0; i < WoodAcross; i++)
                wood[j * WoodAcross + i] = ForestRules.Wood(world, x0 + (i - 1) * WoodStep, z0 + (j - 1) * WoodStep);
        }

        private float EdgeAt(float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(x / WoodStep) + 1, 1, WoodAcross - 2), j = Mathf.Clamp(Mathf.RoundToInt(z / WoodStep) + 1, 1, WoodAcross - 2);
            float least = 1f;
            for (int b = j - 1; b <= j + 1; b++)
            for (int a = i - 1; a <= i + 1; a++)
                least = Mathf.Min(least, wood[b * WoodAcross + a]);
            return ForestRules.Edge(least);
        }

        // ---- the larger things of the floor ----

        private bool Mid(Vector2Int key, float x0, float z0, int step)
        {
            switch (step)
            {
                case 0:
                    plants.Clear();
                    Scatter.Plants(world, x0, z0, mid.Cell, plants);
                    return false;
                case 1:
                    MidPlants(key);
                    return false;
                case 2:
                    MidRocks(key, x0, z0);
                    return false;
                case 3:
                    Sow(mid, key, x0, z0, Lying, 11f);
                    Sow(mid, key, x0, z0, Stones, Boulders.Apart);
                    return false;
                case 4:
                    Sow(mid, key, x0, z0, EdgeBush, 6f);
                    Sow(mid, key, x0, z0, Moss, 4.5f);
                    return false;
                default:
                    if (Shallow(x0, z0, mid.Cell)) Sow(mid, key, x0, z0, ReedBed, 1.6f);
                    return true;
            }
        }

        /// <summary>
        /// For staged pictures: what of the floor (never a tree) is left out, by its place and model. Set it before
        /// the squares are made, or touch the land after.
        /// </summary>
        public static System.Func<float, float, string, bool> Cleared;

        /// <summary>For a staged picture that sets its own trees: changes those of one square (corner and side).</summary>
        public static System.Action<float, float, float, List<Plant>> Staged;

        private static bool Hidden(float x, float z, Model model) => Cleared != null && model != null && Cleared(x, z, model.Name);

        private void MidPlants(Vector2Int key)
        {
            for (int i = 0; i < plants.Count; i++)
            {
                Plant p = plants[i];
                if (ForestRules.Unit(p.Id, 7) >= ForestRules.Open(world, path, p.X, p.Z)) continue;
                Model model;
                float reach = mid.Far;
                switch (p.Kind)
                {
                    case PlantKind.Bush:
                        if (Hidden(p.X, p.Z, bushLeafy)) continue;
                        Thicket(key, p.Id, p.X, p.Z, p.Look == 0 ? bushBerry ?? bushLeafy : bushLeafy ?? bushBerry);
                        continue;
                    case PlantKind.Fern:
                        model = Of(ferns, p.Look * .5f + .1f);
                        reach = 80f;
                        break;
                    case PlantKind.Flower:
                        model = p.Height > .62f ? flowerTall ?? flowerSmall : flowerSmall ?? flowerTall;
                        reach = 60f;
                        break;
                    default: continue;
                }
                if (model == null || Hidden(p.X, p.Z, model)) continue;
                float scale = Mathf.Clamp(p.Height / Mathf.Max(.1f, model.Bounds.size.y), .6f, 2.4f);
                mid.Shown.Add(key, model, new Vector3(p.X, p.Y, p.Z), ForestRules.Unit(p.Id, 6) * 360f, scale, reach);
            }
        }

        private void MidRocks(Vector2Int key, float x0, float z0)
        {
            rocks.Clear();
            Scatter.Rocks(world, x0, z0, mid.Cell, rocks);
            for (int i = 0; i < rocks.Count; i++)
            {
                Rock rock = rocks[i];
                if (rock.Sx >= KindRules.BigRockMin && boulders.Length > 0)
                {
                    if (Boulders.Painted(world, path, rock, out Boulder one))
                        mid.Shown.Add(key, boulders[Mathf.Min(one.Look, boulders.Length - 1)], new Vector3(one.X, one.Y, one.Z), one.Yaw, one.Scale, mid.Far);
                    continue;
                }
                long id = ForestRules.SpotId(Stones, Mathf.RoundToInt(rock.X * 8f), Mathf.RoundToInt(rock.Z * 8f));
                Model model = Of(stones, ForestRules.Unit(id, 2));
                if (model == null || ForestRules.Open(world, path, rock.X, rock.Z) < .5f) continue;
                float wide = Mathf.Max(model.Bounds.size.x, model.Bounds.size.z);
                float scale = Mathf.Clamp(rock.Sx / Mathf.Max(.1f, wide), .4f, 4f), yaw = rock.Turn * Mathf.Rad2Deg;
                // Scatter lifts its own stones by a little of their height; a model stands on its foot.
                float foot = Mathf.Min(rock.Y - rock.Sy * .12f, Settled(model, rock.X, rock.Z, yaw, scale));
                mid.Shown.Add(key, model, new Vector3(rock.X, foot - .06f * scale, rock.Z), yaw, scale, mid.Far);
            }
        }

        /// <summary>Is there a shore in this square? Looked at in nine places.</summary>
        private bool Shallow(float x0, float z0, float size)
        {
            bool wet = false, dry = false;
            for (int j = 0; j <= 2; j++)
            for (int i = 0; i <= 2; i++)
            {
                float h = world.Height(x0 + i * size * .5f, z0 + j * size * .5f);
                wet |= h < WorldData.WaterLevel + .3f;
                dry |= h > WorldData.WaterLevel - .6f;
            }
            return wet && dry;
        }

        // ---- grass and the small growth ----

        // The carpet itself is the painted lawns (WorldView.Grass, ForestView.Carpet); here stands what rises out of it.
        /// <summary>The floor was sown for the PC's calm meadow (<see cref="GrassTrail.On"/>).</summary>
        private bool calm;

        /// <summary>
        /// On the PC's meadow the big-leaved plants and the flowers stand in clusters, about half as many in all:
        /// most of the spots inside a cluster, hardly any between.
        /// </summary>
        private bool Clustered(long id, float x, float z) =>
            !calm || ForestRules.Unit(id, 9) < (Noise.Value(x * .085f + world.Seed % 41, z * .085f + 5f) > .55f ? .85f : .08f);

        private bool Floor(Vector2Int key, float x0, float z0, int step)
        {
            if (step == 0) Sow(floor, key, x0, z0, Tufts, 3.4f);
            else if (step == 1) Sow(floor, key, x0, z0, Ferns, 3.2f);
            else Sow(floor, key, x0, z0, Flowers, 7f);
            return step >= 2;
        }

        // ---- what no saved game holds ----

        /// <summary>The spots of one of this file's own grids whose square of the grid begins inside the cell.</summary>
        private void Sow(Ring ring, Vector2Int key, float x0, float z0, int kind, float gap)
        {
            int fromX = Mathf.CeilToInt(x0 / gap), toX = Mathf.CeilToInt((x0 + ring.Cell) / gap);
            int fromZ = Mathf.CeilToInt(z0 / gap), toZ = Mathf.CeilToInt((z0 + ring.Cell) / gap);
            for (int gz = fromZ; gz < toZ; gz++)
            for (int gx = fromX; gx < toX; gx++)
            {
                long id = ForestRules.SpotId(kind, gx, gz);
                ForestRules.SpotAt(world.Seed, id, gx, gz, gap, out float x, out float z);
                if (Mathf.Abs(x) > world.WalkRadius || Mathf.Abs(z) > world.WalkRadius) continue;
                float chance = ForestRules.Unit(id, 1);
                switch (kind)
                {
                    case Tufts:
                        if (chance < ForestRules.Tufts(ForestRules.Wood(world, x, z), world.Sample(Layer.Water, x, z) > 20f) && Clustered(id, x, z)) Tuft(key, id, x, z);
                        break;
                    case Ferns:
                        if (chance < .6f * Mathf.Min(1f, ForestRules.Wood(world, x, z) * 2.5f) && Clustered(id, x, z)) Bunch(ring, key, id, x, z);
                        break;
                    case Moss:
                        // Deep under old trees, where the carpet of grass gives way.
                        if (chance < .7f * Mathf.InverseLerp(.3f, .7f, ForestRules.Wood(world, x, z))) Stand(ring, key, id, x, z, moss, .8f, 1.7f, 1f, 50f);
                        break;
                    case Flowers:
                    {
                        // In the open, and most of them where the clearing meets its first trees.
                        float thick = ForestRules.Wood(world, x, z);
                        if (thick < .3f && chance < .2f + .35f * Mathf.InverseLerp(.02f, .12f, thick) && Clustered(id, x, z)) Posy(ring, key, id, x, z);
                        break;
                    }
                    case ReedBed:
                        if (chance < .7f) Reed(ring, key, id, x, z);
                        break;
                    case Lying:
                        if (chance < .04f + .26f * ForestRules.Wood(world, x, z)) Stand(ring, key, id, x, z, Of(lying, ForestRules.Unit(id, 2)), .8f, 1.3f, .9f, heavy: true);
                        break;
                    case EdgeBush:
                    {
                        float thick = ForestRules.Wood(world, x, z);
                        if (thick > .08f && thick < .5f && chance < .3f && path.Distance(x, z) > 6f) Thicket(key, id, x, z, Of(bushes, ForestRules.Unit(id, 2)));
                        break;
                    }
                    case Stones:
                        if (chance < Boulders.Share) Group(ring, key, id, x, z);
                        break;
                }
            }
        }

        /// <summary>The height a stone or a stump belongs at, so that on a slope no side of it hangs in the air.</summary>
        private float Settled(Model model, float x, float z, float yaw, float scale) =>
            ForestRules.Foot(world, x, z, yaw, model.Bounds.size.x * .45f * scale, model.Bounds.size.z * .45f * scale);

        /// <summary>What is long lies across a slope, as it came to rest there; on even ground just as it fell.</summary>
        private float Resting(Model model, float x, float z, float yaw)
        {
            float gx = (world.Height(x + 1f, z) - world.Height(x - 1f, z)) * .5f, gz = (world.Height(x, z + 1f) - world.Height(x, z - 1f)) * .5f;
            if (gx * gx + gz * gz < .15f * .15f) return yaw;
            float across = model.Bounds.size.x > model.Bounds.size.z ? Mathf.Atan2(-gx, -gz) : Mathf.Atan2(-gz, gx);
            return across * Mathf.Rad2Deg + yaw % 30f - 15f + (yaw > 180f ? 180f : 0f);
        }

        /// <summary>One thing on dry ground, unless the way or a place of people wants the ground free.</summary>
        private void Stand(Ring ring, Vector2Int key, long id, float x, float z, Model model, float small, float large, float least, float reach = 0f,
            bool heavy = false)
        {
            if (model == null || ForestRules.Roofed(houses, x, z) || Hidden(x, z, model)) return;
            float open = ForestRules.Open(world, path, x, z);
            if (open < least && ForestRules.Unit(id, 7) >= open) return;
            float y = world.Height(x, z);
            if (y < WorldData.WaterLevel + .08f) return;
            float scale = Mathf.Lerp(small, large, ForestRules.Unit(id, 4)), yaw = ForestRules.Unit(id, 6) * 360f;
            if (heavy)
            {
                yaw = Resting(model, x, z, yaw);
                y = Settled(model, x, z, yaw, scale);
            }
            ring.Shown.Add(key, model, new Vector3(x, y - .04f * scale, z), yaw, scale, reach > 0f ? reach : ring.Far);
        }

        /// <summary>Tall grass stands in groups of five to nine, knee-high at most, never one alone.</summary>
        private void Tuft(Vector2Int key, long id, float x, float z)
        {
            int n = 5 + (int)(ForestRules.Unit(id, 2) * 5f);
            for (int i = 0; i < n; i++)
            {
                long one = id + (i + 1) * 7919L;
                float turn = ForestRules.Unit(id, 20 + i) * Mathf.PI * 2f, far = .15f + ForestRules.Unit(id, 40 + i) * 1.05f;
                float px = x + Mathf.Sin(turn) * far, pz = z + Mathf.Cos(turn) * far;
                Model model = Of(tallGrass, ForestRules.Unit(one, 5)) ?? shortGrass;
                if (model == null || ForestRules.Roofed(houses, px, pz) || Hidden(px, pz, model)) continue;
                if (ForestRules.Unit(one, 7) >= ForestRules.Open(world, path, px, pz)) continue;
                float y = world.Height(px, pz);
                if (y < WorldData.WaterLevel + .05f) continue;
                float scale = Mathf.Clamp(ForestRules.TuftTall(one) / Mathf.Max(.05f, model.Bounds.size.y), .12f, 1.5f) * (calm ? .75f : 1f);
                floor.Grass.Add(key, model, new Vector3(px, y - .03f, pz), ForestRules.Unit(one, 6) * 360f, scale, TuftFar);
            }
        }

        /// <summary>
        /// A bush never stands alone: three or four of them close together, a third sunk into the grass, so
        /// that their thin sticks stay hidden and their leaves make one mass.
        /// </summary>
        private void Thicket(Vector2Int key, long id, float x, float z, Model model)
        {
            if (model == null) return;
            int n = ForestRules.BushGroup(id);
            for (int i = 0; i < n; i++)
            {
                long one = id + (i + 1) * 7919L;
                float turn = (i + ForestRules.Unit(one, 20)) * Mathf.PI * 2f / n, far = i == 0 ? 0f : .28f + ForestRules.Unit(one, 40) * .22f;
                float px = x + Mathf.Sin(turn) * far, pz = z + Mathf.Cos(turn) * far;
                if (ForestRules.Roofed(houses, px, pz) || Hidden(px, pz, model) || ForestRules.Unit(one, 7) >= ForestRules.Open(world, path, px, pz)) continue;
                float y = world.Height(px, pz);
                if (y < WorldData.WaterLevel + .08f) continue;
                float scale = Mathf.Lerp(.95f, ForestRules.BushLargest, ForestRules.Unit(one, 4));
                float sunk = model.Bounds.size.y * scale * ForestRules.BushSunk;
                mid.Shown.Add(key, model, new Vector3(px, y - sunk, pz), ForestRules.Unit(one, 6) * 360f, scale, mid.Far);
            }
        }

        /// <summary>Ferns grow two to four together.</summary>
        private void Bunch(Ring ring, Vector2Int key, long id, float x, float z)
        {
            int n = 2 + (int)(ForestRules.Unit(id, 3) * 3f);
            for (int i = 0; i < n; i++)
            {
                long one = id + (i + 1) * 7919L;
                float turn = ForestRules.Unit(id, 20 + i) * Mathf.PI * 2f, far = .2f + ForestRules.Unit(id, 40 + i) * .9f;
                Stand(ring, key, one, x + Mathf.Sin(turn) * far, z + Mathf.Cos(turn) * far, Of(ferns, ForestRules.Unit(one, 2)), .65f, 1.15f, 1f);
            }
        }

        /// <summary>Flowers stand together, one kind to a group.</summary>
        private void Posy(Ring ring, Vector2Int key, long id, float x, float z)
        {
            Model model = ForestRules.Unit(id, 3) < .35f ? flowerTall ?? flowerSmall : flowerSmall ?? flowerTall;
            int n = 4 + (int)(ForestRules.Unit(id, 2) * 4f);
            for (int i = 0; i < n; i++)
            {
                float turn = ForestRules.Unit(id, 20 + i) * Mathf.PI * 2f, far = .25f + ForestRules.Unit(id, 40 + i) * 1.3f;
                Stand(ring, key, id + i * 7919L, x + Mathf.Sin(turn) * far, z + Mathf.Cos(turn) * far, model, .8f, 1.3f, 1f);
            }
        }

        /// <summary>Reeds stand in the shallows and on the wet rim.</summary>
        private void Reed(Ring ring, Vector2Int key, long id, float x, float z)
        {
            if (reeds == null || ForestRules.Open(world, path, x, z) < .6f) return;
            float y = world.Height(x, z);
            if (y < WorldData.WaterLevel - .4f || y > WorldData.WaterLevel + .12f) return;
            // In beds, not as a hem all the way round.
            if (Noise.Value(x * .09f + world.Seed % 37, z * .09f) < .45f) return;
            ring.Shown.Add(key, reeds, new Vector3(x, y - .05f, z), ForestRules.Unit(id, 6) * 360f, Mathf.Lerp(.8f, 1.35f, ForestRules.Unit(id, 4)), 110f);
        }

        /// <summary>Rocks lie in groups: one big one (drawn with the trees), smaller ones against it.</summary>
        private void Group(Ring ring, Vector2Int key, long id, float x, float z)
        {
            if (ring == trees)
            {
                // The walker goes round it by the same rule.
                if (!Boulders.At(world, path, id, x, z, out Boulder one)) return;
                Model big = Of(boulders, ForestRules.Unit(id, 2));
                float scale = one.Scale;
                if (big == null)
                {
                    // Until the boulders are made, a mossy rock grown large.
                    big = Of(stones, ForestRules.Unit(id, 2) * .49f);
                    if (big == null) return;
                    scale = Mathf.Lerp(3f, 5f, ForestRules.Unit(id, 4)) / Mathf.Max(.3f, Mathf.Max(big.Bounds.size.x, big.Bounds.size.z));
                }
                ring.Shown.Add(key, big, new Vector3(x, one.Y, z), one.Yaw, scale, 300f);
                return;
            }
            if (ForestRules.Open(world, path, x, z) < 1f || world.Height(x, z) < WorldData.WaterLevel + .1f) return;
            int n = 3 + (int)(ForestRules.Unit(id, 3) * 3f);
            for (int i = 0; i < n; i++)
            {
                float turn = ForestRules.Unit(id, 20 + i) * Mathf.PI * 2f, far = 2.2f + ForestRules.Unit(id, 40 + i) * 3f;
                long one = id + (i + 1) * 7919L;
                Stand(ring, key, one, x + Mathf.Sin(turn) * far, z + Mathf.Cos(turn) * far, Of(stones, ForestRules.Unit(one, 2)), .6f, 1.4f, 1f, heavy: true);
            }
        }
    }
}
