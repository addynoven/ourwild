using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// The far hills of the PC look, covered with slim pines that the mist lays in layers. One flat shape each, turned
    /// to the middle of the world, where one walks; four meshes, so that what is behind is not drawn.
    /// </summary>
    internal static class FarPines
    {
        private const float Gap = 11f;
        private static Material material;

        public static IEnumerable<GameObject> Build(Transform root, WorldData far, float walk, float edge)
        {
            if (material == null) material = new Material(Resources.Load<Shader>("PcFarPine"));
            var dice = new System.Random(far.Seed);
            float Roll() => (float)dice.NextDouble();
            float from = walk + 60f, to = edge - 6f;
            for (int quarter = 0; quarter < 4; quarter++)
            {
                var points = new List<Vector3>();
                var corners = new List<int>();
                for (float x = 0f; x < to; x += Gap)
                for (float z = 0f; z < to; z += Gap)
                {
                    float px = (x + Roll() * Gap) * ((quarter & 1) == 0 ? 1f : -1f);
                    float pz = (z + Roll() * Gap) * ((quarter & 2) == 0 ? 1f : -1f);
                    float r = Mathf.Sqrt(px * px + pz * pz);
                    // Woods and glades, not an even field.
                    if (r < from || Mathf.Abs(px) > to || Mathf.Abs(pz) > to || Noise.Value(px * .02f, pz * .02f) < .3f) continue;
                    float y = far.Height(px, pz);
                    if (y < WorldData.WaterLevel + .6f) continue;
                    float tall = 11f + 13f * Roll();
                    var foot = new Vector3(px, y - 2f, pz);
                    var side = new Vector3(-pz, 0f, px) / r;
                    // Three tiers of boughs, narrower upwards.
                    for (int tier = 0; tier < 3; tier++)
                    {
                        float low = tall * (.12f + .25f * tier), wide = tall * (.17f - .04f * tier);
                        int first = points.Count;
                        points.Add(foot + Vector3.up * low - side * wide);
                        points.Add(foot + Vector3.up * low + side * wide);
                        points.Add(foot + Vector3.up * Mathf.Min(tall, low + tall * .45f));
                        corners.Add(first);
                        corners.Add(first + 1);
                        corners.Add(first + 2);
                    }
                }
                if (points.Count == 0) continue;
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(points);
                mesh.SetTriangles(corners, 0);
                var go = new GameObject("Far pines " + quarter);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var shown = go.AddComponent<MeshRenderer>();
                shown.sharedMaterial = material;
                shown.shadowCastingMode = ShadowCastingMode.Off;
                yield return go;
            }
        }
    }
}
