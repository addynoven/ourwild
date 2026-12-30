using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// A small living patch of ground that shows a brush: the same scattering, pictures and shaders as
    /// the world, in a world of its own that nothing else sees, with a camera going slowly round it.
    /// </summary>
    internal sealed class BrushPatch
    {
        private const int Layer = 31;
        private const float Radius = 14f, Turn = 7f, Field = 34f;
        private const int ShadeSize = 64;

        private readonly GameObject root;
        private readonly Camera camera;
        private readonly Camera main;
        private readonly int mainSaw;
        private readonly Mesh ground = new Mesh(), trees = new Mesh(), tops = new Mesh(), plants = new Mesh(),
            rocks = new Mesh(), shade = new Mesh();
        private readonly Texture2D shadeMap = new Texture2D(ShadeSize, ShadeSize, TextureFormat.RGBA32, false, true)
            { wrapMode = TextureWrapMode.Clamp };
        private readonly CardMesh cards = new CardMesh();
        private readonly ShadeMesh blobs = new ShadeMesh();
        private Texture keptShade;
        private Vector4 keptRect, keptWindow;
        private float keptSea, keptPaint, keptCliff;
        private float around = 25f, high = 6f;
        private string shown;

        public readonly RenderTexture Picture;

        public BrushPatch()
        {
            root = new GameObject("Brush patch");
            Picture = new RenderTexture(930, 840, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var eye = new GameObject("Brush patch camera");
            eye.transform.SetParent(root.transform, false);
            camera = eye.AddComponent<Camera>();
            camera.cullingMask = 1 << Layer;
            camera.targetTexture = Picture;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(205, 190, 210, 255);
            camera.fieldOfView = Field;
            camera.nearClipPlane = .5f;
            camera.farClipPlane = 260f;
            main = Camera.main;
            if (main != null)
            {
                mainSaw = main.cullingMask;
                main.cullingMask &= ~(1 << Layer);
            }
            // The materials the world is drawn with.
            Material tree = null, top = null, plant = null, stone = null, land = null, soft = null;
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m.shader == null) continue;
                switch (m.shader.name)
                {
                    case "Wildbrush/Ground": land = m; break;
                    case "Wildbrush/Shade": soft = m; break;
                    case "Wildbrush/Plant": plant = m; break;
                    case "Wildbrush/Tree":
                        if (m.GetFloat("_Top") > .5f) top = m;
                        else tree = m;
                        break;
                    case "Wildbrush/Solid":
                        if (m.GetFloat("_Stone") > .5f && m.GetFloat("_House") < .5f) stone = m;
                        break;
                }
            }
            Show("Ground", ground, land);
            Show("Trees", trees, tree);
            Show("Tops", tops, top);
            Show("Plants", plants, plant);
            Show("Rocks", rocks, stone);
            Show("Shade", shade, soft);
            RenderPipelineManager.beginCameraRendering += Before;
            RenderPipelineManager.endCameraRendering += After;
        }

        private void Show(string name, Mesh mesh, Material material)
        {
            if (material == null) return;
            Kit.Show(root.transform, name, mesh, material).layer = Layer;
        }

        // The ground's colour comes from maps of the whole world; for this camera they are the patch's.
        private void Before(ScriptableRenderContext context, Camera rendering)
        {
            if (rendering != camera) return;
            keptShade = Shader.GetGlobalTexture("_ShadeMap");
            keptRect = Shader.GetGlobalVector("_ShadeRect");
            keptWindow = Shader.GetGlobalVector("_WindowRect");
            keptSea = Shader.GetGlobalFloat("_HasSea");
            keptPaint = Shader.GetGlobalFloat("_HasPaint");
            keptCliff = Shader.GetGlobalFloat("_HasCliff");
            Shader.SetGlobalTexture("_ShadeMap", shadeMap);
            Shader.SetGlobalVector("_ShadeRect", new Vector4(-ShadeSize / 2f, -ShadeSize / 2f, 1f / ShadeSize, 0));
            Shader.SetGlobalVector("_WindowRect", new Vector4(-ShadeSize / 2f, -ShadeSize / 2f, 1f / ShadeSize, 0));
            Shader.SetGlobalFloat("_HasSea", 0f);
            Shader.SetGlobalFloat("_HasPaint", 0f);
            Shader.SetGlobalFloat("_HasCliff", 0f);
        }

        private void After(ScriptableRenderContext context, Camera rendered)
        {
            if (rendered != camera) return;
            Shader.SetGlobalTexture("_ShadeMap", keptShade);
            Shader.SetGlobalVector("_ShadeRect", keptRect);
            Shader.SetGlobalVector("_WindowRect", keptWindow);
            Shader.SetGlobalFloat("_HasSea", keptSea);
            Shader.SetGlobalFloat("_HasPaint", keptPaint);
            Shader.SetGlobalFloat("_HasCliff", keptCliff);
        }

        /// <summary>Grow this brush here, unless it is what stands here already.</summary>
        public void Grow(BrushRecipe recipe)
        {
            // Only what changes the picture: a new name or note must not make it all grow again.
            string text = BrushFile.Write(new BrushRecipe
                { Id = "k", Name = "k", Icon = "tree", Ground = recipe.Ground, Cover = recipe.Cover, Grows = recipe.Grows });
            if (text == shown) return;
            shown = text;
            var world = new WorldData(4127);
            var brush = new Painting(world);
            brush.Begin(Tool.Grow(recipe), Radius, 0f, 0f);
            brush.End();

            const float from = -Radius - 1f, size = Radius * 2f + 2f;
            var list = new List<Plant>();
            float tallest = 2f;
            Scatter.Trees(world, from, from, size, list);
            Keep(list, recipe);
            cards.Clear();
            foreach (Plant p in list)
            {
                cards.Tree(p, Birth(p.X, p.Z));
                tallest = Mathf.Max(tallest, p.Height);
            }
            cards.Apply(trees);
            cards.Clear();
            foreach (Plant p in list) cards.TreeTop(p, Birth(p.X, p.Z));
            cards.Apply(tops);
            blobs.Clear();
            foreach (Plant p in list) blobs.Add(world, p.X, p.Z, p.Width * .42f);
            blobs.Apply(shade);

            list.Clear();
            Scatter.Plants(world, from, from, size, list);
            Scatter.Grass(world, from, from, size, list);
            Keep(list, recipe);
            cards.Clear();
            foreach (Plant p in list) cards.Plant(p, Birth(p.X, p.Z));
            cards.Apply(plants);

            var stones = new List<Rock>();
            Scatter.Rocks(world, from, from, size, stones);
            var solid = new SolidMesh();
            foreach (Rock found in stones)
            {
                Rock rock = found;
                if (rock.X * rock.X + rock.Z * rock.Z > Radius * Radius) continue;
                foreach (Growth g in recipe.Grows)
                    if (g.Kind == GrowKind.Rock && !BrushColors.ScatterPaints)
                        BrushColors.Paint(ref rock, g.Tint);
                solid.Boulder(rock, 2);
            }
            Swap(rocks, solid);

            high = tallest;
            Land();
            Shade(recipe);
        }

        private static void Keep(List<Plant> list, BrushRecipe recipe)
        {
            list.RemoveAll(p => p.X * p.X + p.Z * p.Z > Radius * Radius);
            if (BrushColors.ScatterPaints) return;
            for (int i = 0; i < list.Count; i++)
            {
                Plant p = list[i];
                foreach (Growth g in recipe.Grows)
                {
                    if (!Same(g.Kind, p.Kind) || System.Array.IndexOf(g.Looks, p.Look) < 0 && p.Kind == PlantKind.Pine) continue;
                    BrushColors.Paint(ref p, g.Tint);
                    if (p.Kind == PlantKind.Pine && p.Look >= Planting.PineLooks) p.Width *= BrushColors.BirchWider;
                    break;
                }
                list[i] = p;
            }
        }

        private static bool Same(GrowKind grows, PlantKind plant) =>
            grows == GrowKind.Pine && plant == PlantKind.Pine || grows == GrowKind.Bush && plant == PlantKind.Bush
            || grows == GrowKind.Fern && plant == PlantKind.Fern || grows == GrowKind.Flower && plant == PlantKind.Flower;

        /// <summary>From the middle outwards, so the patch is seen to grow.</summary>
        private static float Birth(float x, float z) => Time.time + Mathf.Sqrt(x * x + z * z) * .05f;

        private static void Swap(Mesh into, SolidMesh from)
        {
            Mesh built = from.Build();
            into.Clear();
            into.indexFormat = IndexFormat.UInt32;
            into.vertices = built.vertices;
            into.normals = built.normals;
            into.colors = built.colors;
            into.uv = built.uv;
            into.triangles = built.triangles;
            into.RecalculateBounds();
            Object.Destroy(built);
        }

        /// <summary>A round piece of meadow with a ragged edge.</summary>
        private void Land()
        {
            if (ground.vertexCount > 0) return;
            const int round = 72, rings = 10;
            var at = new Vector3[1 + round * rings];
            var up = new Vector3[at.Length];
            var uv = new Vector2[at.Length];
            var triangles = new List<int>();
            for (int i = 0; i < at.Length; i++) up[i] = Vector3.up;
            for (int ring = 1; ring <= rings; ring++)
            for (int k = 0; k < round; k++)
            {
                float a = k * Mathf.PI * 2f / round, edge = Radius + 1.5f + (Mathf.PerlinNoise(k * .31f, 3f) - .5f) * 3f;
                float r = edge * ring / rings;
                int i = 1 + (ring - 1) * round + k, next = 1 + (ring - 1) * round + (k + 1) % round;
                at[i] = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                if (ring == 1) triangles.AddRange(new[] { 0, i, next });
                else triangles.AddRange(new[] { i - round, i, next, i - round, next, next - round });
            }
            ground.vertices = at;
            ground.normals = up;
            ground.uv = uv;
            ground.SetTriangles(triangles, 0);
            ground.RecalculateBounds();
        }

        /// <summary>What the brush makes of the ground, as WorldView.Shade writes it: woods, meadow, stones.</summary>
        private void Shade(BrushRecipe recipe)
        {
            var pixels = new Color32[ShadeSize * ShadeSize];
            var strength = (byte)Mathf.RoundToInt(255f * recipe.Cover);
            for (int z = 0; z < ShadeSize; z++)
            for (int x = 0; x < ShadeSize; x++)
            {
                float dx = x + .5f - ShadeSize / 2f, dz = z + .5f - ShadeSize / 2f;
                float d = Mathf.Sqrt(dx * dx + dz * dz) / Radius;
                var v = (byte)(strength * Mathf.Clamp01((1.05f - d) * 2.5f));
                pixels[z * ShadeSize + x] = new Color32(recipe.Underfoot == GroundLook.Woods ? v : (byte)0,
                    recipe.Underfoot == GroundLook.Meadow ? v : (byte)0, recipe.Underfoot == GroundLook.Stones ? v : (byte)0, 0);
            }
            shadeMap.SetPixels32(pixels);
            shadeMap.Apply(false);
        }

        public void Tick()
        {
            around = (around + Turn * Time.unscaledDeltaTime) % 360f;
            float far = Mathf.Max(52f, high * 3.4f);
            var aim = new Vector3(0f, Mathf.Min(high * .28f, 5f), 0f);
            Quaternion look = Quaternion.Euler(27f, around, 0f);
            camera.transform.SetPositionAndRotation(aim - look * Vector3.forward * far, look);
        }

        public void Destroy()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            RenderPipelineManager.endCameraRendering -= After;
            if (main != null) main.cullingMask = mainSaw;
            camera.targetTexture = null;
            Picture.Release();
            Object.Destroy(Picture);
            Object.Destroy(shadeMap);
            foreach (Mesh mesh in new[] { ground, trees, tops, plants, rocks, shade }) Object.Destroy(mesh);
            Object.Destroy(root);
        }
    }
}
