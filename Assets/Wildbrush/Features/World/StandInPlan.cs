using System;

namespace Wildbrush.World
{
    /// <summary>
    /// Hills, lakes, woods, meadows, stones and a coast to try chunks with, until BigMaker lays them. The plan is one
    /// value every 16 m; a chunk blends it a metre at a time and adds a little roughness to the land. Whole numbers
    /// only. No huge world is kept by players yet; once one is, do not change what this lays.
    /// </summary>
    public sealed class StandInPlan : IWorldPlan
    {
        private const int Square = 16, Corners = WorldData.HugeSize / Square + 1;
        /// <summary>Plan heights are 256ths of a metre; below this is a lake.</summary>
        private const int LakeBelow = -256;
        /// <summary>The sea lies east of about here, in metres from the corner.</summary>
        private const int CoastAt = 3040;

        internal static readonly BrushRecipe[] Brushes = { BrushRecipe.Forest, BrushRecipe.Meadow, BrushRecipe.Rocks };

        private readonly int[] height = new int[Corners * Corners], sea = new int[Corners * Corners];
        private readonly int[][] paint = new int[3][];
        private readonly uint salt;

        public StandInPlan(int seed)
        {
            salt = unchecked((uint)seed * 2654435761u + 77u);
            for (int b = 0; b < paint.Length; b++) paint[b] = new int[Corners * Corners];
            for (int j = 0, i = 0; j < Corners; j++)
            for (int k = 0; k < Corners; k++, i++)
            {
                int x = k * Square, z = j * Square;
                // Hills of up to 9 m, hollows down to 3 m.
                int broad = Field.Noise(x, z, 640, salt);
                int small = Field.Noise(x, z, 208, salt + 1);
                height[i] = ((broad - 2048) * 3 + (small - 2048)) * 3 / 8;
                int shore = CoastAt + (Field.Noise(0, z, 416, salt + 3) - 2048) / 12;
                sea[i] = Byte((x - shore) * 16 + 128);
                if (sea[i] > 0 || height[i] < LakeBelow + 64) continue;
                int woods = Byte((Field.Noise(x, z, 320, salt + 4) - 1900) / 2);
                paint[0][i] = woods;
                paint[1][i] = woods > 0 ? 0 : Byte((Field.Noise(x, z, 256, salt + 5) - 2200) / 2);
                paint[2][i] = Byte((Field.Noise(x, z, 144, salt + 6) - 2900) / 2);
            }
        }

        public int Maker => WorldPlans.StandIn;
        public bool Sea => true;
        public bool Cliffs => false;

        /// <summary>A walk on the shore of the stand-in world, for a look at it: <c>-huge</c>.</summary>
        public static WorldData Trial(int seed)
        {
            var world = new WorldData(seed, WorldData.HugeSize, WorldPlans.StandIn);
            float z = 0f, x = CoastAt - 260 - world.Half;
            // The first dry spot walking east from there.
            while (world.Height(x, z) < WorldData.WaterLevel + .5f && x < world.WalkRadius) x += 4f;
            world.Left = new Departure { X = x, Y = world.Height(x, z), Z = z, Yaw = 90f };
            return world;
        }

        private static int Byte(int v) => v < 0 ? 0 : v > 255 ? 255 : v;

        private static int Coarse(int[] of, int x, int z)
        {
            int k = x / Square, j = z / Square, fx = x % Square, fz = z % Square, at = j * Corners + k;
            int near = of[at] * (Square - fx) + of[at + 1] * fx;
            int far = of[at + Corners] * (Square - fx) + of[at + Corners + 1] * fx;
            return (near * (Square - fz) + far * fz) / (Square * Square);
        }

        /// <summary>Whole quarter metres: land nobody shaped by hand.</summary>
        private static short Quarters(int h) => (short)((h >> 6) * 4);

        private static byte Wet(int h) => (byte)Byte((LakeBelow - h) * 2);

        public void Rows(LandChunk into, int cx, int cz, int from, int to)
        {
            byte[] water = into.Maps[(int)Layer.Water], salty = into.Maps[(int)Layer.Sea];
            for (int row = from; row < to; row++)
            for (int col = 0, i = row * LandChunk.Size; col < LandChunk.Size; col++, i++)
            {
                int x = cx * LandChunk.Size + col, z = cz * LandChunk.Size + row;
                int h = Coarse(height, x, z);
                water[i] = Wet(h);
                salty[i] = (byte)Coarse(sea, x, z);
                into.Land[i] = Quarters(h + (Field.Noise(x, z, 24, salt + 2) - 2048) / 12);
                for (int b = 0; b < paint.Length; b++) into.Paint[b][i] = (byte)Coarse(paint[b], x, z);
            }
        }

        public short FarLand(int x, int z) => Quarters(Coarse(height, x, z));

        public byte FarMap(Layer layer, int x, int z) =>
            layer == Layer.Water ? Wet(Coarse(height, x, z)) : layer == Layer.Sea ? (byte)Coarse(sea, x, z) : (byte)0;

        public byte FarPaint(int brush, int x, int z) => (byte)Coarse(paint[brush], x, z);

        public bool PaintWithin(int brush, int x0, int z0, int x1, int z1) => Any(paint[brush], x0, z0, x1, z1);

        public bool SeaWithin(int x0, int z0, int x1, int z1) => Any(sea, x0, z0, x1, z1);

        /// <summary>Is any corner round this rectangle of metres not nothing?</summary>
        private static bool Any(int[] of, int x0, int z0, int x1, int z1)
        {
            int k0 = Math.Max(0, x0 / Square), k1 = Math.Min(Corners - 1, x1 / Square + 1);
            int j0 = Math.Max(0, z0 / Square), j1 = Math.Min(Corners - 1, z1 / Square + 1);
            for (int j = j0; j <= j1; j++)
            for (int k = k0; k <= k1; k++)
                if (of[j * Corners + k] > 0)
                    return true;
            return false;
        }
    }
}
