using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// The shore of a huge world, worked out a block of 128 m at a time, when first asked for. The shore counts
    /// only <see cref="Far"/> metres either way, so a block and that much round it says all there is to say: the
    /// same value wherever the walker is and whatever was asked before. Lays no chunks.
    /// </summary>
    public sealed partial class Coast
    {
        /// <summary>Metres a cell; cells of a block; cells of margin, past <see cref="Far"/>.</summary>
        private const int HugeStep = 2, Block = 64, Spare = 18, Corner = Block + 1, Side = Corner + 2 * Spare;
        private const int MostKept = 256;

        private readonly Dictionary<int, float[]> blocks = new Dictionary<int, float[]>();
        private float[] inland, atSea, wet, dry;
        private bool? sea;
        private float[] Rimmed;

        private int Cells => world.Size / HugeStep;

        private void Forget()
        {
            blocks.Clear();
            sea = null;
            Version++;
        }

        private bool HugeAny
        {
            get
            {
                if (sea.HasValue) return sea.Value;
                sea = world.Chunks.Plan.Sea || world.Chunks.AnyChanged(Layer.Sea, 100);
                Array.Clear(Horizon, 0, Horizon.Length);
                if (!sea.Value) return false;
                var raw = new float[Around];
                for (int a = 0; a < Around; a++)
                {
                    double turn = a * Math.PI * 2 / Around;
                    int x = (int)(Math.Sin(turn) * (Rim - 2f) + world.Half), z = (int)(Math.Cos(turn) * (Rim - 2f) + world.Half);
                    raw[a] = world.Chunks.FarMap(Layer.Sea, x, z) >= 100 ? 1f : 0f;
                }
                const int spread = 9;
                for (int a = 0; a < Around; a++)
                {
                    float sum = 0f;
                    for (int k = -spread; k <= spread; k++)
                        sum += raw[(a + k + Around) % Around] * (spread + 1 - Math.Abs(k));
                    Horizon[a] = sum / ((spread + 1) * (spread + 1));
                }
                return true;
            }
        }

        private float HugeAt(float x, float z)
        {
            if (!HugeAny) return -Far;
            int n = Cells;
            float gx = (x + world.Half) / HugeStep - .5f, gz = (z + world.Half) / HugeStep - .5f;
            gx = gx < 0f ? 0f : gx > n - 1.001f ? n - 1.001f : gx;
            gz = gz < 0f ? 0f : gz > n - 1.001f ? n - 1.001f : gz;
            int ix = (int)gx, iz = (int)gz;
            float[] d = Of(ix / Block, iz / Block);
            int i = iz % Block * Corner + ix % Block;
            float fx = gx - ix, fz = gz - iz;
            float near = d[i] + (d[i + 1] - d[i]) * fx;
            float far = d[i + Corner] + (d[i + Corner + 1] - d[i + Corner]) * fx;
            return near + (far - near) * fz;
        }

        private static float[] Flat(float value)
        {
            var all = new float[Corner * Corner];
            for (int i = 0; i < all.Length; i++) all[i] = value;
            return all;
        }

        private float[] Of(int bx, int bz)
        {
            int key = bz * (Cells / Block) + bx;
            if (blocks.TryGetValue(key, out float[] made)) return made;
            if (blocks.Count >= MostKept) blocks.Clear();
            return blocks[key] = Work(bx, bz);
        }

        private float[] Work(int bx, int bz)
        {
            // Beyond the rim a block reads the rim, which may be far from it: those are always worked out.
            float rim = Rim, x0 = (bx * Block - Spare) * HugeStep, z0 = (bz * Block - Spare) * HugeStep, wide = Side * HugeStep;
            bool within = Math.Max(Math.Abs(x0 - world.Half), Math.Abs(x0 + wide - world.Half)) < rim * .7f
                          && Math.Max(Math.Abs(z0 - world.Half), Math.Abs(z0 + wide - world.Half)) < rim * .7f;
            const int wander = 6;
            int ax = (int)x0 - wander, az = (int)z0 - wander, ex = (int)(x0 + wide) + wander, ez = (int)(z0 + wide) + wander;
            if (within && !world.Chunks.Plan.SeaWithin(ax, az, ex, ez) && !world.Chunks.AnyChanged(ax, az, ex, ez))
                return inland ??= Flat(.5f - Far);

            wet ??= new float[Side * Side];
            dry ??= new float[Side * Side];
            Rimmed ??= new float[Side * Side];
            bool anyWet = false, anyDry = false;
            for (int j = 0, i = 0; j < Side; j++)
            for (int k = 0; k < Side; k++, i++)
            {
                float wx = (bx * Block - Spare + k + .5f) * HugeStep - world.Half, wz = (bz * Block - Spare + j + .5f) * HugeStep - world.Half;
                float r = wx * wx + wz * wz, ragged = 1f;
                if (r > rim * rim)
                {
                    float pull = rim / (float)Math.Sqrt(r);
                    wx *= pull;
                    wz *= pull;
                    ragged = 0f;
                }
                float sx = wx + ragged * ((Noise.Value(wx * .11f + 3f, wz * .11f) - .5f) * 6f + (Noise.Value(wx * .37f, wz * .37f) - .5f) * 1.6f);
                float sz = wz + ragged * ((Noise.Value(wz * .11f + 40f, wx * .11f) - .5f) * 6f + (Noise.Value(wz * .37f + 9f, wx * .37f) - .5f) * 1.6f);
                bool water = SeaFromAfar(sx, sz) >= 100f;
                anyWet |= water;
                anyDry |= !water;
                wet[i] = water ? Far : 0f;
                dry[i] = water ? 0f : Far;
            }
            if (!anyWet) return inland ??= Flat(.5f - Far);
            if (!anyDry) return atSea ??= Flat(Far - .5f);
            Sweep(wet, Side, HugeStep);
            Sweep(dry, Side, HugeStep);
            float[] d = Rimmed;
            for (int i = 0; i < d.Length; i++) d[i] = wet[i] > 0f ? wet[i] - .5f : .5f - dry[i];
            // The same gentle blur as for the other sizes, both ways at once.
            var block = new float[Corner * Corner];
            for (int j = 0, o = 0; j < Corner; j++)
            for (int k = 0; k < Corner; k++, o++)
            {
                int i = (j + Spare) * Side + k + Spare;
                float Row(int at) => d[at - 1] + 2f * d[at] + d[at + 1];
                block[o] = (Row(i - Side) + 2f * Row(i) + Row(i + Side)) / 16f;
            }
            return block;
        }

        private float SeaFromAfar(float x, float z)
        {
            float gx = x + world.Half - .5f, gz = z + world.Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz), last = world.Size - 1;
            float fx = gx - ix, fz = gz - iz;
            float At(int a, int b) => a < 0 || b < 0 || a > last || b > last ? 0f : world.Chunks.FarMap(Layer.Sea, a, b);
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return near + (far - near) * fz;
        }
    }
}
