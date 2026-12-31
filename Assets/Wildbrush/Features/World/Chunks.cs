using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// A square of 128 m of a huge world: what the arrays of <see cref="WorldData"/> hold for the other sizes,
    /// row by row. Laid from the world's <see cref="IWorldPlan"/> when first asked for.
    /// </summary>
    public sealed class LandChunk
    {
        public const int Size = 128, Cells = Size * Size;
        public readonly short[] Land = new short[Cells];
        public readonly byte[][] Maps = new byte[WorldData.Layers][];
        /// <summary>No longer what the plan says: it is saved, and never let go.</summary>
        public bool Changed;
        /// <summary>Rows laid so far; <see cref="Size"/> when whole.</summary>
        internal int Rows;

        public LandChunk()
        {
            for (int i = 0; i < Maps.Length; i++) Maps[i] = new byte[Cells];
        }

        internal LandChunk Clone()
        {
            var copy = new LandChunk { Changed = Changed, Rows = Rows };
            Array.Copy(Land, copy.Land, Cells);
            for (int i = 0; i < Maps.Length; i++) Array.Copy(Maps[i], copy.Maps[i], Cells);
            return copy;
        }

        internal bool Same(LandChunk other)
        {
            if (!((ReadOnlySpan<short>)Land).SequenceEqual(other.Land)) return false;
            for (int i = 0; i < Maps.Length; i++)
                if (!((ReadOnlySpan<byte>)Maps[i]).SequenceEqual(other.Maps[i]))
                    return false;
            return true;
        }
    }

    /// <summary>
    /// The coarse plan of a whole huge world, made at once from a seed, and how a chunk is laid from it. What is
    /// laid may depend only on the seed and the cell, in whole numbers: never on what was laid before.
    /// Cells are counted in metres from the world's corner.
    /// </summary>
    public interface IWorldPlan
    {
        /// <summary>Which maker this is, kept in the file. A maker that lays differently gets a new number.</summary>
        int Maker { get; }
        /// <summary>Lay the rows <paramref name="from"/> to before <paramref name="to"/> of a chunk.</summary>
        void Rows(LandChunk into, int cx, int cz, int from, int to);
        /// <summary>The land of a cell as the far view and the paper map have it, without laying anything.</summary>
        short FarLand(int x, int z);
        byte FarMap(Layer layer, int x, int z);
    }

    public static class WorldPlans
    {
        /// <summary>Bare meadow, and the stand-in until BigMaker can lay chunks. Numbers are never used again.</summary>
        public const int Blank = 0, StandIn = 1;

        public static bool Knows(int maker) => maker == Blank || maker == StandIn;

        public static IWorldPlan Of(int maker, int seed) =>
            maker == Blank ? new BlankPlan() : maker == StandIn ? (IWorldPlan)new StandInPlan(seed)
                : throw new ArgumentOutOfRangeException(nameof(maker));

        /// <summary>One whole chunk, as the plan lays it.</summary>
        public static LandChunk Chunk(this IWorldPlan plan, int cx, int cz)
        {
            var chunk = new LandChunk();
            plan.Rows(chunk, cx, cz, 0, LandChunk.Size);
            chunk.Rows = LandChunk.Size;
            return chunk;
        }

        private sealed class BlankPlan : IWorldPlan
        {
            public int Maker => Blank;
            public void Rows(LandChunk into, int cx, int cz, int from, int to) { }
            public short FarLand(int x, int z) => 0;
            public byte FarMap(Layer layer, int x, int z) => 0;
        }
    }

    /// <summary>
    /// The chunks of a huge world that are there: laid on demand, or ahead of the walker a few rows at a time,
    /// and let go again when far off and unchanged.
    /// </summary>
    public sealed class ChunkMap
    {
        /// <summary>Laid ahead within this far; kept within this far. In metres.</summary>
        public const float ReadyFar = 320f, KeptFar = 448f;
        /// <summary>Rows laid between two looks at the clock.</summary>
        private const int Slice = 8;

        public readonly int Across;
        private readonly LandChunk[] slots;
        private readonly List<int> live = new List<int>();
        private readonly int maker;
        private readonly Func<int> seed;
        private IWorldPlan plan;

        internal ChunkMap(int size, int maker, Func<int> seed)
        {
            if (!WorldPlans.Knows(maker)) throw new ArgumentOutOfRangeException(nameof(maker));
            Across = size / LandChunk.Size;
            slots = new LandChunk[Across * Across];
            this.maker = maker;
            this.seed = seed;
        }

        public int Maker => maker;
        /// <summary>Made when first needed, so that whoever reads a file may still set the seed.</summary>
        public IWorldPlan Plan => plan ??= WorldPlans.Of(maker, seed());
        public int Laid => live.Count;

        /// <summary>The whole chunk with this number, laid now if it was not.</summary>
        public LandChunk At(int index)
        {
            LandChunk chunk = slots[index] ?? Begin(index);
            if (chunk.Rows < LandChunk.Size) Lay(chunk, index, LandChunk.Size);
            return chunk;
        }

        private LandChunk Begin(int index)
        {
            live.Add(index);
            return slots[index] = new LandChunk();
        }

        private void Lay(LandChunk chunk, int index, int to)
        {
            Plan.Rows(chunk, index % Across, index / Across, chunk.Rows, to);
            chunk.Rows = to;
        }

        private LandChunk Of(int x, int z) => At(z / LandChunk.Size * Across + x / LandChunk.Size);
        private static int Within(int x, int z) => (z % LandChunk.Size) * LandChunk.Size + x % LandChunk.Size;

        public short Land(int x, int z) => Of(x, z).Land[Within(x, z)];
        public byte Map(Layer layer, int x, int z) => Of(x, z).Maps[(int)layer][Within(x, z)];

        /// <summary>A changed chunk as it is, else what the plan says from afar. Lays nothing.</summary>
        public short FarLand(int x, int z)
        {
            LandChunk c = slots[z / LandChunk.Size * Across + x / LandChunk.Size];
            return c != null && c.Changed ? c.Land[Within(x, z)] : Plan.FarLand(x, z);
        }

        public byte FarMap(Layer layer, int x, int z)
        {
            LandChunk c = slots[z / LandChunk.Size * Across + x / LandChunk.Size];
            return c != null && c.Changed ? c.Maps[(int)layer][Within(x, z)] : Plan.FarMap(layer, x, z);
        }

        public void SetLand(int x, int z, short value)
        {
            LandChunk c = Of(x, z);
            c.Land[Within(x, z)] = value;
            c.Changed = true;
        }

        public void SetMap(Layer layer, int x, int z, byte value)
        {
            LandChunk c = Of(x, z);
            c.Maps[(int)layer][Within(x, z)] = value;
            c.Changed = true;
        }

        /// <summary>
        /// Lay what is wanted round a place (metres from the corner) and round where one is heading, the nearest
        /// first, for about this long, at least one slice. True when all of it is there.
        /// </summary>
        public bool Ready(float x, float z, float aheadX, float aheadZ, double milliseconds, Func<double> clock)
        {
            double until = clock() + milliseconds;
            while (true)
            {
                int best = -1;
                float near = ReadyFar;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] != null && slots[i].Rows == LandChunk.Size) continue;
                    float far = Math.Min(Far(i, x, z), Far(i, aheadX, aheadZ));
                    if (far >= near) continue;
                    near = far;
                    best = i;
                }
                if (best < 0) return true;
                LandChunk chunk = slots[best] ?? Begin(best);
                while (chunk.Rows < LandChunk.Size)
                {
                    Lay(chunk, best, Math.Min(LandChunk.Size, chunk.Rows + Slice));
                    if (clock() >= until) return false;
                }
            }
        }

        /// <summary>Let go what is far from this place (metres from the corner) and unchanged.</summary>
        public void Trim(float x, float z)
        {
            for (int k = live.Count - 1; k >= 0; k--)
            {
                int i = live[k];
                if (slots[i].Changed || Far(i, x, z) <= KeptFar) continue;
                slots[i] = null;
                live[k] = live[live.Count - 1];
                live.RemoveAt(live.Count - 1);
            }
        }

        private float Far(int index, float x, float z)
        {
            float x0 = index % Across * LandChunk.Size, z0 = index / Across * LandChunk.Size;
            float dx = Math.Max(0f, Math.Max(x0 - x, x - x0 - LandChunk.Size));
            float dz = Math.Max(0f, Math.Max(z0 - z, z - z0 - LandChunk.Size));
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The numbers of the changed chunks, rising.</summary>
        public List<int> Changed()
        {
            var changed = new List<int>();
            foreach (int i in live)
                if (slots[i].Changed)
                    changed.Add(i);
            changed.Sort();
            return changed;
        }

        /// <summary>A chunk read from a file: it takes the place of what the plan would lay.</summary>
        internal void Put(int index, LandChunk chunk)
        {
            if (slots[index] == null) live.Add(index);
            chunk.Rows = LandChunk.Size;
            chunk.Changed = true;
            slots[index] = chunk;
        }

        internal void TakeChanged(ChunkMap other)
        {
            foreach (int i in other.Changed()) Put(i, other.slots[i].Clone());
        }

        internal bool Same(ChunkMap other)
        {
            if (maker != other.maker) return false;
            foreach (int i in Changed())
                if (!slots[i].Same(other.At(i)))
                    return false;
            foreach (int i in other.Changed())
                if (!other.slots[i].Same(At(i)))
                    return false;
            return true;
        }

        internal bool AnyCliff()
        {
            foreach (int i in live)
                if (slots[i].Changed)
                    foreach (byte v in slots[i].Maps[(int)Layer.Cliff])
                        if (v > 0)
                            return true;
            return false;
        }
    }
}
