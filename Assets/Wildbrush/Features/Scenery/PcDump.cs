using System.Globalization;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// One frame as it is before the PC look, for painting fog and light over it outside the game: colour, metres
    /// from the eye and the sun's shadow, all with the top row first. Only a staged picture asks for it.
    /// </summary>
    public static class PcDump
    {
        /// <summary>The folder the next frame is written to.</summary>
        public static string Wanted;

        private static RenderTexture colour, data;

        internal static void Take(CommandBuffer cmd, Material material, RTHandle source, int w, int h)
        {
            string folder = Wanted;
            Wanted = null;
            Directory.CreateDirectory(folder);
            if (colour != null) colour.Release();
            if (data != null) data.Release();
            colour = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            data = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            cmd.SetRenderTarget(colour);
            Blitter.BlitTexture(cmd, source, new Vector4(1, 1, 0, 0), 0, false);
            cmd.SetRenderTarget(data);
            Blitter.BlitTexture(cmd, source, new Vector4(1, 1, 0, 0), material, 5);

            cmd.RequestAsyncReadback(colour, 0, TextureFormat.RGBAHalf, got =>
            {
                if (got.hasError) return;
                NativeArray<ushort> all = got.GetData<ushort>();
                var flat = new ushort[all.Length];
                all.CopyTo(flat);
                var bytes = new byte[flat.Length * 2];
                for (int y = 0; y < h; y++)
                    System.Buffer.BlockCopy(flat, (h - 1 - y) * w * 8, bytes, y * w * 8, w * 8);
                File.WriteAllBytes(Path.Combine(folder, "color.raw"), bytes);
            });
            cmd.RequestAsyncReadback(data, 0, TextureFormat.RGBAFloat, got =>
            {
                if (got.hasError) return;
                NativeArray<float> all = got.GetData<float>();
                string[] names = { "depth.raw", "seen.raw", "seenair.raw" };
                var one = new float[w * h];
                var bytes = new byte[w * h * 4];
                for (int k = 0; k < names.Length; k++)
                {
                    for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        one[y * w + x] = all[((h - 1 - y) * w + x) * 4 + k];
                    System.Buffer.BlockCopy(one, 0, bytes, 0, bytes.Length);
                    File.WriteAllBytes(Path.Combine(folder, names[k]), bytes);
                }
            });

            Camera camera = Camera.main;
            if (camera == null) return;
            Transform at = camera.transform;
            Vector4 sun = Shader.GetGlobalVector("_PcToLight");
            string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "[{0},{1},{2}]", v.x, v.y, v.z);
            File.WriteAllText(Path.Combine(folder, "cam.json"), string.Format(CultureInfo.InvariantCulture,
                "{{\"width\":{0},\"height\":{1},\"eye\":{2},\"right\":{3},\"up\":{4},\"forward\":{5},\"vfov\":{6},\"toSun\":{7},\"floorUnderEye\":{8},\"now\":{9},"
                + "\"color\":\"RGBA half float, gamma (sRGB) values as the game draws them, top row first\",\"others\":\"float32, one channel, top row first\"}}",
                w, h, V(at.position), V(at.right), V(at.up), V(at.forward), camera.fieldOfView, V(sun),
                at.position.y - 1.9f, Shader.GetGlobalFloat("_Now")));
        }
    }
}
