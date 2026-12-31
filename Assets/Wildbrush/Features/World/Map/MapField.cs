using System;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// What the world is like, cell by cell (the world's own one metre grid), as the map and the names
    /// see it. A change of a small area is read again for that area alone.
    /// </summary>
    public sealed class MapField
    {
        /// <summary>Cells each way: the world's own, but a huge world's every fourth.</summary>
        public readonly int N;
        /// <summary>Metres a cell is wide.</summary>
        public readonly int Cell;

        /// <summary>Metres of ground, and the same gently blurred for shading and height lines.</summary>
        public float[] Height { get; private set; }
        public float[] Smooth { get; private set; }
        /// <summary>Metres of water over the ground: positive under water.</summary>
        public float[] Wet { get; private set; }
        /// <summary>Metres inland to sea, positive at sea.</summary>
        public float[] Shore { get; private set; }
        /// <summary>0 to 1.</summary>
        public float[] Woods { get; private set; }
        public float[] Meadow { get; private set; }
        public float[] Rock { get; private set; }
        public float[] Sand { get; private set; }
        public float[] Grass { get; private set; }

        public readonly WorldData World;

        public MapField(WorldData world)
        {
            World = world;
            Cell = world.Huge ? 4 : 1;
            N = world.Size / Cell;
            float[] Grid() => new float[N * N];
            Height = Grid();
            Smooth = Grid();
            Wet = Grid();
            Shore = Grid();
            Woods = Grid();
            Meadow = Grid();
            Rock = Grid();
            Sand = Grid();
            Grass = Grid();
            row = Grid();
        }

        /// <summary>Look at the world only every so many metres and give the cells between the same: for a map of
        /// a big world, where a pixel is several metres wide.</summary>
        public int Step = 1;

        public void Read() => Read(0, 0, N - 1, N - 1);

        /// <summary>Read these cells (both ends included) again.</summary>
        public void Read(int x0, int z0, int x1, int z1)
        {
            Look();
            ReadCells(x0, z0, x1, z1);
            Blur(x0 - 2, z0 - 2, x1 + 2, z1 + 2);
        }

        private WorldData seen;

        /// <summary>Look at the world as it is now. A huge one is looked at from afar, which lays nothing.</summary>
        internal void Look() => seen = World.Afar();

        /// <summary>All of <see cref="Read(int, int, int, int)"/> but the blur, which needs the neighbours read too.</summary>
        internal void ReadCells(int x0, int z0, int x1, int z1)
        {
            x0 = Math.Max(0, x0);
            z0 = Math.Max(0, z0);
            x1 = Math.Min(N - 1, x1);
            z1 = Math.Min(N - 1, z1);
            WorldData world = seen ??= World.Afar();
            bool cliffs = world.AnyCliff, sea = world.Coast.Any;
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int i = cz * N + cx;
                // The first cell of each small square is looked at, the others copy it.
                int ax = Math.Max(x0, cx - cx % Step), az = Math.Max(z0, cz - cz % Step);
                if (ax != cx || az != cz)
                {
                    int from = az * N + ax;
                    Height[i] = Height[from];
                    Wet[i] = Wet[from];
                    Shore[i] = Shore[from];
                    Woods[i] = Woods[from];
                    Meadow[i] = Meadow[from];
                    Rock[i] = Rock[from];
                    Sand[i] = Sand[from];
                    Grass[i] = Grass[from];
                    continue;
                }
                float x = (cx + .5f) * Cell - World.Half, z = (cz + .5f) * Cell - World.Half;
                // The one metre cell of the world that stands for this one.
                int wx = cx * Cell + Cell / 2, wz = cz * Cell + Cell / 2;
                float h = world.Height(x, z);
                float shore = sea ? world.Shore(x, z) : -Coast.Far;
                Height[i] = h;
                Wet[i] = WorldData.WaterLevel - h;
                Shore[i] = shore;

                float woods = 0f, meadow = 0f, stones = 0f;
                foreach (PaintLayer layer in world.Painted)
                {
                    BrushRecipe recipe = layer.Recipe;
                    if (recipe == null) continue;
                    float v = layer.At(wx, wz) / 255f;
                    if (v <= 0f) continue;
                    if (recipe.Woods) woods = Math.Max(woods, v);
                    else if (recipe.Ground == GroundLook.Meadow) meadow = Math.Max(meadow, v);
                    else if (recipe.Ground == GroundLook.Stones) stones = Math.Max(stones, v);
                }

                float sand = 0f, grass = 0f;
                byte paint = world.MapCell(Layer.Ground, wx, wz);
                if (paint != 0)
                {
                    float strength = GroundPaint.Strength(paint) / (float)GroundPaint.Strongest;
                    GroundKind kind = GroundPaint.Kind(paint);
                    if (kind == GroundKind.Sand) sand = strength;
                    else if (kind == GroundKind.Grass) grass = strength;
                    else if (kind == GroundKind.Rock) stones = Math.Max(stones, strength);
                }
                if (shore > -6f && shore <= 1f) sand = Math.Max(sand, Noise.Smooth(-6f, -3.5f, shore));
                if (cliffs)
                {
                    float cliff = world.CliffAt(x, z);
                    stones = Math.Max(stones, Noise.Smooth(.12f, .45f, cliff));
                }
                // Past the walking ground the land rises into wooded hills.
                float r = (float)Math.Sqrt(x * x + z * z);
                float far = Noise.Smooth(World.WalkRadius + 2f, World.WalkRadius + 30f, r + (Noise.Value(x * .05f, z * .05f) - .5f) * 30f);
                if (far > 0f && shore < -4f) woods = Math.Max(woods, far * (.55f + .45f * Noise.Value(x * .04f + 9f, z * .04f)));

                Woods[i] = woods;
                Meadow[i] = meadow;
                Rock[i] = stones;
                Sand[i] = sand;
                Grass[i] = grass;
            }
        }

        private const int Reach = 2;
        private float[] row;

        internal void Blur(int x0, int z0, int x1, int z1)
        {
            x0 = Math.Max(0, x0);
            z0 = Math.Max(0, z0);
            x1 = Math.Min(N - 1, x1);
            z1 = Math.Min(N - 1, z1);
            for (int z = Math.Max(0, z0 - Reach); z <= Math.Min(N - 1, z1 + Reach); z++)
            for (int x = x0; x <= x1; x++)
            {
                float sum = 0f;
                for (int k = -Reach; k <= Reach; k++)
                    sum += Math.Max(WorldData.WaterLevel, Height[z * N + Math.Max(0, Math.Min(N - 1, x + k))]);
                row[z * N + x] = sum / (2 * Reach + 1);
            }
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float sum = 0f;
                for (int k = -Reach; k <= Reach; k++) sum += row[Math.Max(0, Math.Min(N - 1, z + k)) * N + x];
                Smooth[z * N + x] = sum / (2 * Reach + 1);
            }
        }

        /// <summary>One of this look's fields at a point in metres.</summary>
        public float Of(float[] field, float x, float z) => At(field, x / Cell, z / Cell);

        /// <summary>A field blended between cell middles, at a point in metres (in cells, where a cell is wider).</summary>
        public static float At(float[] field, float x, float z)
        {
            // The field is square and centred, so its length says how large it is.
            int N = (int)Math.Round(Math.Sqrt(field.Length));
            float gx = x + N / 2f - .5f, gz = z + N / 2f - .5f;
            gx = gx < 0f ? 0f : gx > N - 1.001f ? N - 1.001f : gx;
            gz = gz < 0f ? 0f : gz > N - 1.001f ? N - 1.001f : gz;
            int ix = (int)gx, iz = (int)gz, i = iz * N + ix;
            float fx = gx - ix, fz = gz - iz;
            float near = field[i] + (field[i + 1] - field[i]) * fx;
            float far = field[i + N] + (field[i + N + 1] - field[i + N]) * fx;
            return near + (far - near) * fz;
        }
    }
}
