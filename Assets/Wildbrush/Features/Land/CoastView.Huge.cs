using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// A huge world's pictures of sea, cliffs and painted ground: 1 km round the walker at 2 m a texel, moved
    /// along a strip at a time. The shaders find them by _ShadeRect, as they find the whole pictures of others.
    /// </summary>
    public sealed partial class CoastView
    {
        private const int Texels = 512, TexelSize = 2, Stride = 32;
        /// <summary>The window's first texel, counted from the world's corner; -1 before the first look.</summary>
        private int windowX = -1, windowZ;
        private WorldData afar;
        private bool anyGround;

        /// <summary>Once a frame: the window follows. All of it anew after a jump.</summary>
        public void Follow(Vector3 focus, bool all)
        {
            int Wanted(float v) => Mathf.Clamp(Mathf.RoundToInt(((v + world.Half) / TexelSize - Texels / 2f) / Stride) * Stride,
                0, world.Size / TexelSize - Texels);
            int x = Wanted(focus.x), z = Wanted(focus.z);
            // WorldView sets _ShadeRect for the whole world when it loads: say the window's again.
            if (x == windowX && z == windowZ)
            {
                if (all) Say();
                return;
            }
            long from = LandCost.Start();
            bool far = windowX < 0 || Mathf.Abs(x - windowX) >= Texels / 2 || Mathf.Abs(z - windowZ) >= Texels / 2;
            if (far)
            {
                afar = world.Afar();
                anyGround = false;
                windowX = x;
                windowZ = z;
                Fill(0, 0, Texels, Texels);
            }
            else
            {
                // One strip a time: sideways first, then forwards.
                int dx = Mathf.Clamp(x - windowX, -Stride, Stride), dz = dx != 0 ? 0 : Mathf.Clamp(z - windowZ, -Stride, Stride);
                Slide(pixels, dx, dz);
                if (groundPixels != null) Slide(groundPixels, dx, dz);
                windowX += dx;
                windowZ += dz;
                if (dx != 0) Fill(dx > 0 ? Texels - dx : 0, 0, dx > 0 ? Texels : -dx, Texels);
                else Fill(0, dz > 0 ? Texels - dz : 0, Texels, dz > 0 ? Texels : -dz);
            }
            Show();
            LandCost.Stop("land: sea window", from);
        }

        private static void Slide(Color32[] of, int dx, int dz)
        {
            if (dx != 0)
                for (int row = 0; row < Texels; row++)
                    System.Array.Copy(of, row * Texels + Mathf.Max(dx, 0), of, row * Texels + Mathf.Max(-dx, 0), Texels - Mathf.Abs(dx));
            else
                System.Array.Copy(of, Mathf.Max(dz, 0) * Texels, of, Mathf.Max(-dz, 0) * Texels, (Texels - Mathf.Abs(dz)) * Texels);
        }

        /// <summary>Texels of the window, from x0 up to before x1.</summary>
        private void Fill(int x0, int z0, int x1, int z1)
        {
            Coast coast = world.Coast;
            bool sea = coast.Any, cliff = afar.AnyCliff;
            for (int z = z0; z < z1; z++)
            for (int x = x0; x < x1; x++)
            {
                int i = z * Texels + x, cx = (windowX + x) * TexelSize + 1, cz = (windowZ + z) * TexelSize + 1;
                float wx = cx - world.Half, wz = cz - world.Half;
                float d = sea ? coast.At(wx, wz) : -Coast.Far;
                pixels[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt((d / 32f + .5f) * 255f), 0, 255),
                    cliff ? (byte)(afar.CliffAt(wx, wz) * 255f + .5f) : (byte)0,
                    sea && Mathf.Abs(d) < 16f ? (byte)(coast.Openness(wx, wz) * 255f + .5f) : (byte)0, 0);
                byte cell = afar.MapCell(Layer.Ground, cx, cz);
                if (cell == 0 && groundPixels == null) continue;
                if (groundPixels == null) groundPixels = new Color32[Texels * Texels];
                anyGround |= cell != 0;
                var strength = (byte)(GroundPaint.Strength(cell) * 255 / GroundPaint.Strongest);
                GroundKind kind = GroundPaint.Kind(cell);
                groundPixels[i] = new Color32(kind == GroundKind.Sand ? strength : (byte)0,
                    kind == GroundKind.Grass ? strength : (byte)0, kind == GroundKind.Rock ? strength : (byte)0, 255);
            }
        }

        private void Show()
        {
            Coast coast = world.Coast;
            map.SetPixels32(pixels);
            map.Apply(false);
            if (groundPixels != null)
            {
                if (ground == null)
                {
                    ground = new Texture2D(Texels, Texels, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                    Shader.SetGlobalTexture("_GroundMap", ground);
                }
                ground.SetPixels32(groundPixels);
                ground.Apply(false);
            }
            for (int a = 0; a < Coast.Around; a++)
            {
                var v = (byte)(coast.Horizon[a] * 255f);
                rimPixels[a] = new Color32(v, v, v, 255);
            }
            rim.SetPixels32(rimPixels);
            rim.Apply(false);
            Say();
        }

        private void Say()
        {
            Shader.SetGlobalFloat("_HasSea", world.Coast.Any ? 1f : 0f);
            Shader.SetGlobalFloat("_HasCliff", afar.AnyCliff ? 1f : 0f);
            Shader.SetGlobalFloat("_HasPaint", anyGround ? 1f : 0f);
            Shader.SetGlobalVector("_ShadeRect", new Vector4(windowX * TexelSize - world.Half, windowZ * TexelSize - world.Half, 1f / (Texels * TexelSize), 0));
        }

        /// <summary>Something here was painted or shaped.</summary>
        private bool TouchHuge(Area area, out Area moved)
        {
            const float round = Coast.Far + 2f;
            moved = new Area { MinX = area.MinX - round, MinZ = area.MinZ - round, MaxX = area.MaxX + round, MaxZ = area.MaxZ + round };
            spray.Changed();
            if (windowX < 0) return false;
            afar = world.Afar();
            int Index(float v, int first) => Mathf.Clamp(Mathf.FloorToInt((v + world.Half) / TexelSize) - first, 0, Texels - 1);
            Fill(Index(moved.MinX, windowX), Index(moved.MinZ, windowZ), Index(moved.MaxX, windowX) + 1, Index(moved.MaxZ, windowZ) + 1);
            Show();
            return false;
        }
    }
}
