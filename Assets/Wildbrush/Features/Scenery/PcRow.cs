using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The painted PC look (PcAir.shader, pass 6), one row per time of day: the sky by the angle to the sun, the mist,
    /// the colour of things by their brightness. Each stop is a place along its ramp and a colour.
    /// </summary>
    public sealed class PcRow
    {
        private const int Stops = 12;

        private readonly (float at, int rgb)[][] ramps;
        private readonly int cloud, strip;
        private readonly int[] ground;
        private readonly Vector2 more; // sun on what stands, dark corners

        private PcRow((float, int)[] skyLow, (float, int)[] skyHigh, (float, int)[] mist, (float, int)[] crown,
            (float, int)[] shade, (float, int)[] warm, int cloud, int strip, int[] ground, Vector2 more)
        {
            ramps = new[] { skyLow, skyHigh, mist, crown, shade, warm };
            this.cloud = cloud;
            this.strip = strip;
            this.ground = ground;
            this.more = more;
        }

        // Degrees away from the sun for the sky and the mist; brightness of the thing for shade and sunlit.
        private static readonly PcRow Sunrise = new PcRow(
            new[] { (0f, 0xfff0b4), (14f, 0xffcc7c), (28f, 0xfbae78), (45f, 0xf49c7e), (62f, 0xee8a84), (85f, 0xdc98a6), (120f, 0xeaaca8) },
            new[] { (0f, 0xffd480), (16f, 0xfbb078), (32f, 0xee8a84), (50f, 0xd4889c), (72f, 0xa088b8), (95f, 0xa48cc0), (120f, 0xa890c2) },
            new[] { (0f, 0x6aa4de), (14f, 0x5a9cda), (28f, 0x4494d8), (45f, 0x2a80c8), (62f, 0x3486c8), (95f, 0x86a4d4) },
            new[] { (0f, 0xf4946a), (14f, 0xee8a6c), (28f, 0xc47480), (45f, 0xa87490), (62f, 0x9078ac), (95f, 0x9c84b8) },
            new[] { (0f, 0x02062a), (.12f, 0x061244), (.3f, 0x0e2660), (.55f, 0x1f4684), (1f, 0x4a78b4) },
            new[] { (0f, 0x0c0a2c), (.12f, 0x2a2048), (.3f, 0x6a4450), (.55f, 0xb87c58), (1f, 0xf6c484) },
            0xfff6d2, 0xc88460, new[] { 0x06103c, 0x12265a, 0x2a4478 }, new Vector2(.22f, .7f));

        private static readonly PcRow Day = new PcRow(
            new[] { (0f, 0xf2fbe2), (18f, 0xcdf3e6), (40f, 0xa4e6e4), (62f, 0x94dee0), (85f, 0x8edcde), (120f, 0x8adade) },
            new[] { (0f, 0xa8e6e4), (20f, 0x80d4de), (42f, 0x64c4d8), (65f, 0x58bcd6), (90f, 0x52b8d4), (120f, 0x4cb2d0) },
            new[] { (0f, 0x8fe9ea), (20f, 0x6cdee8), (38f, 0x4ccce0), (60f, 0x3cc4dc), (95f, 0x36c0da) },
            new[] { (0f, 0xa8e4dc), (20f, 0x84d0d4), (38f, 0x6cc0cc), (60f, 0x58b4c8), (95f, 0x50accc) },
            new[] { (0f, 0x01082c), (.12f, 0x041e44), (.3f, 0x0a3452), (.55f, 0x165a6a), (1f, 0x4c98a0) },
            new[] { (0f, 0x0a1c30), (.12f, 0x243844), (.3f, 0x485258), (.55f, 0x878278), (1f, 0xd2ccbc) },
            0xfbf6e4, 0x98c4a0, new[] { 0x04222a, 0x0a423e, 0x1c6456 }, new Vector2(.2f, .4f));

        private static readonly PcRow Sunset = new PcRow(
            new[] { (0f, 0xfff0c4), (14f, 0xffdcb6), (28f, 0xffc4b0), (45f, 0xf2a0a8), (62f, 0xb98abb), (85f, 0x6f86c8), (120f, 0x3f6cb8) },
            new[] { (0f, 0xffc894), (16f, 0xfbab96), (32f, 0xe28ea0), (50f, 0xa87bb0), (72f, 0x6a72b4), (95f, 0x3f62ac), (120f, 0x26489a) },
            new[] { (0f, 0x7fa4ea), (14f, 0x58a0ea), (28f, 0x2b95e6), (45f, 0x0f86e0), (62f, 0x066acb), (95f, 0x0648a2) },
            new[] { (0f, 0xee8c86), (14f, 0xdc7a8a), (28f, 0xa968a0), (45f, 0x5f5fae), (62f, 0x2a52a8), (95f, 0x123f96) },
            new[] { (0f, 0x00001a), (.12f, 0x000535), (.3f, 0x03124f), (.55f, 0x0d2a72), (1f, 0x2a56a8) },
            new[] { (0f, 0x05062a), (.12f, 0x141a50), (.3f, 0x39356f), (.55f, 0x7a5a80), (1f, 0xd79a8c) },
            0xfff1da, 0x8a5e5a, new[] { 0x000c44, 0x00185f, 0x0f3478 }, new Vector2(.55f, .85f));

        private static readonly PcRow Night = new PcRow(
            new[] { (0f, 0x3aa6d8), (18f, 0x2b8ccc), (40f, 0x2478c4), (62f, 0x2268ba), (85f, 0x215cb0), (120f, 0x2054a8) },
            new[] { (0f, 0x2456b4), (20f, 0x224cac), (42f, 0x2044a2), (65f, 0x1f3c98), (90f, 0x1e368e), (120f, 0x1d3286) },
            new[] { (0f, 0x2cc6d2), (20f, 0x28bcd0), (38f, 0x22accc), (60f, 0x1e9cc4), (95f, 0x1a8cbc) },
            new[] { (0f, 0x1868b0), (20f, 0x1256a2), (38f, 0x0d4290), (60f, 0x0d3c88), (95f, 0x0a2e76) },
            new[] { (0f, 0x00000e), (.12f, 0x00011e), (.3f, 0x000532), (.55f, 0x020e48), (1f, 0x123a92) },
            new[] { (0f, 0x000012), (.12f, 0x000428), (.3f, 0x020e44), (.55f, 0x082862), (1f, 0x2c70b0) },
            0x3f8ede, 0x16448a, new[] { 0x00031a, 0x000a34, 0x061a52 }, new Vector2(.55f, .85f));

        private static readonly PcRow[] rows = { Sunrise, Day, Sunset, Night };
        private static readonly string[] names = { "_PcSkyLow", "_PcSkyHighRow", "_PcMist", "_PcCrown", "_PcShadeRow", "_PcWarmRow" };
        private static readonly string[] grounds = { "_PcGround0", "_PcGround1", "_PcGround2" };
        private static readonly Vector4[] stops = new Vector4[Stops];
        private static List<float>[] places;

        // Every place at which any row has a stop, so that rows mix without losing one.
        private static List<float>[] Places()
        {
            var all = new List<float>[names.Length];
            for (int n = 0; n < all.Length; n++)
            {
                all[n] = new List<float>();
                foreach (PcRow row in rows)
                    foreach (var stop in row.ramps[n])
                        if (!all[n].Contains(stop.at)) all[n].Add(stop.at);
                all[n].Sort();
            }
            return all;
        }

        private static Color At((float at, int rgb)[] ramp, float x)
        {
            Color c = PcTone.Of(ramp[0].rgb);
            for (int k = 1; k < ramp.Length; k++)
                c = Color.Lerp(c, PcTone.Of(ramp[k].rgb), Mathf.InverseLerp(ramp[k - 1].at, ramp[k].at, x));
            return c;
        }

        /// <summary>The longest ramp once all rows are laid together; the shader holds this many.</summary>
        public static int Longest()
        {
            int most = 0;
            foreach (List<float> one in places ??= Places()) most = Mathf.Max(most, one.Count);
            return most;
        }

        public static int Room => Stops;

        /// <summary>Sends the mix of the rows; the weights are sunrise, day, sunset, night.</summary>
        public static void Apply(Vector4 weights)
        {
            places ??= Places();
            float all = Mathf.Max(1e-4f, weights.x + weights.y + weights.z + weights.w);
            Color cloud = Color.clear, strip = Color.clear;
            for (int r = 0; r < rows.Length; r++)
            {
                cloud += PcTone.Of(rows[r].cloud) * (weights[r] / all);
                strip += PcTone.Of(rows[r].strip) * (weights[r] / all);
            }
            for (int n = 0; n < names.Length; n++)
            {
                for (int k = 0; k < Stops; k++)
                {
                    float at = places[n][Mathf.Min(k, places[n].Count - 1)];
                    Color c = Color.clear;
                    for (int r = 0; r < rows.Length; r++)
                        if (weights[r] > 0f) c += At(rows[r].ramps[n], at) * (weights[r] / all);
                    stops[k] = new Vector4(c.r, c.g, c.b, at);
                }
                Shader.SetGlobalVectorArray(names[n], stops);
            }
            Vector2 more = Vector2.zero;
            for (int r = 0; r < rows.Length; r++) more += rows[r].more * (weights[r] / all);
            Shader.SetGlobalVector("_PcRowMore", more);
            for (int k = 0; k < 3; k++)
            {
                Color earth = Color.clear;
                for (int r = 0; r < rows.Length; r++) earth += PcTone.Of(rows[r].ground[k]) * (weights[r] / all);
                Shader.SetGlobalVector(grounds[k], earth);
            }
            Shader.SetGlobalVector("_PcCloud", cloud);
            Shader.SetGlobalVector("_PcStrip", strip);
            Shader.SetGlobalFloat("_PcRiseRow", weights.x / all);
            Shader.SetGlobalFloat("_PcDayRow", weights.y / all);
            Shader.SetGlobalFloat("_PcNightRow", weights.w / all);
        }
    }
}
