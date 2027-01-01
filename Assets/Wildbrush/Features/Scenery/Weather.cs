using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Scenery.Paint;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Falling snow, leaves and petals, and breath in the cold: one mesh that SeasonWeather.shader moves.
    /// It puts itself on stage and is switched off all summer.
    /// </summary>
    public sealed class Weather : MonoBehaviour
    {
        private const int Flakes = 1100, Leaves = 150, Petals = 180, Puffs = 3;

        /// <summary>Set while the eye is under a roof: nothing falls in there.</summary>
        public static bool Indoors;

        private MeshRenderer shown;
        private Texture2DArray bare;

        /// <summary>Hand the shaders the shares of a glide between seasons.</summary>
        public static void Show(SeasonGlide glide) =>
            Shader.SetGlobalVector("_SeasonBlend", new Vector4(glide.Autumn, glide.Winter, glide.Spring, 1f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            Indoors = false;
            var shader = Resources.Load<Shader>("SeasonWeather");
            if (shader == null) return;
            var go = new GameObject("Weather");
            DontDestroyOnLoad(go);
            var weather = go.AddComponent<Weather>();
            go.AddComponent<MeshFilter>().sharedMesh = Pieces();
            weather.shown = go.AddComponent<MeshRenderer>();
            weather.shown.sharedMaterial = new Material(shader);
            weather.shown.shadowCastingMode = ShadowCastingMode.Off;
            weather.shown.receiveShadows = false;
            weather.shown.enabled = false;
        }

        private float windows, outside = 1f;

        /// <summary>How much winter there is (0..1), as Season.hlsl's SeasonWeights has it.</summary>
        public static float Winter
        {
            get
            {
                Vector4 blend = Shader.GetGlobalVector("_SeasonBlend");
                return blend.w > .5f ? blend.y
                    : Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(Shader.GetGlobalFloat("_Season"), 4f) - 2f));
            }
        }

        private void LateUpdate()
        {
            // Windows glow warm from outside; in a room the glass is clear. It comes and goes softly.
            windows = Mathf.MoveTowards(windows, Indoors ? 0f : Atmosphere.WindowWarm, Time.deltaTime * 1.5f);
            Shader.SetGlobalFloat("_WindowWarm", windows);
            outside = Mathf.MoveTowards(outside, Indoors ? 0f : 1f, Time.deltaTime * 1.5f);
            Shader.SetGlobalFloat("_RoomGlow", outside * Atmosphere.RoomGlow);
            Vector4 blend = Shader.GetGlobalVector("_SeasonBlend");
            float season = Mathf.Repeat(Shader.GetGlobalFloat("_Season"), 4f);
            bool any = blend.w > .5f ? blend.x + blend.y + blend.z > 0f : season > 0f;
            shown.enabled = any && !Indoors;
            // Painted when winter first comes, not before: summer pays nothing for it.
            bool winter = blend.w > .5f ? blend.y > 0f : season > 1f && season < 3f;
            if (winter && bare == null) PaintBare();
        }

        /// <summary>The broad-leaved trees without their leaves, one slice for each picture of them.</summary>
        private void PaintBare()
        {
            bare = new Texture2DArray(256, 512, Planting.BirchLooks, TextureFormat.RGBA32, true, false)
            {
                wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, filterMode = FilterMode.Trilinear
            };
            for (int i = 0; i < Planting.BirchLooks; i++)
            {
                // The same seeds as Textures, so that each keeps its own trunk.
                Color32[][] mips = Painters.BareBirch(31 + i * 46).Mips(256, 512, .3f);
                for (int mip = 0; mip < mips.Length; mip++) bare.SetPixels32(mips[mip], i, mip);
            }
            bare.Apply(false, true);
            Shader.SetGlobalTexture("_Bare", bare);
            Shader.SetGlobalFloat("_HasBare", 1f);
        }

        /// <summary>
        /// Four corners a piece: its own spot in the box, and its kind with a rank from 0 to 1, so that a
        /// season coming on brings more and more of them.
        /// </summary>
        private static Mesh Pieces()
        {
            var random = new Lcg(71);
            int[] counts = { Flakes, Leaves, Petals, Puffs };
            int n = Flakes + Leaves + Petals + Puffs;
            var seeds = new Vector3[n * 4];
            var corners = new Vector2[n * 4];
            var kinds = new Vector2[n * 4];
            var indices = new int[n * 6];
            int piece = 0;
            for (int kind = 0; kind < counts.Length; kind++)
            for (int i = 0; i < counts[kind]; i++, piece++)
            {
                var seed = new Vector3(random.Next(), random.Next(), random.Next());
                for (int k = 0; k < 4; k++)
                {
                    int v = piece * 4 + k;
                    seeds[v] = seed;
                    corners[v] = new Vector2(k == 1 || k == 2 ? 1 : -1, k >= 2 ? 1 : -1);
                    kinds[v] = new Vector2(kind, i / (float)counts[kind]);
                }
                int at = piece * 6, first = piece * 4;
                indices[at] = first;
                indices[at + 1] = first + 3;
                indices[at + 2] = first + 2;
                indices[at + 3] = first;
                indices[at + 4] = first + 2;
                indices[at + 5] = first + 1;
            }
            var mesh = new Mesh { name = "Weather", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = seeds;
            mesh.uv = corners;
            mesh.uv2 = kinds;
            mesh.triangles = indices;
            // The shader carries the pieces to the eye: never culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            return mesh;
        }
    }
}
