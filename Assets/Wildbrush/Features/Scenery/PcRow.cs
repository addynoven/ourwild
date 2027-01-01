using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// One time of day of the painted PC look (PcAir.shader, pass 6): the sky by the angle to the sun, the mist, the
    /// colour of things by their brightness. Each stop is a place along its ramp and a colour. The evening has its
    /// row; day, night and sunrise still have the graded look and get rows of their own here later.
    /// </summary>
    public sealed class PcRow
    {
        private const int Stops = 8;

        private readonly (float at, int rgb)[] skyLow, skyHigh, mist, crown, shade, warm;
        private readonly Vector4 air, rest;
        private readonly int cloud, strip;

        private PcRow((float, int)[] skyLow, (float, int)[] skyHigh, (float, int)[] mist, (float, int)[] crown,
            (float, int)[] shade, (float, int)[] warm, Vector4 air, Vector4 rest, int cloud, int strip)
        {
            this.skyLow = skyLow;
            this.skyHigh = skyHigh;
            this.mist = mist;
            this.crown = crown;
            this.shade = shade;
            this.warm = warm;
            this.air = air;
            this.rest = rest;
            this.cloud = cloud;
            this.strip = strip;
        }

        public static readonly PcRow Evening = new PcRow(
            // Degrees away from the sun: low in the sky, then high up.
            new[] { (0f, 0xfff0c4), (14f, 0xffdcb6), (28f, 0xffc4b0), (45f, 0xf2a0a8), (62f, 0xb98abb), (85f, 0x6f86c8), (120f, 0x3f6cb8) },
            new[] { (0f, 0xffc894), (16f, 0xfbab96), (32f, 0xe28ea0), (50f, 0xa87bb0), (72f, 0x6a72b4), (95f, 0x3f62ac), (120f, 0x26489a) },
            // The mist low down (bluer than painted on the side away from the sun) and up in the crowns.
            new[] { (0f, 0x7f9ae6), (14f, 0x5f95e6), (28f, 0x3a8ce2), (45f, 0x1f7cdc), (62f, 0x1270d0), (95f, 0x0c56b6) },
            new[] { (0f, 0xee8c86), (14f, 0xdc7a8a), (28f, 0xa968a0), (45f, 0x5f5fae), (62f, 0x2a52a8), (95f, 0x123f96) },
            // Brightness of the thing: in shade, and where the sun lies on it.
            new[] { (0f, 0x00001a), (.12f, 0x000535), (.3f, 0x03124f), (.55f, 0x0d2a72), (1f, 0x2a56a8) },
            new[] { (0f, 0x05062a), (.12f, 0x141a50), (.3f, 0x39356f), (.55f, 0x7a5a80), (1f, 0xd79a8c) },
            // Mist: metres of its thickness, metres clear before it, metres it lies high, how full at the ground.
            new Vector4(42f, 9f, 5f, .9f),
            // The crowns' colour, the sun's patches, clouds, bloom.
            new Vector4(.75f, .55f, .9f, .35f),
            0xfff1da, 0xb0686c);

        private static readonly Vector4[] stops = new Vector4[Stops];

        private static void Send(string name, (float at, int rgb)[] ramp)
        {
            for (int k = 0; k < Stops; k++)
            {
                var (at, rgb) = ramp[Mathf.Min(k, ramp.Length - 1)];
                Color c = PcTone.Of(rgb);
                stops[k] = new Vector4(c.r, c.g, c.b, at);
            }
            Shader.SetGlobalVectorArray(name, stops);
        }

        public void Apply()
        {
            Send("_PcSkyLow", skyLow);
            Send("_PcSkyHighRow", skyHigh);
            Send("_PcMist", mist);
            Send("_PcCrown", crown);
            Send("_PcShadeRow", shade);
            Send("_PcWarmRow", warm);
            Shader.SetGlobalVector("_PcRowAir", air);
            Shader.SetGlobalVector("_PcRowRest", rest);
            Shader.SetGlobalVector("_PcCloud", PcTone.Of(cloud));
            Shader.SetGlobalVector("_PcStrip", PcTone.Of(strip));
        }
    }
}
