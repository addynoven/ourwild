using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// Which parts of a big world are shown in detail. The land is cut into blocks of 128 m, each either drawn
    /// coarse as one piece or opened into 16 patches of 32 m; a coarse block stays until all its patches are
    /// built, so there is never a hole. No Unity types, so that a walk across the world can be tested.
    /// </summary>
    public sealed class Streaming
    {
        public const int Patch = 32, PerBlock = 4, Block = Patch * PerBlock, PatchesInBlock = PerBlock * PerBlock;
        /// <summary>Patches nearer than this are drawn in full; blocks nearer than <see cref="OpenFar"/> are opened.</summary>
        public const float FullFar = 96f, OpenFar = 192f;
        /// <summary>How much farther a thing must be before it is given up again, so that nothing flickers.</summary>
        public const float Hold = 24f;
        /// <summary>Loaded ahead: where the walker will be in so many seconds, never more than this far on.</summary>
        public const float AheadSeconds = 3f, MostAhead = 96f;
        /// <summary>The upper limit on what is built in detail: this many blocks, 320 patches.</summary>
        public const int MostBlocks = 20;

        /// <summary>Patches and blocks each way.</summary>
        public readonly int Across, Blocks;
        private readonly float half;
        private readonly HashSet<int> open = new HashSet<int>();
        private readonly List<(float far, int block)> wanted = new List<(float, int)>();
        private readonly HashSet<int> next = new HashSet<int>();
        private float x, z, aheadX, aheadZ;

        public Streaming(int size)
        {
            Across = size / Patch;
            Blocks = size / Block;
            half = size / 2f;
        }

        public IEnumerable<int> Open => open;
        public int OpenCount => open.Count;
        public bool IsOpen(int block) => open.Contains(block);
        public int BlockOf(int patch) => patch / Across / PerBlock * Blocks + patch % Across / PerBlock;
        public int PatchOf(int block, int n) => (block / Blocks * PerBlock + n / PerBlock) * Across + block % Blocks * PerBlock + n % PerBlock;
        public float PatchX(int patch) => patch % Across * Patch - half;
        public float PatchZ(int patch) => patch / Across * Patch - half;
        public float BlockX(int block) => block % Blocks * Block - half;
        public float BlockZ(int block) => block / Blocks * Block - half;

        /// <summary>The walker or camera is here, moving like this; says which blocks to open and to close.</summary>
        public void Look(float atX, float atZ, float speedX, float speedZ, List<int> opened, List<int> closed)
        {
            opened.Clear();
            closed.Clear();
            x = atX;
            z = atZ;
            float speed = (float)Math.Sqrt(speedX * speedX + speedZ * speedZ);
            float on = speed > 0f ? Math.Min(MostAhead, speed * AheadSeconds) / speed : 0f;
            aheadX = x + speedX * on;
            aheadZ = z + speedZ * on;
            wanted.Clear();
            for (int b = 0; b < Blocks * Blocks; b++)
            {
                float far = Far(BlockX(b), BlockZ(b), Block);
                if (far < OpenFar + (open.Contains(b) ? Hold : 0f)) wanted.Add((far, b));
            }
            wanted.Sort((a, b) => a.far != b.far ? a.far.CompareTo(b.far) : a.block.CompareTo(b.block));
            next.Clear();
            for (int i = 0; i < wanted.Count && i < MostBlocks; i++) next.Add(wanted[i].block);
            foreach (int b in open)
                if (!next.Contains(b))
                    closed.Add(b);
            foreach (int b in next)
                if (!open.Contains(b))
                    opened.Add(b);
            foreach (int b in closed) open.Remove(b);
            foreach (int b in opened) open.Add(b);
        }

        /// <summary>How far a patch is from the walker or from where they are heading, in metres.</summary>
        public float Distance(int patch) => Far(PatchX(patch), PatchZ(patch), Patch);

        public bool Full(int patch, bool isFull) => Distance(patch) < FullFar + (isFull ? Hold : 0f);

        private float Far(float x0, float z0, float size)
        {
            float To(float px, float pz)
            {
                float dx = Math.Max(0f, Math.Max(x0 - px, px - x0 - size));
                float dz = Math.Max(0f, Math.Max(z0 - pz, pz - z0 - size));
                return (float)Math.Sqrt(dx * dx + dz * dz);
            }
            return Math.Min(To(x, z), To(aheadX, aheadZ));
        }

        /// <summary>
        /// Run <paramref name="step"/> until it has nothing to do or the time is used up, at least once, so
        /// that a slow machine still gets on. A step already begun is not cut off.
        /// </summary>
        public static int Spend(double milliseconds, Func<double> clock, Func<bool> step)
        {
            double until = clock() + milliseconds;
            int done = 0;
            while (step())
            {
                done++;
                if (clock() >= until) break;
            }
            return done;
        }
    }
}
