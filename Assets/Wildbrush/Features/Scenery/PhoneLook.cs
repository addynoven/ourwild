using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The cheaper way of drawing for a phone: one switch for the shaders (keyword WILDBRUSH_PHONE) and the
    /// code. The computer and the browser never turn it on.
    /// </summary>
    public static class PhoneLook
    {
        public static bool On { get; private set; }
        /// <summary>Test builds: draw as before the phone path, for pictures to compare.</summary>
        public static bool Never { get; set; }

        public static void Start()
        {
            On = Application.platform == RuntimePlatform.Android && !Never;
            if (!On) return;
            Shader.SetGlobalTexture("_NoiseMap", Noise());
            Shader.EnableKeyword("WILDBRUSH_PHONE");
        }

        /// <summary>The corners of the shaders' value noise (Hash21 in Resources/Air.hlsl), 256 by 256.</summary>
        private static Texture2D Noise()
        {
            const int Side = 256;
            var pixels = new byte[Side * Side];
            for (int j = 0; j < Side; j++)
            for (int i = 0; i < Side; i++)
            {
                int x = i < Side / 2 ? i : i - Side, y = j < Side / 2 ? j : j - Side;
                unchecked
                {
                    uint h = (uint)(x + 32768) * 1597334673u ^ (uint)(y + 32768) * 3812015801u;
                    h = (h ^ (h >> 16)) * 1597334673u;
                    pixels[j * Side + i] = (byte)(h >> 24);
                }
            }
            var noise = new Texture2D(Side, Side, TextureFormat.R8, false, true)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            noise.LoadRawTextureData(pixels);
            noise.Apply(false, true);
            return noise;
        }
    }
}
