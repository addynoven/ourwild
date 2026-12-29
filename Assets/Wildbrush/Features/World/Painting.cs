using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    public enum Tool
    {
        Hills,
        Water,
        Forest,
        Meadow,
        Rocks,
        Cabin,
        Erase
    }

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
        private const int Tile = 32, Tiles = WorldData.Size / Tile;
        private const float CabinClear = 6f;

        private sealed class Step
        {
            public readonly Dictionary<int, byte[]> Before = new Dictionary<int, byte[]>(); // tile key: layer, x, z
            public List<Cabin> Cabins;
        }

        public readonly WorldData World;
        private readonly LinkedList<Step> done = new LinkedList<Step>();
        private readonly Stack<Step> undone = new Stack<Step>();
        private Step open;
        private Tool tool;
        private float radius, lastX, lastZ;
        /// <summary>For hills: how much this stroke has already raised each cell, so dwelling does not spike.</summary>
        private readonly Dictionary<int, float> raised = new Dictionary<int, float>();

        public Painting(WorldData world) => World = world;

        public bool Stroking => open != null;
        public bool CanUndo => done.Count > 0;
        public bool CanRedo => undone.Count > 0;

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
            return Dab(x, z);
        }

        public Area Extend(float x, float z)
        {
            var area = new Area();
            if (open == null || tool == Tool.Cabin) return area;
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
            if (open.Before.Count > 0 || open.Cabins != null)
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
                Split(key, out int layer, out int tx, out int tz);
                byte[] now = Copy(layer, tx, tz);
                Paste(layer, tx, tz, step.Before[key]);
                step.Before[key] = now;
                area.Add(new Area
                {
                    MinX = tx * Tile - WorldData.Half, MinZ = tz * Tile - WorldData.Half,
                    MaxX = (tx + 1) * Tile - WorldData.Half, MaxZ = (tz + 1) * Tile - WorldData.Half
                });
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
                switch (tool)
                {
                    case Tool.Hills:
                        // A rounded mound: a stroke raises each cell once, to the most any of its dabs asks.
                        float ask = (1f - d * d) * (1f - d * d) * Math.Min(12f, radius * .55f) * 4f;
                        raised.TryGetValue(cell, out float had);
                        if (ask <= had) break;
                        raised[cell] = ask;
                        int was = World.Maps[(int)Layer.Raise][cell];
                        Put(Layer.Raise, cx, cz, was + (int)(ask + .5f) - (int)(had + .5f));
                        break;
                    case Tool.Water:
                        Raise(Layer.Water, cx, cz, soft * 255f);
                        break;
                    case Tool.Forest:
                        Raise(Layer.Forest, cx, cz, soft * 255f);
                        break;
                    case Tool.Meadow:
                        Raise(Layer.Meadow, cx, cz, soft * 255f);
                        break;
                    case Tool.Rocks:
                        Raise(Layer.Rocks, cx, cz, soft * 255f);
                        break;
                    case Tool.Erase:
                        for (int layer = 1; layer < WorldData.Layers; layer++)
                        {
                            int v = World.Maps[layer][cell];
                            if (v > 0) Put((Layer)layer, cx, cz, v - (int)Math.Ceiling(soft * (40f + v * .35f)));
                        }
                        int high = World.Maps[0][cell];
                        float goal = smooth[(cz - z0) * (x1 - x0 + 1) + cx - x0] * (1f - soft * .25f);
                        float next = high + (goal - high) * soft;
                        Put(Layer.Raise, cx, cz, next < high ? (int)next : (int)(next + .5f));
                        break;
                }
            }
            var area = Area.Around(x, z, radius + 1f);
            if (tool == Tool.Erase)
            {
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
            byte[] map = World.Maps[(int)Layer.Raise];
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

        private void Raise(Layer layer, int x, int z, float to)
        {
            if (to > World.Maps[(int)layer][WorldData.Cell(x, z)]) Put(layer, x, z, (int)(to + .5f));
        }

        private void Put(Layer layer, int x, int z, int value)
        {
            byte v = (byte)Math.Max(0, Math.Min(255, value));
            int cell = WorldData.Cell(x, z);
            if (World.Maps[(int)layer][cell] == v) return;
            int key = ((int)layer * Tiles + z / Tile) * Tiles + x / Tile;
            if (!open.Before.ContainsKey(key)) open.Before[key] = Copy((int)layer, x / Tile, z / Tile);
            World.Maps[(int)layer][cell] = v;
        }

        private static void Split(int key, out int layer, out int tx, out int tz)
        {
            tx = key % Tiles;
            tz = key / Tiles % Tiles;
            layer = key / Tiles / Tiles;
        }

        private byte[] Copy(int layer, int tx, int tz)
        {
            var tile = new byte[Tile * Tile];
            for (int row = 0; row < Tile; row++)
                Array.Copy(World.Maps[layer], WorldData.Cell(tx * Tile, tz * Tile + row), tile, row * Tile, Tile);
            return tile;
        }

        private void Paste(int layer, int tx, int tz, byte[] tile)
        {
            for (int row = 0; row < Tile; row++)
                Array.Copy(tile, row * Tile, World.Maps[layer], WorldData.Cell(tx * Tile, tz * Tile + row), Tile);
        }
    }
}
