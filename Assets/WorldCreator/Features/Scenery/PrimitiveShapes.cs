using System.Collections.Generic;
using UnityEngine;
using WorldCreator.Town;

namespace WorldCreator.Scenery
{
    /// <summary>One unit-sized triangle list per shape, centred on the origin, facing outwards.</summary>
    internal static class PrimitiveShapes
    {
        private static Vector3[][] cache;

        /// <summary>Triangle corners, three per triangle.</summary>
        public static Vector3[] Get(Shape shape)
        {
            if (cache == null)
                cache = new[]
                {
                    Cube(), Gable(), Pyramid(), Revolve(8, (0.5f, -0.5f), (0.5f, 0.5f)),
                    Revolve(8, (0.5f, -0.5f), (0f, 0.5f)), Rock(), Ball()
                };
            return cache[(int)shape];
        }

        /// <summary>All shapes are star-shaped around <paramref name="centre"/>, so "outwards" is easy.</summary>
        private static void Triangle(List<Vector3> t, Vector3 a, Vector3 b, Vector3 c, Vector3 centre = default)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(normal, (a + b + c) / 3f - centre) < 0f) (b, c) = (c, b);
            t.Add(a);
            t.Add(b);
            t.Add(c);
        }

        private static void Quad(List<Vector3> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Triangle(t, a, b, c);
            Triangle(t, a, c, d);
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static Vector3[] Cube()
        {
            var t = new List<Vector3>();
            const float h = 0.5f;
            Quad(t, V(h, -h, -h), V(h, h, -h), V(h, h, h), V(h, -h, h));
            Quad(t, V(-h, -h, -h), V(-h, h, -h), V(-h, h, h), V(-h, -h, h));
            Quad(t, V(-h, h, -h), V(h, h, -h), V(h, h, h), V(-h, h, h));
            Quad(t, V(-h, -h, -h), V(h, -h, -h), V(h, -h, h), V(-h, -h, h));
            Quad(t, V(-h, -h, h), V(h, -h, h), V(h, h, h), V(-h, h, h));
            Quad(t, V(-h, -h, -h), V(h, -h, -h), V(h, h, -h), V(-h, h, -h));
            return t.ToArray();
        }

        /// <summary>Triangular prism with the ridge along x.</summary>
        private static Vector3[] Gable()
        {
            var t = new List<Vector3>();
            const float h = 0.5f;
            Vector3 a = V(-h, -h, -h), b = V(h, -h, -h), c = V(h, -h, h), d = V(-h, -h, h);
            Vector3 p = V(-h, h, 0), q = V(h, h, 0);
            Quad(t, a, b, c, d);
            Quad(t, a, b, q, p);
            Quad(t, d, c, q, p);
            Triangle(t, a, d, p);
            Triangle(t, b, c, q);
            return t.ToArray();
        }

        private static Vector3[] Pyramid()
        {
            var t = new List<Vector3>();
            const float h = 0.5f;
            Vector3 a = V(-h, -h, -h), b = V(h, -h, -h), c = V(h, -h, h), d = V(-h, -h, h), top = V(0, h, 0);
            Quad(t, a, b, c, d);
            Triangle(t, a, b, top);
            Triangle(t, b, c, top);
            Triangle(t, c, d, top);
            Triangle(t, d, a, top);
            return t.ToArray();
        }

        /// <summary>A round shape from rings of (radius, height), capped at both ends.</summary>
        private static Vector3[] Revolve(int sides, params (float r, float y)[] rings)
        {
            var t = new List<Vector3>();
            Vector3 At(int s, int n)
            {
                float a = s * Mathf.PI * 2f / sides;
                return V(Mathf.Sin(a) * rings[n].r, rings[n].y, Mathf.Cos(a) * rings[n].r);
            }
            for (int s = 0; s < sides; s++)
            {
                for (int n = 0; n + 1 < rings.Length; n++)
                {
                    Triangle(t, At(s, n), At(s + 1, n), At(s + 1, n + 1));
                    Triangle(t, At(s, n), At(s + 1, n + 1), At(s, n + 1));
                }
                Triangle(t, At(s, 0), At(s + 1, 0), V(0, rings[0].y, 0));
                int last = rings.Length - 1;
                Triangle(t, At(s, last), At(s + 1, last), V(0, rings[last].y, 0));
            }
            return t.ToArray();
        }

        /// <summary>A lumpy upside-down cone with a flat top that meets the house.</summary>
        private static Vector3[] Rock()
        {
            Vector3[] t = Revolve(7, (0f, -0.5f), (0.24f, -0.2f), (0.46f, 0.14f), (0.62f, 0.5f));
            for (int i = 0; i < t.Length; i++)
            {
                Vector3 p = t[i];
                if (p.y > 0.49f) continue;
                // Depends only on position, so shared corners stay joined.
                float s = 1f + 0.3f * Mathf.Sin(p.x * 23.1f + p.y * 17.7f + p.z * 31.3f);
                t[i] = V(p.x * s, p.y, p.z * s);
            }
            return t;
        }

        /// <summary>Icosahedron subdivided once, diameter 1.</summary>
        private static Vector3[] Ball()
        {
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] v =
            {
                V(-1, g, 0), V(1, g, 0), V(-1, -g, 0), V(1, -g, 0), V(0, -1, g), V(0, 1, g),
                V(0, -1, -g), V(0, 1, -g), V(g, 0, -1), V(g, 0, 1), V(-g, 0, -1), V(-g, 0, 1)
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            var t = new List<Vector3>();
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = v[f[i]].normalized * 0.5f, b = v[f[i + 1]].normalized * 0.5f, c = v[f[i + 2]].normalized * 0.5f;
                Vector3 ab = (a + b).normalized * 0.5f, bc = (b + c).normalized * 0.5f, ca = (c + a).normalized * 0.5f;
                Triangle(t, a, ab, ca);
                Triangle(t, ab, b, bc);
                Triangle(t, ca, bc, c);
                Triangle(t, ab, bc, ca);
            }
            return t.ToArray();
        }
    }
}
