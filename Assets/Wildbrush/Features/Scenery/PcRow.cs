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
            new[] { (0f, 0xfff0b4), (14f, 0xffdc9c), (28f, 0xfdbb86), (45f, 0xec9c86), (62f, 0xdaa6b8), (85f, 0xbc9cc4), (120f, 0x9c92c6) },
            new[] { (0f, 0xffc684), (16f, 0xfba478), (32f, 0xee8a84), (50f, 0xbd7f9e), (72f, 0x9c8cbc), (95f, 0x7c80ba), (120f, 0x5c70ac) },
            new[] { (0f, 0x8fb0e0), (14f, 0x6aa4de), (28f, 0x4494d8), (45f, 0x66a4dc), (62f, 0x74a0d4), (95f, 0x6a8cc6) },
            new[] { (0f, 0xf4946a), (14f, 0xea8068), (28f, 0xc47480), (45f, 0x8479a4), (62f, 0x927cb4), (95f, 0x7072ac) },
            new[] { (0f, 0x02062a), (.12f, 0x061244), (.3f, 0x0e2660), (.55f, 0x1f4684), (1f, 0x4a78b4) },
            new[] { (0f, 0x0c0a2c), (.12f, 0x2a2048), (.3f, 0x6a4450), (.55f, 0xb87c58), (1f, 0xf6c484) },
            0xfff6d2, 0xa87060, new[] { 0x06103c, 0x12265a, 0x2a4478 }, new Vector2(.4f, .7f));

        private static readonly PcRow Day = new PcRow(
            new[] { (0f, 0xf2fbe2), (18f, 0xcdf3e6), (40f, 0x98e2e4), (62f, 0x66cbdc), (85f, 0x62c8dc), (120f, 0x4cb4d2) },
            new[] { (0f, 0xa8e6e4), (20f, 0x74d0dc), (42f, 0x4cb8d2), (65f, 0x35a0c6), (90f, 0x3aa2c4), (120f, 0x2e8cb4) },
            new[] { (0f, 0x8fe9ea), (20f, 0x5fdbe6), (38f, 0x36c4dc), (60f, 0x30bcd8), (95f, 0x28acca) },
            new[] { (0f, 0xa8e4dc), (20f, 0x74cad2), (38f, 0x4caec4), (60f, 0x2f8eb2), (95f, 0x1f74a0) },
            new[] { (0f, 0x01082c), (.12f, 0x042046), (.3f, 0x08405e), (.55f, 0x14707a), (1f, 0x4cb4a8) },
            new[] { (0f, 0x0a2430), (.12f, 0x2a4c40), (.3f, 0x5f7a4c), (.55f, 0xb0aa68), (1f, 0xf6e6a8) },
            0xf4fff2, 0xd8c466, new[] { 0x04222a, 0x0c4a44, 0x2a7a5c }, new Vector2(.2f, .4f));

        private static readonly PcRow Sunset = new PcRow(
            new[] { (0f, 0xfff0c4), (14f, 0xffdcb6), (28f, 0xffc4b0), (45f, 0xf2a0a8), (62f, 0xb98abb), (85f, 0x6f86c8), (120f, 0x3f6cb8) },
            new[] { (0f, 0xffc894), (16f, 0xfbab96), (32f, 0xe28ea0), (50f, 0xa87bb0), (72f, 0x6a72b4), (95f, 0x3f62ac), (120f, 0x26489a) },
            new[] { (0f, 0x7fa4ea), (14f, 0x58a0ea), (28f, 0x2b95e6), (45f, 0x0f86e0), (62f, 0x066acb), (95f, 0x0648a2) },
            new[] { (0f, 0xee8c86), (14f, 0xdc7a8a), (28f, 0xa968a0), (45f, 0x5f5fae), (62f, 0x2a52a8), (95f, 0x123f96) },
            new[] { (0f, 0x00001a), (.12f, 0x000535), (.3f, 0x03124f), (.55f, 0x0d2a72), (1f, 0x2a56a8) },
            new[] { (0f, 0x05062a), (.12f, 0x141a50), (.3f, 0x39356f), (.55f, 0x7a5a80), (1f, 0xd79a8c) },
            0xfff1da, 0x8a5e5a, new[] { 0x000c44, 0x00185f, 0x0f3478 }, new Vector2(.55f, .85f));

        private static readonly PcRow Night = new PcRow(
            new[] { (0f, 0x3aa6d8), (18f, 0x2b8ccc), (40f, 0x2274c0), (62f, 0x1f60b2), (85f, 0x1d4ea4), (120f, 0x1a3e94) },
            new[] { (0f, 0x1c4aa4), (20f, 0x1c3c98), (42f, 0x1e308c), (65f, 0x22267e), (90f, 0x2a2686), (120f, 0x241f78) },
            new[] { (0f, 0x2cc6d2), (20f, 0x1caacc), (38f, 0x0f88c0), (60f, 0x0f7ab8), (95f, 0x0c62a4) },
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
            Shader.SetGlobalFloat("_PcNightRow", weights.w / all);
        }
    }
}
