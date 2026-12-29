using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>A rectangle of the world that changed, in metres.</summary>
    public struct Area
    {
        public float MinX, MinZ, MaxX, MaxZ;

        public bool Empty => MaxX <= MinX;

        public static Area Around(float x, float z, float r) =>
            new Area { MinX = x - r, MinZ = z - r, MaxX = x + r, MaxZ = z + r };

        public void Add(Area other)
        {
            if (other.Empty) return;
            if (Empty)
            {
                this = other;
                return;
            }
            MinX = Math.Min(MinX, other.MinX);
            MinZ = Math.Min(MinZ, other.MinZ);
            MaxX = Math.Max(MaxX, other.MaxX);
            MaxZ = Math.Max(MaxZ, other.MaxZ);
        }
    }

    /// <summary>
    /// The brush and its undo. A stroke is a run of dabs spaced along the pointer's path; before a dab
    /// touches a tile for the first time, the tile is kept, and undo swaps the kept tiles back.
    /// </summary>
    public sealed class Painting
    {
        public const float MinRadius = 3f, MaxRadius = 30f;
        public const int HistoryLimit = 64;
        private const int Tile = PaintLayer.Tile, Tiles = PaintLayer.Across;
        private const float CabinClear = 6f;

        private sealed class Step
        {
            public readonly Dictionary<int, byte[]> Before = new Dictionary<int, byte[]>(); // tile key: map, x, z
            public List<Cabin> Cabins;
            public List<Thing> Things;
        }

        public readonly WorldData World;
        private readonly LinkedList<Step> done = new LinkedList<Step>();
        private readonly Stack<Step> undone = new Stack<Step>();
        private Step open;
        private Tool tool;
        /// <summary>The growing brush's map number in this stroke, or -1.</summary>
        private int growing = -1;
        private float radius, lastX, lastZ;
        /// <summary>For hills: how much this stroke has already raised each cell, so dwelling does not spike.</summary>
        private readonly Dictionary<int, float> raised = new Dictionary<int, float>();

        public Painting(WorldData world) => World = world;

        public bool Stroking => open != null;
        public bool CanUndo => done.Count > 0;
        public bool CanRedo => undone.Count > 0;

        /// <summary>The turn the player has given the next thing placed, in degrees.</summary>
        public float Turn;

        public Area Begin(Tool with, float brush, float x, float z)
        {
            End();
            tool = with;
            radius = Math.Max(MinRadius, Math.Min(MaxRadius, brush));
            open = new Step();
            raised.Clear();
            lastX = x;
            lastZ = z;
            if (tool == Tool.Cabin) return PlaceCabin(x, z);
            if (tool.Kind == ToolKind.Thing) return Place(x, z);
            if (tool.Kind == ToolKind.Grow && (growing = Map(tool.Recipe)) < 0) return new Area();
            return Dab(x, z);
        }

        public Area Extend(float x, float z)
        {
            var area = new Area();
            if (open == null || tool == Tool.Cabin || tool.Kind == ToolKind.Thing || tool.Kind == ToolKind.Grow && growing < 0) return area;
            float dx = x - lastX, dz = z - lastZ, length = (float)Math.Sqrt(dx * dx + dz * dz);
            float spacing = radius * .35f;
            int dabs = (int)(length / spacing);
            float fromX = lastX, fromZ = lastZ;
            for (int i = 1; i <= dabs; i++)
            {
                float t = i * spacing / length;
                lastX = fromX + dx * t;
                lastZ = fromZ + dz * t;
                area.Add(Dab(lastX, lastZ));
            }
            return area;
        }

        public void End()
        {
            if (open == null) return;
            if (open.Before.Count > 0 || open.Cabins != null || open.Things != null)
            {
                done.AddLast(open);
                if (done.Count > HistoryLimit) done.RemoveFirst();
                undone.Clear();
            }
            open = null;
        }

        public Area Undo()
        {
            End();
            if (done.Count == 0) return new Area();
            Step step = done.Last.Value;
            done.RemoveLast();
            undone.Push(step);
            return Swap(step);
        }

        public Area Redo()
        {
            End();
            if (undone.Count == 0) return new Area();
            Step step = undone.Pop();
            done.AddLast(step);
            return Swap(step);
        }

        private Area Swap(Step step)
        {
            var area = new Area();
            foreach (int key in new List<int>(step.Before.Keys))
            {
                Split(key, out int map, out int tx, out int tz);
                byte[] now = Copy(map, tx, tz);
                Paste(map, tx, tz, step.Before[key]);
                step.Before[key] = now;
                area.Add(new Area
                {
                    MinX = tx * Tile - WorldData.Half, MinZ = tz * Tile - WorldData.Half,
                    MaxX = (tx + 1) * Tile - WorldData.Half, MaxZ = (tz + 1) * Tile - WorldData.Half
                });
            }
            if (step.Things != null)
            {
                var things = new List<Thing>(World.Things);
                foreach (Thing t in things) area.Add(About(t));
                World.Things.Clear();
                World.Things.AddRange(step.Things);
                foreach (Thing t in step.Things) area.Add(About(t));
                step.Things = things;
            }
            if (step.Cabins == null) return area;
            var cabins = new List<Cabin>(World.Cabins);
            foreach (Cabin c in cabins) area.Add(Area.Around(c.X, c.Z, CabinClear));
            World.Cabins.Clear();
            World.Cabins.AddRange(step.Cabins);
            foreach (Cabin c in step.Cabins) area.Add(Area.Around(c.X, c.Z, CabinClear));
            step.Cabins = cabins;
            return area;
        }

        /// <summary>One click, one cabin; not in water and not on top of another.</summary>
        private Area PlaceCabin(float x, float z)
        {
            if (x * x + z * z > WorldData.WalkRadius * WorldData.WalkRadius) return new Area();
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
                if (World.Height(x + i * 3.5f, z + j * 3.5f) < WorldData.WaterLevel + .25f)
                    return new Area();
            foreach (Cabin c in World.Cabins)
                if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < 9f * 9f)
                    return new Area();
            open.Cabins = new List<Cabin>(World.Cabins);
            // Each place has its own turn, decided by the seed.
            float yaw = (float)(Hash.Seeded(World.Seed).Add("cabin").Add(x).Add(z).Unit * 70 - 35);
            World.Cabins.Add(new Cabin { X = x, Z = z, Yaw = yaw });
            return Area.Around(x, z, CabinClear);
        }

        /// <summary>The ground a thing stands on.</summary>
        private static Area About(in Thing thing) =>
            Area.Around(thing.X, thing.Z, thing.Kind == ThingKind.Pier ? thing.Length + 2f : Things.RockRadius + 1f);

        /// <summary>One click, one thing, where its kind can stand.</summary>
        private Area Place(float x, float z)
        {
            Thing made;
            bool fits;
            switch (tool.Thing)
            {
                case ThingKind.Pier: fits = Things.Pier(World, x, z, Turn, out made); break;
                case ThingKind.Boat: fits = Things.Boat(World, x, z, Turn, out made); break;
                default: fits = Things.Lighthouse(World, x, z, Turn, out made); break;
            }
            if (!fits) return new Area();
            open.Things = new List<Thing>(World.Things);
            World.Things.Add(made);
            return About(made);
        }

        private Area Dab(float x, float z)
        {
            int x0 = Math.Max(0, (int)Math.Floor(x - radius + WorldData.Half));
            int x1 = Math.Min(WorldData.Size - 1, (int)Math.Ceiling(x + radius + WorldData.Half));
            int z0 = Math.Max(0, (int)Math.Floor(z - radius + WorldData.Half));
            int z1 = Math.Min(WorldData.Size - 1, (int)Math.Ceiling(z + radius + WorldData.Half));
            float[] smooth = tool == Tool.Erase ? Blurred(x0, z0, x1, z1) : null;
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                float dx = cx + .5f - WorldData.Half - x, dz = cz + .5f - WorldData.Half - z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz) / radius;
                if (d >= 1f) continue;
                float soft = 1f - Noise.Smooth(.45f, 1f, d);
                int cell = WorldData.Cell(cx, cz);
                switch (tool.Kind)
                {
                    case ToolKind.Hills:
                        // A rounded mound: a stroke raises each cell once, to the most any of its dabs asks.
                        float ask = (1f - d * d) * (1f - d * d) * Math.Min(12f, radius * .55f) * 4f;
                        raised.TryGetValue(cell, out float had);
                        if (ask <= had) break;
                        raised[cell] = ask;
                        int was = Get(LandMap, cx, cz);
                        int more = ((int)(ask + .5f) - (int)(had + .5f)) * 4; // ask is in quarter metres
                        Put(LandMap, cx, cz, Math.Min(Math.Max(was, WorldData.HillsTop), was + more));
                        break;
                    case ToolKind.Water:
                        Raise(Map(Layer.Water), cx, cz, soft * 255f);
                        break;
                    case ToolKind.Sea:
                        Raise(Map(Layer.Sea), cx, cz, soft * 255f);
                        break;
                    case ToolKind.Cliff:
                        Raise(Map(Layer.Cliff), cx, cz, soft * 255f);
                        break;
                    case ToolKind.Grow:
                        Raise(growing, cx, cz, soft * 255f);
                        break;
                    case ToolKind.Erase:
                        for (int map = Map(Layer.Water); map < FirstPainted + World.Painted.Count; map++)
                        {
                            if (map == Map(Layer.Ground))
                            {
                                // What is painted stays what it is while it fades.
                                var paint = (byte)Get(map, cx, cz);
                                if (paint != 0)
                                    Put(map, cx, cz, GroundPaint.Pack(GroundPaint.Kind(paint),
                                        GroundPaint.Strength(paint) - (int)Math.Ceiling(soft * 30f)));
                                continue;
                            }
                            int v = Get(map, cx, cz);
                            if (v > 0) Put(map, cx, cz, v - (int)Math.Ceiling(soft * (40f + v * .35f)));
                        }
                        // In quarter metres where the land is in whole ones, as it was before version 6.
                        int land = Get(LandMap, cx, cz), unit = (land & 3) == 0 ? 4 : 1;
                        float high = land / (float)unit;
                        float goal = smooth[(cz - z0) * (x1 - x0 + 1) + cx - x0] / unit * (1f - soft * .25f);
                        float next = high + (goal - high) * soft;
                        // Towards the ground it was is rounded down, away from it to the nearest.
                        float size = Math.Abs(next);
                        int left = Math.Sign(next) * (size < Math.Abs(high) ? (int)size : (int)(size + .5f));
                        Put(LandMap, cx, cz, left * unit);
                        break;
                }
            }
            var area = Area.Around(x, z, radius + 1f);
            if (tool == Tool.Erase)
            {
                for (int i = World.Things.Count - 1; i >= 0; i--)
                {
                    Thing t = World.Things[i];
                    Things.Way(t.Yaw, out float wx, out float wz);
                    // The nearest point of the thing to the brush: a pier can be taken anywhere along it.
                    float along = Math.Max(0f, Math.Min(t.Length, (x - t.X) * wx + (z - t.Z) * wz));
                    float px = t.X + wx * along - x, pz = t.Z + wz * along - z;
                    if (px * px + pz * pz > radius * radius) continue;
                    if (open.Things == null) open.Things = new List<Thing>(World.Things);
                    World.Things.RemoveAt(i);
                    area.Add(About(t));
                }
                for (int i = World.Cabins.Count - 1; i >= 0; i--)
                {
                    Cabin c = World.Cabins[i];
                    if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) > radius * radius) continue;
                    if (open.Cabins == null) open.Cabins = new List<Cabin>(World.Cabins);
                    World.Cabins.RemoveAt(i);
                    area.Add(Area.Around(c.X, c.Z, CabinClear));
                }
            }
            return area;
        }

        private float[] Blurred(int x0, int z0, int x1, int z1)
        {
            short[] map = World.Land;
            int w = x1 - x0 + 1;
            var result = new float[w * (z1 - z0 + 1)];
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float sum = 0;
                int n = 0;
                for (int j = -2; j <= 2; j += 2)
                for (int i = -2; i <= 2; i += 2)
                {
                    int a = Math.Max(0, Math.Min(WorldData.Size - 1, x + i)), b = Math.Max(0, Math.Min(WorldData.Size - 1, z + j));
                    sum += map[WorldData.Cell(a, b)];
                    n++;
                }
                result[(z - z0) * w + x - x0] = sum / n;
            }
            return result;
        }

        /// <summary>
        /// The map this brush paints into, or -1 if the world holds as many brushes as it can. A world
        /// that already has the brush keeps its own recipe.
        /// </summary>
        private int Map(BrushRecipe recipe)
        {
            int at = -1, used = 0;
            for (int i = 0; i < World.Painted.Count; i++)
            {
                if (World.Painted[i].Id == recipe.Id) at = i;
                if (!World.Painted[i].Empty) used++;
            }
            if (used >= WorldData.MostPainted && (at < 0 || World.Painted[at].Empty)) return -1;
            if (at < 0)
            {
                at = World.Painted.Count;
                World.Painted.Add(new PaintLayer(recipe));
            }
            return FirstPainted + at;
        }

        // Maps are numbered: the land, then the byte maps, then the painted brushes.
        private const int LandMap = 0, FirstPainted = 1 + WorldData.Layers;

        private static int Map(Layer layer) => 1 + (int)layer;

        private int Get(int map, int x, int z) =>
            map == LandMap ? World.Land[WorldData.Cell(x, z)]
            : map < FirstPainted ? World.Maps[map - 1][WorldData.Cell(x, z)]
            : World.Painted[map - FirstPainted].At(x, z);

        private void Set(int map, int x, int z, int v)
        {
            if (map == LandMap) World.Land[WorldData.Cell(x, z)] = (short)v;
            else if (map < FirstPainted)
            {
                World.Maps[map - 1][WorldData.Cell(x, z)] = (byte)v;
                Changed(map);
            }
            else World.Painted[map - FirstPainted].Set(x, z, (byte)v);
        }

        private void Changed(int map)
        {
            if (map == Map(Layer.Sea)) World.Coast.Dirty();
            else if (map == Map(Layer.Cliff)) World.CliffChanged();
        }

        private void Raise(int map, int x, int z, float to)
        {
            if (to > Get(map, x, z)) Put(map, x, z, (int)(to + .5f));
        }

        private void Put(int map, int x, int z, int value)
        {
            int v = map == LandMap
                ? Math.Max(short.MinValue, Math.Min(short.MaxValue, value))
                : Math.Max(0, Math.Min(255, value));
            if (Get(map, x, z) == v) return;
            int key = (map * Tiles + z / Tile) * Tiles + x / Tile;
            if (!open.Before.ContainsKey(key)) open.Before[key] = Copy(map, x / Tile, z / Tile);
            Set(map, x, z, v);
        }

        private static void Split(int key, out int map, out int tx, out int tz)
        {
            tx = key % Tiles;
            tz = key / Tiles % Tiles;
            map = key / Tiles / Tiles;
        }

        /// <summary>A tile of a map; null for a painted brush's tile that has no paint.</summary>
        private byte[] Copy(int map, int tx, int tz)
        {
            if (map >= FirstPainted)
                return (byte[])World.Painted[map - FirstPainted].Tiles[tz * Tiles + tx]?.Clone();
            int wide = map == LandMap ? 2 : 1;
            Array from = map == LandMap ? (Array)World.Land : World.Maps[map - 1];
            var tile = new byte[Tile * Tile * wide];
            for (int row = 0; row < Tile; row++)
                Buffer.BlockCopy(from, WorldData.Cell(tx * Tile, tz * Tile + row) * wide, tile, row * Tile * wide, Tile * wide);
            return tile;
        }

        private void Paste(int map, int tx, int tz, byte[] tile)
        {
            if (map >= FirstPainted)
            {
                World.Painted[map - FirstPainted].Tiles[tz * Tiles + tx] = (byte[])tile?.Clone();
                return;
            }
            if (map != LandMap) Changed(map);
            int wide = map == LandMap ? 2 : 1;
            Array to = map == LandMap ? (Array)World.Land : World.Maps[map - 1];
            for (int row = 0; row < Tile; row++)
                Buffer.BlockCopy(tile, row * Tile * wide, to, WorldData.Cell(tx * Tile, tz * Tile + row) * wide, Tile * wide);
        }
    }
}
