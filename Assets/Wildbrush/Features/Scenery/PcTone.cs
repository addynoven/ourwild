using UnityEngine;

namespace Wildbrush.Scenery
{
    // The colour the PC look gives each brightness, one row per state. PcAir.shader lays a pixel of some brightness
    // between the two colours of about that brightness, so each row must grow brighter from end to end.
    public static class PcTone
    {
        public const int Steps = 9;

        public static readonly int[] Day = { 0x000226, 0x010935, 0x02153f, 0x0a2647, 0x1f3853, 0x3b546e, 0x5c85a3, 0x87bdcf, 0xd0e8dc };
        public static readonly int[] Evening = { 0x000122, 0x010741, 0x051249, 0x111e56, 0x26316c, 0x355294, 0x5b7fb9, 0xc9a3b6, 0xfcdbc1 };
        public static readonly int[] Night = { 0x00012c, 0x000644, 0x021152, 0x09205f, 0x212f6b, 0x155ca9, 0x188dd1, 0x60b8e8, 0xc0e4f8 };
        public static readonly int[] RoomNight = { 0x00022b, 0x010546, 0x050c62, 0x191a64, 0x312c70, 0x3f3e7b, 0x718ed6, 0x89a1db, 0xe0e8ff };

        private static readonly Vector4[] outside = new Vector4[Steps];
        private static readonly Vector4[] inside = new Vector4[Steps];

        public static Color Of(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        // low: how low the sun stands; night: how dark it is; rain: a rainy evening turns towards the blue night row.
        public static void Blend(float low, float night, float rain)
        {
            for (int k = 0; k < Steps; k++)
            {
                Color row = Color.Lerp(Color.Lerp(Of(Day[k]), Of(Evening[k]), low), Of(Night[k]), Mathf.Max(night, rain * low * .8f));
                outside[k] = row;
                inside[k] = Of(RoomNight[k]);
            }
            Shader.SetGlobalVectorArray("_PcTone", outside);
            Shader.SetGlobalVectorArray("_PcToneRoom", inside);
        }
    }
}
