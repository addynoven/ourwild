using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// A handful of small soft things that rise from one place, again and again: sparks, smoke, steam, drops,
    /// sawdust. One mesh for all of them, moved in place, nothing new per frame.
    /// </summary>
    internal sealed class Puffs
    {
        private readonly Mesh mesh;
        private readonly GameObject shown;
        private readonly Vector3[] points;
        private readonly Color[] colours;
        private readonly Vector2[] offsets;
        private readonly float[] age;
        private readonly int count;
        private float strength;

        /// <summary>Metres a second upwards (below zero: they fall), sideways spread, size at birth and end.</summary>
        public float Rise = .5f, Spread = .15f, From = .1f, To = .3f, Life = 2f;
        public Color Colour = Color.white;

        public Puffs(Transform parent, Material material, int count)
        {
            this.count = count;
            points = new Vector3[count * 4];
            colours = new Color[count * 4];
            offsets = new Vector2[count * 4];
            age = new float[count];
            var uvs = new Vector2[count * 4];
            var indices = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                age[i] = (float)i / count;
                int n = i * 4;
                uvs[n] = new Vector2(0, 0);
                uvs[n + 1] = new Vector2(0, 1);
                uvs[n + 2] = new Vector2(1, 1);
                uvs[n + 3] = new Vector2(1, 0);
                int k = i * 6;
                indices[k] = n;
                indices[k + 1] = n + 1;
                indices[k + 2] = n + 2;
                indices[k + 3] = n;
                indices[k + 4] = n + 2;
                indices[k + 5] = n + 3;
            }
            mesh = new Mesh();
            mesh.MarkDynamic();
            mesh.vertices = points;
            mesh.colors = colours;
            mesh.uv = uvs;
            mesh.uv2 = offsets;
            mesh.triangles = indices;
            mesh.bounds = new Bounds(Vector3.up * 1.5f, Vector3.one * 8f);
            shown = Kit.Show(parent, "Puffs", mesh, material);
            shown.SetActive(false);
        }

        public void At(Vector3 at) => shown.transform.position = at;

        /// <summary>Move them on. <paramref name="wanted"/> 0 to 1 is eased to, so they come and go softly.</summary>
        public void Tick(float step, float wanted)
        {
            strength = Mathf.MoveTowards(strength, wanted, step * .8f);
            bool on = strength > .001f;
            if (shown.activeSelf != on) shown.SetActive(on);
            if (!on) return;
            for (int i = 0; i < count; i++)
            {
                age[i] = (age[i] + step / Life) % 1f;
                float t = age[i], turn = i * 2.4f;
                var centre = new Vector3(Mathf.Sin(turn + t * 2f) * Spread * (.4f + t), Rise * Life * t, Mathf.Cos(turn * 1.7f + t * 1.5f) * Spread * (.4f + t));
                float half = Mathf.Lerp(From, To, t) * .5f;
                Color c = Colour;
                c.a *= strength * Mathf.Min(1f, t * 6f) * (1f - t);
                int n = i * 4;
                for (int k = 0; k < 4; k++)
                {
                    points[n + k] = centre;
                    colours[n + k] = c;
                    offsets[n + k] = new Vector2(k == 2 || k == 3 ? half : -half, k == 1 || k == 2 ? half : -half);
                }
            }
            mesh.vertices = points;
            mesh.colors = colours;
            mesh.uv2 = offsets;
        }

        /// <summary>The mesh is not under the scene's root by itself.</summary>
        public void Discard()
        {
            Object.Destroy(mesh);
            Object.Destroy(shown);
        }
    }
}
