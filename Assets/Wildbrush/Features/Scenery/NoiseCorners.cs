using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The numbers under the shaders' value noise (ns in Resources/Air.hlsl), 256 by 256 cells: in each point the four
    /// corners of its cell (Hash21 there), so that a shader reads once where it would work out four of them.
    /// </summary>
    public static class NoiseCorners
    {
        public const int Side = 256;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Give()
        {
            var map = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true)
            {
                name = "Noise corners", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            map.SetPixels32(Pixels());
            map.Apply(false, true);
            Shader.SetGlobalTexture("_NoiseCorners", map);
        }

        public static Color32[] Pixels()
        {
            var pixels = new Color32[Side * Side];
            for (int j = 0; j < Side; j++)
            for (int i = 0; i < Side; i++)
                pixels[j * Side + i] = new Color32(At(i, j), At(i + 1, j), At(i, j + 1), At(i + 1, j + 1));
            return pixels;
        }

        /// <summary>Round the middle of the land the same as Hash21, repeated from there on.</summary>
        private static byte At(int i, int j)
        {
            int x = (i + Side / 2 & Side - 1) - Side / 2, y = (j + Side / 2 & Side - 1) - Side / 2;
            unchecked
            {
                uint h = (uint)(x + 32768) * 1597334673u ^ (uint)(y + 32768) * 3812015801u;
                h = (h ^ (h >> 16)) * 1597334673u;
                return (byte)(h >> 24);
            }
        }
    }
}
