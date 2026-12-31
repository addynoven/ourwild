namespace Wildbrush.World
{
    /// <summary>
    /// Hills and lakes to try chunks with, until BigMaker lays them. The plan is one height every 16 m; a chunk
    /// blends it a metre at a time and adds a little roughness. Whole numbers only. Do not change what it lays:
    /// kept worlds are laid again from it.
    /// </summary>
    public sealed class StandInPlan : IWorldPlan
    {
        private const int Square = 16, Corners = WorldData.HugeSize / Square + 1;
        /// <summary>Plan heights are 256ths of a metre; below this is a lake.</summary>
        private const int LakeBelow = -256;

        private readonly int[] height = new int[Corners * Corners];
        private readonly uint salt;

        public StandInPlan(int seed)
        {
            salt = unchecked((uint)seed * 2654435761u + 77u);
            for (int j = 0, i = 0; j < Corners; j++)
            for (int k = 0; k < Corners; k++, i++)
            {
                // Hills of up to 9 m, hollows down to 3 m.
                int broad = Field.Noise(k * Square, j * Square, 640, salt);
                int small = Field.Noise(k * Square, j * Square, 208, salt + 1);
                height[i] = ((broad - 2048) * 3 + (small - 2048)) * 3 / 8;
            }
        }

        public int Maker => WorldPlans.StandIn;

        private int Coarse(int x, int z)
        {
            int k = x / Square, j = z / Square, fx = x % Square, fz = z % Square, at = j * Corners + k;
            int near = height[at] * (Square - fx) + height[at + 1] * fx;
            int far = height[at + Corners] * (Square - fx) + height[at + Corners + 1] * fx;
            return (near * (Square - fz) + far * fz) / (Square * Square);
        }

        /// <summary>Whole quarter metres: land nobody shaped by hand.</summary>
        private static short Quarters(int h) => (short)((h >> 6) * 4);

        private static byte Wet(int h)
        {
            int v = (LakeBelow - h) * 2;
            return (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
        }

        public void Rows(LandChunk into, int cx, int cz, int from, int to)
        {
            byte[] water = into.Maps[(int)Layer.Water];
            for (int row = from; row < to; row++)
            for (int col = 0, i = row * LandChunk.Size; col < LandChunk.Size; col++, i++)
            {
                int x = cx * LandChunk.Size + col, z = cz * LandChunk.Size + row;
                int h = Coarse(x, z);
                water[i] = Wet(h);
                into.Land[i] = Quarters(h + (Field.Noise(x, z, 24, salt + 2) - 2048) / 12);
            }
        }

        public short FarLand(int x, int z) => Quarters(Coarse(x, z));

        public byte FarMap(Layer layer, int x, int z) => layer == Layer.Water ? Wet(Coarse(x, z)) : (byte)0;
    }
}
