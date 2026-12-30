using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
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

        private void LateUpdate()
        {
            Vector4 blend = Shader.GetGlobalVector("_SeasonBlend");
            float season = Mathf.Repeat(Shader.GetGlobalFloat("_Season"), 4f);
            bool any = blend.w > .5f ? blend.x + blend.y + blend.z > 0f : season > 0f;
            shown.enabled = any && !Indoors;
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
