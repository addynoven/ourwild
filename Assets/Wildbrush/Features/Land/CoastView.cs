using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// Tells the shaders where the sea and the cliffs are: a picture of the distance to the shore, a
    /// strip of how far the sea goes on in each direction, and the rings where the water is touched.
    /// </summary>
    public sealed class CoastView
    {
        private const int N = WorldData.Size, MostRings = 16;

        private readonly Texture2D map, rim;
        private readonly Color32[] pixels = new Color32[N * N];
        private readonly Color32[] rimPixels = new Color32[Coast.Around];
        /// <summary>The shore as last shown, in quarter metres, to find what moved.</summary>
        private readonly sbyte[] shown = new sbyte[N * N];
        private readonly Vector4[] rings = new Vector4[MostRings];
        private int version = -1, ringAt;
        private bool cliffs;
        private WorldData world;
        /// <summary>Painted ground as three weights; made when the first paint appears.</summary>
        private Texture2D ground;
        private Color32[] groundPixels;

        public CoastView()
        {
            map = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            rim = new Texture2D(Coast.Around, 1, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            Shader.SetGlobalTexture("_SeaMap", map);
            Shader.SetGlobalTexture("_SeaRim", rim);
            Shader.SetGlobalFloat("_RippleCount", 0f);
            Shader.SetGlobalFloat("_WaterDetail", 1f);
        }

        public void Load(WorldData next)
        {
            world = next;
            version = -1;
            cliffs = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = default;
                shown[i] = -96;
            }
            Cliffs(0, 0, N - 1, N - 1);
            Shore(out Area sea, out _);
            Open(sea);
            Ground(0, 0, N - 1, N - 1);
            map.SetPixels32(pixels);
            map.Apply(false);
        }

        /// <summary>
        /// After painting: brings the pictures up to date. <paramref name="moved"/> is where the shore
        /// moved; true when the sea on the horizon changed, so the land beyond must be built again.
        /// </summary>
        public bool Touch(Area area, out Area moved)
        {
            int Index(float v) => Mathf.Clamp(Mathf.FloorToInt(v + WorldData.Half), 0, N - 1);
            bool dry = Cliffs(Index(area.MinX - 6), Index(area.MinZ - 6), Index(area.MaxX + 6), Index(area.MaxZ + 6));
            bool horizon = Shore(out moved, out bool shore);
            if (shore) Open(moved);
            Ground(Index(area.MinX - 1), Index(area.MinZ - 1), Index(area.MaxX + 1), Index(area.MaxZ + 1));
            if (dry || shore)
            {
                map.SetPixels32(pixels);
                map.Apply(false);
            }
            return horizon;
        }

        private bool Cliffs(int x0, int z0, int x1, int z1)
        {
            byte[] painted = world.Maps[(int)Layer.Cliff];
            if (!cliffs)
            {
                foreach (byte v in painted)
                    if (v > 0)
                    {
                        cliffs = true;
                        break;
                    }
                Shader.SetGlobalFloat("_HasCliff", cliffs ? 1f : 0f);
                if (!cliffs) return false;
            }
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                pixels[z * N + x].g = (byte)(world.CliffAt(x + .5f - WorldData.Half, z + .5f - WorldData.Half) * 255f + .5f);
            return true;
        }

        private bool Shore(out Area moved, out bool changed)
        {
            moved = new Area();
            changed = false;
            Coast coast = world.Coast;
            bool any = coast.Any;
            Shader.SetGlobalFloat("_HasSea", any ? 1f : 0f);
            if (coast.Version == version) return false;
            version = coast.Version;
            int x0 = N, z0 = N, x1 = -1, z1 = -1;
            for (int z = 0, i = 0; z < N; z++)
            for (int x = 0; x < N; x++, i++)
            {
                float d = any ? coast.Cell(x, z) : -Coast.Far;
                var quarters = (sbyte)Mathf.Clamp(Mathf.RoundToInt(d * 4f), -96, 96);
                if (quarters == shown[i]) continue;
                shown[i] = quarters;
                pixels[i].r = (byte)Mathf.Clamp(Mathf.RoundToInt((d / 32f + .5f) * 255f), 0, 255);
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (z < z0) z0 = z;
                if (z > z1) z1 = z;
            }
            if (x1 >= 0)
            {
                changed = true;
                moved = new Area { MinX = x0 - WorldData.Half, MinZ = z0 - WorldData.Half, MaxX = x1 + 1 - WorldData.Half, MaxZ = z1 + 1 - WorldData.Half };
            }
            bool horizon = false;
            for (int a = 0; a < Coast.Around; a++)
            {
                var v = (byte)(coast.Horizon[a] * 255f);
                if (rimPixels[a].r != v) horizon = true;
                rimPixels[a] = new Color32(v, v, v, 255);
            }
            if (horizon)
            {
                rim.SetPixels32(rimPixels);
                rim.Apply(false);
            }
            return horizon;
        }

        /// <summary>Openness to waves, near the shore, round where the shore moved.</summary>
        private void Open(Area moved)
        {
            if (moved.Empty) return;
            const float reach = 24f;
            int Index(float v) => Mathf.Clamp(Mathf.FloorToInt(v + WorldData.Half), 0, N - 1);
            Coast coast = world.Coast;
            for (int z = Index(moved.MinZ - reach); z <= Index(moved.MaxZ + reach); z++)
            for (int x = Index(moved.MinX - reach); x <= Index(moved.MaxX + reach); x++)
            {
                float wx = x + .5f - WorldData.Half, wz = z + .5f - WorldData.Half;
                pixels[z * N + x].b = Mathf.Abs(coast.At(wx, wz)) < 16f ? (byte)(coast.Openness(wx, wz) * 255f + .5f) : (byte)0;
            }
        }

        private void Ground(int x0, int z0, int x1, int z1)
        {
            byte[] painted = world.Maps[(int)Layer.Ground];
            if (ground == null)
            {
                bool any = false;
                foreach (byte v in painted)
                    if (v != 0)
                    {
                        any = true;
                        break;
                    }
                Shader.SetGlobalFloat("_HasPaint", any ? 1f : 0f);
                if (!any) return;
                ground = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                groundPixels = new Color32[N * N];
                Shader.SetGlobalTexture("_GroundMap", ground);
                x0 = z0 = 0;
                x1 = z1 = N - 1;
            }
            Shader.SetGlobalFloat("_HasPaint", 1f);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                byte cell = painted[z * N + x];
                var strength = (byte)(GroundPaint.Strength(cell) * 255 / GroundPaint.Strongest);
                GroundKind kind = GroundPaint.Kind(cell);
                groundPixels[z * N + x] = new Color32(kind == GroundKind.Sand ? strength : (byte)0,
                    kind == GroundKind.Grass ? strength : (byte)0, kind == GroundKind.Rock ? strength : (byte)0, 255);
            }
            ground.SetPixels32(groundPixels);
            ground.Apply(false);
        }

        /// <summary>A ring spreading from where the water was touched.</summary>
        public void Ripple(float x, float z, float strength)
        {
            rings[ringAt] = new Vector4(x, z, Time.time, strength);
            ringAt = (ringAt + 1) % MostRings;
            Shader.SetGlobalVectorArray("_Ripples", rings);
            Shader.SetGlobalFloat("_RippleCount", MostRings);
        }
    }
}
