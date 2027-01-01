using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Every shader of the game drawn once, off the picture, a few in each frame. The graphics driver builds a
    /// shader when it is first drawn; on a new computer, with nothing of it kept, that is up to a second apiece,
    /// and all of them in one frame stop the game for long. One at a time, the words answer in between.
    /// </summary>
    public static class ShaderWarm
    {
        /// <summary>By their names in Resources. A new shader belongs here (a test says so).</summary>
        public static readonly string[] Shaders =
        {
            "Painted", "Sky", "Ground", "Water", "Shade", "Tree", "Plant", "Solid", "Window", "Wisp", "Model", "Indoor", "Creature",
            "Flame", "PcShaft", "Beacon", "Fish", "Crag", "Ring", "LighthouseIndoor", "Sea/Spray", "Rain", "SeasonPrints", "SeasonWeather",
            "CaveGlow", "StoryAurora", "Waterfall", "Bear", "GrassTrail", "PcAir", "PcFarPine",
        };
        /// <summary>Milliseconds of a frame after which no other is begun: built ones take next to none.</summary>
        private const long Spend = 8;

        private static int shader, pass;
        private static Material material;
        private static Mesh quad;
        private static readonly Matrix4x4[] one = { Matrix4x4.identity };

        public static bool Done => shader >= Shaders.Length;
        /// <summary>How much of it is done, 0 to 1.</summary>
        public static float Share => shader / (float)Shaders.Length;

        /// <summary>Once a frame until <see cref="Done"/>: at least one pass of one shader.</summary>
        public static void Step()
        {
            if (Done) return;
            var clock = Stopwatch.StartNew();
            var target = RenderTexture.GetTemporary(8, 8, 24);
            using var draw = new CommandBuffer { name = "warm shaders" };
            do
            {
                if (material == null)
                {
                    var found = Resources.Load<Shader>(Shaders[shader]);
                    if (found == null)
                    {
                        shader++;
                        continue;
                    }
                    material = new Material(found);
                    pass = 0;
                }
                draw.Clear();
                draw.SetRenderTarget(target);
                draw.DrawMesh(Quad(), Matrix4x4.identity, material, 0, pass);
                // What stands in numbers (trees, finds) is drawn instanced: a build of its own.
                if (Shaders[shader] == "Model" && SystemInfo.supportsInstancing)
                {
                    material.enableInstancing = true;
                    draw.DrawMeshInstanced(Quad(), 0, material, pass, one);
                }
                Graphics.ExecuteCommandBuffer(draw);
                if (++pass < material.passCount) continue;
                Object.Destroy(material);
                material = null;
                shader++;
            } while (!Done && clock.ElapsedMilliseconds < Spend);
            RenderTexture.ReleaseTemporary(target);
        }

        private static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh
            {
                vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            return quad;
        }
    }
}
