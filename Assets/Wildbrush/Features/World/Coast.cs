using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// How far every spot is from the sea's shore, worked out from the painted sea: metres, positive
    /// out at sea and negative on land. The depth, the beach, the sand and the foam all follow it.
    /// The idea of a distance field to the waterline is Shadeland's (MIT, see CREDITS.md); there it
    /// is jump flooded on the graphics card, here two sweeps over the grid do it.
    /// </summary>
    public sealed partial class Coast
    {
        /// <summary>Farther than this from the shore no one asks.</summary>
        public const float Far = 32f;
        /// <summary>Beyond this the sea, if it reaches here, goes on to the horizon.</summary>
        private const float RimMargin = 36f;
        /// <summary>156 m in a small world.</summary>
        public float Rim => world.Half - RimMargin;
        public const int Around = 128;
        /// <summary>Metres a cell of the field, and cells each way: coarser in a big world, to keep it quick and small.</summary>
        private int Step => world.Big ? 2 : 1;
        private int N => world.Size / Step;

        private readonly WorldData world;
        private float[] distance, wobbleX, wobbleZ, inSea, onLand;
        private bool dirty = true;
        private bool any;

        /// <summary>For each direction round the world, how much the sea goes on out there, 0 to 1.</summary>
        public readonly float[] Horizon = new float[Around];
        /// <summary>Counts up whenever the shore has moved.</summary>
        public int Version { get; private set; }

        internal Coast(WorldData world) => this.world = world;

        public void Dirty()
        {
            dirty = true;
            if (world.Huge) Forget();
        }

        private readonly System.Diagnostics.Stopwatch since = new System.Diagnostics.Stopwatch();
        /// <summary>While a land stroke goes on the shore is worked out again at most 8 times a second.</summary>
        public bool Lazy;

        private bool Stale => dirty && (!Lazy || !since.IsRunning || since.ElapsedMilliseconds >= 125);

        /// <summary>Is there any sea in this world?</summary>
        public bool Any
        {
            get
            {
                if (world.Huge) return HugeAny;
                if (Stale) Update();
                return any;
            }
        }

        /// <summary>Metres to the shore: positive at sea, negative on land. Without a sea, far inland.</summary>
        public float At(float x, float z)
        {
            if (world.Huge) return HugeAt(x, z);
            if (Stale) Update();
            if (!any) return -Far;
            float gx = (x + world.Half) / Step - .5f, gz = (z + world.Half) / Step - .5f;
            gx = gx < 0f ? 0f : gx > N - 1.001f ? N - 1.001f : gx;
            gz = gz < 0f ? 0f : gz > N - 1.001f ? N - 1.001f : gz;
            int ix = (int)gx, iz = (int)gz, i = iz * N + ix;
            float fx = gx - ix, fz = gz - iz;
            float near = distance[i] + (distance[i + 1] - distance[i]) * fx;
            float far = distance[i + N] + (distance[i + N + 1] - distance[i + N]) * fx;
            return near + (far - near) * fz;
        }

        /// <summary>The direction out to sea; false (and zero) without a sea or a shore near.</summary>
        public bool Seaward(float x, float z, out float dx, out float dz)
        {
            const float e = 1.5f;
            dx = At(x + e, z) - At(x - e, z);
            dz = At(x, z + e) - At(x, z - e);
            var length = (float)Math.Sqrt(dx * dx + dz * dz);
            if (length < 1e-4f)
            {
                dx = dz = 0f;
                return false;
            }
            dx /= length;
            dz /= length;
            return true;
        }

        /// <summary>
        /// How open a spot is to waves, 0 to 1: how much water lies out to sea from it, straight ahead
        /// and to both sides. A narrow inlet or a pond gets little.
        /// </summary>
        public float Openness(float x, float z)
        {
            if (!Any || !Seaward(x, z, out float dx, out float dz)) return 0f;
            const float far = 20f, side = .7071f;
            float Water(float wx, float wz) => Math.Max(0f, Math.Min(1f, At(x + wx * far, z + wz * far) / 12f));
            return (Water(dx, dz) + Water((dx - dz) * side, (dz + dx) * side) + Water((dx + dz) * side, (dz - dx) * side)) / 3f;
        }

        /// <summary>The distance at a cell's middle, for pictures of the whole field.</summary>
        public float Cell(int x, int z)
        {
            if (world.Huge) return HugeAt(x + .5f - world.Half, z + .5f - world.Half);
            if (Stale) Update();
            return any ? distance[z / Step * N + x / Step] : -Far;
        }

        private void Update()
        {
            foreach (bool _ in Updating()) { }
        }

        /// <summary>
        /// The same a piece at a time, for the making of a small world, whose shore nobody else asks for until
        /// the last piece is done. Nothing to do when it is up to date.
        /// </summary>
        internal IEnumerable<bool> Working() => !world.Huge && Stale ? Updating() : System.Linq.Enumerable.Empty<bool>();

        private IEnumerable<bool> Updating()
        {
            dirty = false;
            since.Restart();
            byte[] sea = world.Maps[(int)Layer.Sea];
            bool painted = false;
            foreach (byte v in sea)
                if (v >= 100)
                {
                    painted = true;
                    break;
                }
            if (!painted)
            {
                if (!any) yield break;
                any = false;
                Array.Clear(Horizon, 0, Horizon.Length);
                Version++;
                yield break;
            }
            if (distance == null || distance.Length != N * N)
            {
                distance = new float[N * N];
                inSea = new float[N * N];
                onLand = new float[N * N];
                wobbleX = new float[N * N];
                wobbleZ = new float[N * N];
                for (int z = 0; z < N; z += Band)
                {
                    Wander(z, Math.Min(N, z + Band));
                    yield return true;
                }
            }
            any = true;
            float rim = Rim;
            for (int z = 0; z < N; z += Band)
            {
                Mark(z, Math.Min(N, z + Band), rim);
                yield return true;
            }
            Sweep(inSea, N, Step);
            yield return true;
            Sweep(onLand, N, Step);
            yield return true;
            for (int i = 0; i < distance.Length; i++)
                distance[i] = inSea[i] > 0f ? inSea[i] - .5f : .5f - onLand[i];
            Soften();
            var raw = new float[Around];
            for (int a = 0; a < Around; a++)
            {
                double turn = a * Math.PI * 2 / Around;
                int x = (int)((Math.Sin(turn) * (rim - 2f) + world.Half) / Step), z = (int)((Math.Cos(turn) * (rim - 2f) + world.Half) / Step);
                raw[a] = Noise.Smooth(-6f, 3f, distance[z * N + x]);
            }
            // The far woods taper towards the sea; a narrow gap must not leave a lone pillar of them.
            const int spread = 9;
            for (int a = 0; a < Around; a++)
            {
                float sum = 0f;
                for (int k = -spread; k <= spread; k++)
                    sum += raw[(a + k + Around) % Around] * (spread + 1 - Math.Abs(k));
                Horizon[a] = sum / ((spread + 1) * (spread + 1));
            }
            Version++;
        }

        /// <summary>Rows of the field between two pauses.</summary>
        private const int Band = 24;

        private void Wander(int from, int to)
        {
            for (int z = from; z < to; z++)
            for (int x = 0; x < N; x++)
            {
                // A coast wanders; a straight drag must not leave a ruled edge.
                float wx = (x + .5f) * Step - world.Half, wz = (z + .5f) * Step - world.Half;
                wobbleX[z * N + x] = (Noise.Value(wx * .11f + 3f, wz * .11f) - .5f) * 6f + (Noise.Value(wx * .37f, wz * .37f) - .5f) * 1.6f;
                wobbleZ[z * N + x] = (Noise.Value(wz * .11f + 40f, wx * .11f) - .5f) * 6f + (Noise.Value(wz * .37f + 9f, wx * .37f) - .5f) * 1.6f;
            }
        }

        private void Mark(int from, int to, float rim)
        {
            for (int z = from, i = from * N; z < to; z++)
            for (int x = 0; x < N; x++, i++)
            {
                float wx = (x + .5f) * Step - world.Half, wz = (z + .5f) * Step - world.Half;
                float r = wx * wx + wz * wz, ragged = 1f;
                if (r > rim * rim)
                {
                    // Beyond the rim: what the rim has, unwandering, so that no dry specks lie out at sea.
                    float pull = rim / (float)Math.Sqrt(r);
                    wx *= pull;
                    wz *= pull;
                    ragged = 0f;
                }
                bool wet = world.Sample(Layer.Sea, wx + wobbleX[i] * ragged, wz + wobbleZ[i] * ragged) >= 100f;
                inSea[i] = wet ? Far : 0f;
                onLand[i] = wet ? 0f : Far;
            }
        }

        /// <summary>Spread the zeros outwards: each cell takes its nearest neighbour's distance and a step.</summary>
        private static void Sweep(float[] d, int N, int step)
        {
            float side = step, across = 1.4142f * step;
            for (int z = 0, i = 0; z < N; z++)
            for (int x = 0; x < N; x++, i++)
            {
                float v = d[i];
                if (v <= 0f) continue;
                if (x > 0 && d[i - 1] + side < v) v = d[i - 1] + side;
                if (z > 0)
                {
                    if (d[i - N] + side < v) v = d[i - N] + side;
                    if (x > 0 && d[i - N - 1] + across < v) v = d[i - N - 1] + across;
                    if (x < N - 1 && d[i - N + 1] + across < v) v = d[i - N + 1] + across;
                }
                d[i] = v;
            }
            for (int z = N - 1, i = N * N - 1; z >= 0; z--)
            for (int x = N - 1; x >= 0; x--, i--)
            {
                float v = d[i];
                if (v <= 0f) continue;
                if (x < N - 1 && d[i + 1] + side < v) v = d[i + 1] + side;
                if (z < N - 1)
                {
                    if (d[i + N] + side < v) v = d[i + N] + side;
                    if (x < N - 1 && d[i + N + 1] + across < v) v = d[i + N + 1] + across;
                    if (x > 0 && d[i + N - 1] + across < v) v = d[i + N - 1] + across;
                }
                d[i] = v;
            }
        }

        /// <summary>One gentle blur, so the steps of the grid do not show in the foam.</summary>
        private void Soften()
        {
            for (int z = 0; z < N; z++)
            for (int x = 1, i = z * N + 1; x < N - 1; x++, i++)
                inSea[i] = (distance[i - 1] + 2f * distance[i] + distance[i + 1]) * .25f;
            for (int z = 1; z < N - 1; z++)
            for (int x = 1, i = z * N + 1; x < N - 1; x++, i++)
                distance[i] = (inSea[i - N] + 2f * inSea[i] + inSea[i + N]) * .25f;
        }
    }
}
