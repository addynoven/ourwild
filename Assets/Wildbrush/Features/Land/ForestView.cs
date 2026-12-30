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
        public const double Budget = 1.5;
        // The grids of what is added here; Scatter's own kinds are 1 to 8.
        private const int Ferns = 41, Moss = 42, Flowers = 43, ReedBed = 44, Lying = 45, Stones = 46, EdgeBush = 47;
        private const float WoodStep = 8f;
        private const int WoodAcross = 7;

        private sealed class Ring
        {
            public readonly Instances Shown;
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
        private readonly Ring floor = new Ring(16f, ForestRules.FloorFar, ForestRules.FloorFade);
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
        private float sweepAt;

        /// <summary>Copies standing, copies drawn last frame and the draw calls they took.</summary>
        public int Count => trees.Shown.Count + mid.Shown.Count + floor.Shown.Count;
        public int Drawn => trees.Shown.Drawn + mid.Shown.Drawn + floor.Shown.Drawn;
        public int Calls => trees.Shown.Calls + mid.Shown.Calls + floor.Shown.Calls;

        public void Load(WorldData next)
        {
            world = next;
            path = ForestPath.Of(world);
            Clear(trees);
            Clear(mid);
            Clear(floor);
        }

        private static void Clear(Ring ring)
        {
            ring.Made.Clear();
            ring.Shown.Clear();
        }

        /// <summary>Something here was painted: its squares are made again.</summary>
        public void Touch(Area area)
        {
            Touch(trees, area, 2f * WoodStep);
            Touch(mid, area, 4f);
            Touch(floor, area, 4f);
        }

        private void Touch(Ring ring, Area area, float spill)
        {
            if (ring.Made.Count == 0) return;
            Vector2Int from = ring.Shown.Key(area.MinX - spill, area.MinZ - spill), to = ring.Shown.Key(area.MaxX + spill, area.MaxZ + spill);
            for (int z = from.y; z <= to.y; z++)
            for (int x = from.x; x <= to.x; x++)
            {
                var key = new Vector2Int(x, z);
                if (ring.Made.Remove(key)) ring.Shown.Remove(key);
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
            double until = all ? double.MaxValue : clock.Elapsed.TotalMilliseconds + Budget;
            while (Step(focus) && clock.Elapsed.TotalMilliseconds < until) { }
            if (Time.time >= sweepAt || all)
            {
                sweepAt = Time.time + .5f;
                Sweep(trees, focus);
                Sweep(mid, focus);
                Sweep(floor, focus);
            }
            trees.Shown.Draw(camera);
            mid.Shown.Draw(camera);
            floor.Shown.Draw(camera);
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

        /// <summary>One square, the most wanted; false when all stand.</summary>
        private bool Step(Vector3 focus)
        {
            Ring best = null;
            Vector2Int at = default;
            float least = 1f;
            Wanted(floor, focus, ref best, ref at, ref least);
            Wanted(mid, focus, ref best, ref at, ref least);
            Wanted(trees, focus, ref best, ref at, ref least);
            if (best == null) return false;
            best.Made.Add(at);
            float x0 = at.x * best.Cell, z0 = at.y * best.Cell;
            if (best == trees) Trees(at, x0, z0);
            else if (best == mid) Mid(at, x0, z0);
            else Floor(at, x0, z0);
            return true;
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
            foreach (Vector2Int key in ring.Made)
                if (ring.Distance(key, focus) > far)
                    gone.Add(key);
            for (int i = 0; i < gone.Count; i++)
            {
                ring.Made.Remove(gone[i]);
                ring.Shown.Remove(gone[i]);
            }
        }

        // ---- trees ----

        private void Trees(Vector2Int key, float x0, float z0)
        {
            plants.Clear();
            Scatter.Trees(world, x0, z0, trees.Cell, plants);
            Scatter.FarTrees(world, x0, z0, trees.Cell, plants);
            if (plants.Count > 0) Woods(x0, z0);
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
            // The one big rock of each group of stones is seen from as far as the trees round it.
            Sow(trees, key, x0, z0, Stones, 27f);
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

        private void Mid(Vector2Int key, float x0, float z0)
        {
            plants.Clear();
            Scatter.Plants(world, x0, z0, mid.Cell, plants);
            for (int i = 0; i < plants.Count; i++)
            {
                Plant p = plants[i];
                if (ForestRules.Unit(p.Id, 7) >= ForestRules.Open(world, path, p.X, p.Z)) continue;
                Model model;
                float reach = mid.Far;
                switch (p.Kind)
                {
                    case PlantKind.Bush: model = p.Look == 0 ? bushBerry ?? bushLeafy : bushLeafy ?? bushBerry; break;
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
                if (model == null) continue;
                float scale = Mathf.Clamp(p.Height / Mathf.Max(.1f, model.Bounds.size.y), .6f, 2.4f);
                mid.Shown.Add(key, model, new Vector3(p.X, p.Y, p.Z), ForestRules.Unit(p.Id, 6) * 360f, scale, reach);
            }

            rocks.Clear();
            Scatter.Rocks(world, x0, z0, mid.Cell, rocks);
            for (int i = 0; i < rocks.Count; i++)
            {
                Rock rock = rocks[i];
                long id = ForestRules.SpotId(Stones, Mathf.RoundToInt(rock.X * 8f), Mathf.RoundToInt(rock.Z * 8f));
                if (ForestRules.Open(world, path, rock.X, rock.Z) < .5f) continue;
                bool big = rock.Sx >= KindRules.BigRockMin && boulders.Length > 0;
                Model model = big ? Of(boulders, ForestRules.Unit(id, 2)) : Of(stones, ForestRules.Unit(id, 2));
                if (model == null) continue;
                float wide = Mathf.Max(model.Bounds.size.x, model.Bounds.size.z);
                float scale = Mathf.Clamp(rock.Sx / Mathf.Max(.1f, wide), .4f, 4f);
                // Scatter lifts its own boulders by a little of their height; a model stands on its foot.
                mid.Shown.Add(key, model, new Vector3(rock.X, rock.Y - rock.Sy * .12f - .06f * scale, rock.Z), rock.Turn * Mathf.Rad2Deg, scale, mid.Far);
            }

            Sow(mid, key, x0, z0, Lying, 11f);
            Sow(mid, key, x0, z0, Stones, 27f);
            Sow(mid, key, x0, z0, EdgeBush, 6f);
            if (Shallow(x0, z0, mid.Cell)) Sow(mid, key, x0, z0, ReedBed, 1.6f);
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

        private void Floor(Vector2Int key, float x0, float z0)
        {
            plants.Clear();
            Scatter.Grass(world, x0, z0, floor.Cell, plants);
            for (int i = 0; i < plants.Count; i++)
            {
                Plant p = plants[i];
                // A clump of blades is more than a painted card was: fewer of them cover the same ground.
                float pick = ForestRules.Unit(p.Id, 7);
                if (pick >= .5f) continue;
                if (pick * 2f >= ForestRules.Open(world, path, p.X, p.Z)) continue;
                float thick = ForestRules.Wood(world, p.X, p.Z);
                // Under old trees the ground is needles and moss, with grass only here and there.
                if (thick > .5f && ForestRules.Unit(p.Id, 8) < .55f) continue;
                string name = ForestRules.Grass(p.Height, thick, p.Id);
                Model model = name == "GrassShort" ? shortGrass ?? Of(tallGrass, 0f) : Of(tallGrass, ForestRules.Unit(p.Id, 5)) ?? shortGrass;
                if (model == null) continue;
                float tall = name == "GrassShort" ? Mathf.Clamp(p.Height, .22f, .45f) : Mathf.Clamp(p.Height * 1.25f, .6f, 1.25f);
                float scale = Mathf.Clamp(tall / Mathf.Max(.05f, model.Bounds.size.y), .6f, 1.8f);
                floor.Shown.Add(key, model, new Vector3(p.X, p.Y, p.Z), ForestRules.Unit(p.Id, 6) * 360f, scale, floor.Far);
            }
            Sow(floor, key, x0, z0, Ferns, 2.4f);
            Sow(floor, key, x0, z0, Moss, 4.5f);
            Sow(floor, key, x0, z0, Flowers, 7f);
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
                    case Ferns:
                        if (chance < .5f * ForestRules.Wood(world, x, z)) Stand(ring, key, id, x, z, Of(ferns, ForestRules.Unit(id, 2)), .8f, 1.5f, 1f);
                        break;
                    case Moss:
                        if (chance < .4f * ForestRules.Wood(world, x, z)) Stand(ring, key, id, x, z, moss, .8f, 1.7f, 1f);
                        break;
                    case Flowers:
                        if (chance < .3f && ForestRules.Wood(world, x, z) < .15f) Posy(ring, key, id, x, z);
                        break;
                    case ReedBed:
                        if (chance < .7f) Reed(ring, key, id, x, z);
                        break;
                    case Lying:
                        if (chance < .04f + .26f * ForestRules.Wood(world, x, z)) Stand(ring, key, id, x, z, Of(lying, ForestRules.Unit(id, 2)), .8f, 1.3f, .9f);
                        break;
                    case EdgeBush:
                    {
                        float thick = ForestRules.Wood(world, x, z);
                        if (thick > .08f && thick < .5f && chance < .3f) Stand(ring, key, id, x, z, Of(bushes, ForestRules.Unit(id, 2)), .8f, 1.5f, 1f);
                        break;
                    }
                    case Stones:
                        if (chance < .3f) Group(ring, key, id, x, z);
                        break;
                }
            }
        }

        /// <summary>One thing on dry ground, unless the way or a place of people wants the ground free.</summary>
        private void Stand(Ring ring, Vector2Int key, long id, float x, float z, Model model, float small, float large, float least)
        {
            if (model == null) return;
            float open = ForestRules.Open(world, path, x, z);
            if (open < least && ForestRules.Unit(id, 7) >= open) return;
            float y = world.Height(x, z);
            if (y < WorldData.WaterLevel + .08f) return;
            float scale = Mathf.Lerp(small, large, ForestRules.Unit(id, 4));
            ring.Shown.Add(key, model, new Vector3(x, y - .04f * scale, z), ForestRules.Unit(id, 6) * 360f, scale, ring.Far);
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
            if (ForestRules.Open(world, path, x, z) < 1f) return;
            float ground = world.Height(x, z);
            if (ground < WorldData.WaterLevel + .1f) return;
            if (ring == trees)
            {
                Model big = Of(boulders, ForestRules.Unit(id, 2));
                float scale = Mathf.Lerp(.8f, 1.25f, ForestRules.Unit(id, 4));
                if (big == null)
                {
                    // Until the boulders are made, a mossy rock grown large.
                    big = Of(stones, ForestRules.Unit(id, 2) * .49f);
                    if (big == null) return;
                    scale = Mathf.Lerp(3f, 5f, ForestRules.Unit(id, 4)) / Mathf.Max(.3f, Mathf.Max(big.Bounds.size.x, big.Bounds.size.z));
                }
                ring.Shown.Add(key, big, new Vector3(x, ground - .15f * scale, z), ForestRules.Unit(id, 6) * 360f, scale, 300f);
                return;
            }
            int n = 3 + (int)(ForestRules.Unit(id, 3) * 3f);
            for (int i = 0; i < n; i++)
            {
                float turn = ForestRules.Unit(id, 20 + i) * Mathf.PI * 2f, far = 2.2f + ForestRules.Unit(id, 40 + i) * 3f;
                long one = id + (i + 1) * 7919L;
                Stand(ring, key, one, x + Mathf.Sin(turn) * far, z + Mathf.Cos(turn) * far, Of(stones, ForestRules.Unit(one, 2)), .6f, 1.4f, 1f);
            }
        }
    }
}
