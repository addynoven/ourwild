using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The pier, the rowing boat and the lighthouse, built in code. Shapes after the approved sketch.
    /// Wood uses the wood picture (colour times 1.75), paint a plain white one.
    /// </summary>
    public static class ThingModels
    {
        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        /// <summary>A plank or beam: a box of this size, turned.</summary>
        private static void Box(SolidMesh m, Vector3 at, Vector3 size, Quaternion turn, Color color)
        {
            Vector3 h = size * .5f;
            foreach ((Vector3 n, Vector3 u, Vector3 v) in new[]
            {
                (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.forward),
                (Vector3.right, Vector3.forward, Vector3.up), (Vector3.left, Vector3.forward, Vector3.up),
                (Vector3.forward, Vector3.right, Vector3.up), (Vector3.back, Vector3.right, Vector3.up)
            })
            {
                int start = m.Vertices;
                float long_ = Mathf.Abs(Vector3.Dot(u, size)), wide = Mathf.Abs(Vector3.Dot(v, size));
                for (int i = 0; i < 4; i++)
                {
                    float a = i == 1 || i == 2 ? 1 : -1, b = i >= 2 ? 1 : -1;
                    Vector3 p = Vector3.Scale(n + u * a + v * b, h);
                    m.Add(at + turn * p, turn * n, color, new Vector2((a + 1) * .5f * long_, (b + 1) * .5f * wide) * .5f);
                }
                m.Triangle(start, start + 1, start + 2);
                m.Triangle(start, start + 2, start + 3);
            }
        }

        /// <summary>A round log or rope from one point to another.</summary>
        private static void Log(SolidMesh m, Vector3 from, Vector3 to, float radius, Color color, float toRadius = -1f, int sides = 8)
        {
            if (toRadius < 0f) toRadius = radius;
            Vector3 along = to - from;
            float length = along.magnitude;
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, along / Mathf.Max(length, 1e-4f));
            int start = m.Vertices;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 n = turn * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Add(from + n * radius, n, color, new Vector2(i / (float)sides, 0));
                m.Add(to + n * toRadius, n, color, new Vector2(i / (float)sides, length * .5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                m.Triangle(a, a + 1, a + 2);
                m.Triangle(a + 2, a + 1, a + 3);
            }
            // The cut end on top.
            int middle = m.Vertices;
            Vector3 up = turn * Vector3.up;
            m.Add(to, up, color, new Vector2(.5f, .5f));
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                m.Add(to + turn * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * toRadius, up, color, new Vector2(.5f, .5f));
            }
            for (int i = 0; i < sides; i++) m.Triangle(middle, middle + 1 + i, middle + 2 + i);
        }

        /// <summary>
        /// A pier in its own space: it starts at the origin and runs along +z, the deck at y = 0. Where
        /// the bed lies below the deck is asked of <paramref name="bed"/>, so every post reaches down.
        /// </summary>
        public static Mesh Pier(float length, System.Func<float, float> bed, int seed)
        {
            var m = new SolidMesh();
            var r = new Lcg(seed);
            for (float z = .15f; z < length; z += .44f)
                Box(m, new Vector3(r.Range(-.05f, .05f), -.045f + r.Range(-.012f, .016f), z), new Vector3(2.05f + r.Range(-.1f, .14f), .09f, .39f),
                    Quaternion.Euler(r.Range(-.6f, .6f), r.Range(-1.5f, 1.5f), r.Range(-.8f, .8f)),
                    Color.Lerp(C(.46f, .34f, .36f), C(.70f, .50f, .44f), r.Next()));
            int bays = Mathf.Max(2, Mathf.RoundToInt(length / 2.6f));
            float bay = (length - .4f) / bays;
            var wood = C(.36f, .27f, .33f);
            var rope = C(.74f, .62f, .50f);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(m, new Vector3(side * .82f, -.16f, length * .5f), new Vector3(.14f, .14f, length), Quaternion.identity, wood);
                for (int i = 0; i <= bays; i++)
                {
                    float z = .2f + i * bay, top = r.Range(.72f, 1.05f);
                    Log(m, new Vector3(side * 1.03f, Mathf.Min(bed(z) - .3f, -.3f), z + r.Range(-.05f, .05f)), new Vector3(side * 1.02f, top, z), .12f, wood, .1f);
                    if (i == bays) continue;
                    // The rope sags from post to post.
                    Vector3 last = new Vector3(side * 1.02f, .62f, z);
                    for (int k = 1; k <= 8; k++)
                    {
                        float f = k / 8f;
                        var next = new Vector3(side * 1.02f, .62f - Mathf.Sin(f * Mathf.PI) * .24f, z + f * bay);
                        Log(m, last, next, .024f, rope, -1f, 5);
                        last = next;
                    }
                }
            }
            // A lantern on a tall post near the far end.
            float at = length - .6f;
            Log(m, new Vector3(-1.02f, -.2f, at), new Vector3(-1.02f, 2.1f, at), .055f, C(.30f, .24f, .30f));
            Box(m, new Vector3(-1.02f, 2.46f, at), new Vector3(.34f, .06f, .34f), Quaternion.identity, C(.24f, .20f, .28f));
            return m.Build();
        }

        public static Vector3 PierLamp(float length) => new Vector3(-1.02f, 2.28f, length - .6f);

        private const float Long = 3.5f;

        private static float Beam(float t) => .72f * Mathf.Pow(Mathf.Sin(Mathf.Min(1f, .1f + t * .9f) * 3.0f), .62f) * (t > .9f ? 1f - (t - .9f) * 1.5f : 1f);
        private static float Sheer(float t) => .42f + .34f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 2.3f);

        private static void Hull(SolidMesh m, Color color, float wide, float lift, float tall)
        {
            const int along = 28, around = 14;
            int start = m.Vertices;
            for (int i = 0; i <= along; i++)
            {
                float t = i / (float)along, z = (t - .5f) * Long * wide;
                float b = Mathf.Max(.015f, Beam(t)), top = Sheer(t), low = -.18f + .32f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 3.2f);
                for (int j = 0; j <= around; j++)
                {
                    float a = j / (float)around * 2f - 1f, q = Mathf.Abs(a);
                    var p = new Vector3(Mathf.Sign(a) * b * Mathf.Pow(q, .62f) * wide, (low + (top - low) * Mathf.Pow(q, 2.1f)) * tall + lift, z);
                    var n = new Vector3(Mathf.Sign(a) * (.3f + q), -(1.1f - q), 0).normalized;
                    m.Add(p, n, color, new Vector2(t * 1.6f, j / (float)around * 3f));
                }
            }
            // Close both ends.
            foreach (int end in new[] { 0, along })
            {
                int row = start + end * (around + 1), middle = m.Vertices;
                float t = end / (float)along;
                var face = end == 0 ? Vector3.back : Vector3.forward;
                m.Add(new Vector3(0, Sheer(t) * tall + lift, (t - .5f) * Long * wide), face, color, Vector2.zero);
                int first = m.Vertices;
                for (int j = 0; j <= around; j++)
                {
                    float a = j / (float)around * 2f - 1f, q = Mathf.Abs(a);
                    float b = Mathf.Max(.015f, Beam(t)), top = Sheer(t), low = -.18f + .32f;
                    m.Add(new Vector3(Mathf.Sign(a) * b * Mathf.Pow(q, .62f) * wide, (low + (top - low) * Mathf.Pow(q, 2.1f)) * tall + lift,
                        (t - .5f) * Long * wide), face, color, new Vector2(j / (float)around, 0));
                }
                for (int j = 0; j < around; j++) m.Triangle(middle, first + j, first + j + 1);
            }
            for (int i = 0; i < along; i++)
            for (int j = 0; j < around; j++)
            {
                int a = start + i * (around + 1) + j, b = a + around + 1;
                m.Triangle(a, a + 1, b);
                m.Triangle(a + 1, b + 1, b);
            }
        }

        /// <summary>The boat, bow towards +z, the waterline at y = 0.</summary>
        public static Mesh Boat()
        {
            var m = new SolidMesh();
            Hull(m, C(.62f, .22f, .21f), 1f, 0f, 1f);
            Hull(m, C(.64f, .48f, .38f), .93f, .045f, .96f);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 27; i++)
                {
                    float t = i / 28f, t2 = (i + 1) / 28f;
                    var a = new Vector3(side * Beam(t), Sheer(t), (t - .5f) * Long);
                    var b = new Vector3(side * Beam(t2), Sheer(t2), (t2 - .5f) * Long);
                    Log(m, a, b, .045f, C(.82f, .70f, .56f), -1f, 6);
                }
            // Floor boards, above the water line, so that no water shows inside.
            for (int i = -2; i <= 2; i++)
                Box(m, new Vector3(i * .17f, .005f, 0), new Vector3(.16f, .03f, 2.3f - Mathf.Abs(i) * .22f), Quaternion.identity, C(.56f, .40f, .32f));
            foreach (float z in new[] { -.95f, -.05f, .9f })
                Box(m, new Vector3(0, .25f, z), new Vector3(1.22f - Mathf.Abs(z) * .24f, .06f, .26f), Quaternion.identity, C(.72f, .52f, .40f));
            return m.Build();
        }

        /// <summary>One oar in its own space: the oarlock at the origin, the blade out along +x.</summary>
        public static Mesh Oar()
        {
            var m = new SolidMesh();
            var wood = C(.82f, .66f, .50f);
            Log(m, new Vector3(-.55f, 0, 0), new Vector3(1.5f, 0, 0), .03f, wood, -1f, 6);
            Box(m, new Vector3(1.72f, 0, 0), new Vector3(.52f, .03f, .17f), Quaternion.identity, wood);
            return m.Build();
        }

        public static readonly Vector3 Oarlock = new Vector3(.68f, .52f, -.1f);

        /// <summary>Lighthouse in its own space: y = 0 is the waterline or the ground under it.</summary>
        public const float LampHeight = 14.4f;

        private static void Ring(SolidMesh m, float y0, float r0, float y1, float r1, Color color, int sides = 24)
        {
            int start = m.Vertices;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var out_ = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 n = (out_ * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
                m.Add(out_ * r0 + Vector3.up * y0, n, color, new Vector2(i / (float)sides * 4f, y0 * .4f));
                m.Add(out_ * r1 + Vector3.up * y1, n, color, new Vector2(i / (float)sides * 4f, y1 * .4f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                m.Triangle(a, a + 1, a + 2);
                m.Triangle(a + 2, a + 1, a + 3);
            }
        }

        /// <summary>Striped tower, gallery and cap: paint, not wood.</summary>
        public static Mesh Tower()
        {
            var m = new SolidMesh();
            const float foot = .6f, top = 13.1f;
            // Paint is drawn brighter than it is mixed (the shader multiplies by the wood picture's 1.75).
            Color white = C(.55f, .52f, .50f), red = C(.47f, .15f, .15f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f, b = (i + 1) / 6f;
                Ring(m, Mathf.Lerp(foot, top, a), Mathf.Lerp(2.1f, 1.35f, a), Mathf.Lerp(foot, top, b), Mathf.Lerp(2.1f, 1.35f, b), i % 2 == 0 ? white : red);
            }
            var dark = C(.17f, .14f, .21f);
            Ring(m, top, 1.35f, top, 1.95f, dark);
            Ring(m, top, 1.95f, top + .42f, 1.95f, dark);
            Ring(m, top + .42f, 1.95f, top + .42f, 1f, dark);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                var p = new Vector3(Mathf.Cos(a) * 1.08f, 0, Mathf.Sin(a) * 1.08f);
                Log(m, p + Vector3.up * (top + .42f), p + Vector3.up * (LampHeight + .9f), .055f, dark, -1f, 5);
            }
            var cap = C(.38f, .12f, .14f);
            Ring(m, LampHeight + .9f, 1.6f, LampHeight + 2.3f, .02f, cap);
            Ring(m, LampHeight + .9f, .9f, LampHeight + .9f, 1.6f, cap);
            Log(m, new Vector3(0, LampHeight + 2.2f, 0), new Vector3(0, LampHeight + 2.9f, 0), .08f, cap);
            // A door at the foot.
            Box(m, new Vector3(0, foot + 1f, -2.04f), new Vector3(.95f, 1.9f, .14f), Quaternion.Euler(-3.4f, 0, 0), dark);
            return m.Build();
        }

        /// <summary>The boulders a lighthouse stands on.</summary>
        public static Mesh LighthouseRock(int seed)
        {
            var m = new SolidMesh();
            var r = new Lcg(seed);
            for (int i = 0; i < 34; i++)
            {
                float a = r.Range(0, 6.283f), q = Mathf.Pow(r.Next(), .6f) * 5.6f;
                float tall = (1.5f - q * .17f) * r.Range(.8f, 1.35f);
                var rock = new Rock
                {
                    X = Mathf.Cos(a) * q, Y = -.45f + r.Range(0, .3f), Z = Mathf.Sin(a) * q,
                    Sx = r.Range(1.1f, 2.2f), Sy = tall + .35f, Sz = r.Range(1.1f, 2.1f),
                    R = r.Range(.40f, .56f), G = r.Range(.35f, .46f), B = r.Range(.46f, .52f), Turn = r.Range(0, 6.28f)
                };
                m.Boulder(rock, 2);
            }
            return m.Build();
        }

        private static Mesh Flat(List<Vector3> points, List<Color> colors, List<Vector2> uvs, List<int> indices)
        {
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The lamp room's glass.</summary>
        public static Mesh Lamp()
        {
            var m = new SolidMesh();
            Ring(m, LampHeight - .85f, 1f, LampHeight + .9f, 1f, C(1f, .95f, .75f), 20);
            return m.Build();
        }

        /// <summary>Two beams, one each way, each two crossed sheets widening outwards.</summary>
        public static Mesh Beams()
        {
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            var warm = new Color(1f, .84f, .58f, .65f);
            foreach (float way in new[] { -1f, 1f })
            foreach (Vector3 across in new[] { Vector3.up, Vector3.forward })
            {
                int start = points.Count;
                for (int i = 0; i < 4; i++)
                {
                    float u = i >= 2 ? 1 : 0, v = i == 1 || i == 2 ? 1 : 0;
                    float half = Mathf.Lerp(.55f, across == Vector3.up ? 3.6f : 4.6f, u);
                    points.Add(new Vector3(way * u * 46f, LampHeight, 0) + across * ((v * 2f - 1f) * half));
                    colors.Add(warm);
                    uvs.Add(new Vector2(u, v));
                }
                indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            return Flat(points, colors, uvs, indices);
        }
    }
}
