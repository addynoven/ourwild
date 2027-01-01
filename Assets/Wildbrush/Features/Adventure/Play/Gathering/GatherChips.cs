using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    internal enum ChipKind
    {
        Wood,
        Stone,
        Leaf,
        Dust,
        Needle
    }

    /// <summary>The little answer of the world to a deed: chips, splinters and leaves that fly and fall. And the glint.</summary>
    internal sealed class GatherChips
    {
        private const int Most = 160;

        private struct Chip
        {
            public Vector3 At, Speed;
            public Quaternion Turn;
            public Vector3 Spin;
            public float Floor, Left, Size;
            public ChipKind Kind;
        }

        private readonly Chip[] chips = new Chip[Most];
        private readonly Mesh[] meshes = new Mesh[5];
        private readonly System.Random random;
        private Mesh star;
        private int next;

        public GatherChips(System.Random random) => this.random = random;

        private float Roll(float a, float b) => a + (b - a) * (float)random.NextDouble();

        /// <summary>So many from this point, most of them towards <paramref name="way"/>.</summary>
        public void Burst(ChipKind kind, Vector3 at, Vector3 way, float floor, int count)
        {
            for (int i = 0; i < count; i++)
            {
                bool leaf = kind == ChipKind.Leaf || kind == ChipKind.Dust || kind == ChipKind.Needle;
                chips[next] = new Chip
                {
                    Kind = kind, At = at + new Vector3(Roll(-.08f, .08f), Roll(-.05f, .1f), Roll(-.08f, .08f)) * (leaf ? 3f : 1f),
                    Speed = leaf ? new Vector3(Roll(-.4f, .4f), Roll(.1f, .7f), Roll(-.4f, .4f)) : way * Roll(.5f, 1.8f) + new Vector3(Roll(-.8f, .8f), Roll(1.1f, 2.6f), Roll(-.8f, .8f)),
                    Turn = Quaternion.Euler(Roll(0f, 360f), Roll(0f, 360f), 0f), Spin = new Vector3(Roll(-500f, 500f), Roll(-300f, 300f), Roll(-400f, 400f)) * (leaf ? .3f : 1f),
                    Floor = floor + .01f, Left = Roll(1.3f, 2.2f), Size = Roll(.6f, 1.3f) * (kind == ChipKind.Wood ? .055f : kind == ChipKind.Dust ? .11f : kind == ChipKind.Needle ? .07f : .035f)
                };
                next = (next + 1) % Most;
            }
        }

        public void Tick(float step)
        {
            for (int i = 0; i < Most; i++)
            {
                if (chips[i].Left <= 0f) continue;
                Chip c = chips[i];
                c.Left -= step;
                if (c.At.y > c.Floor)
                {
                    bool light = c.Kind == ChipKind.Leaf || c.Kind == ChipKind.Dust || c.Kind == ChipKind.Needle;
                    c.Speed.y -= (light ? 1.1f : 9f) * step;
                    if (light) c.Speed.y = Mathf.Max(c.Speed.y, c.Kind == ChipKind.Dust ? -.25f : -.55f);
                    c.At += c.Speed * step;
                    c.Turn = Quaternion.Euler(c.Spin * step) * c.Turn;
                }
                else c.At.y = c.Floor;
                chips[i] = c;
                Vector3 shape = c.Kind == ChipKind.Wood ? new Vector3(1.6f, .3f, .7f) : c.Kind == ChipKind.Leaf ? new Vector3(1f, .08f, .7f) : c.Kind == ChipKind.Needle ? new Vector3(1.7f, .08f, .12f) : Vector3.one;
                Draw(Of(c.Kind), "Solid", Matrix4x4.TRS(c.At, c.Turn, shape * (c.Size * Mathf.Clamp01(c.Left / .4f))));
            }
        }

        /// <summary>A small soft star over what one looks at, now and then.</summary>
        public void Glint(Vector3 at, Vector3 eye, float strength, float now)
        {
            float t = Mathf.Repeat(now, 2.4f) / .7f;
            if (t >= 1f || strength <= .05f) return;
            if (star == null) star = Star();
            Vector3 to = eye - at;
            if (to.sqrMagnitude < .01f) return;
            Draw(star, "Glow", Matrix4x4.TRS(at + to.normalized * .12f, Quaternion.LookRotation(to) * Quaternion.Euler(0f, 0f, now * 20f % 360f), Vector3.one * (.035f * strength * Mathf.Sin(t * Mathf.PI))));
        }

        private static void Draw(Mesh mesh, string material, Matrix4x4 place)
        {
            if (OnDemandRendering.willCurrentFrameRender) Graphics.RenderMesh(new RenderParams(Models.Material(material)), mesh, 0, place);
        }

        private Mesh Of(ChipKind kind)
        {
            Mesh mesh = meshes[(int)kind];
            if (mesh != null) return mesh;
            Color colour = kind == ChipKind.Wood ? new Color(.78f, .56f, .34f) : kind == ChipKind.Stone ? new Color(.46f, .48f, .56f) : kind == ChipKind.Dust ? new Color(.60f, .53f, .42f)
                : kind == ChipKind.Needle ? new Color(.45f, .36f, .18f) : new Color(.36f, .46f, .20f);
            return meshes[(int)kind] = Shape("Chip", colour, new[]
            {
                new Vector3(-.5f, -.5f, -.4f), new Vector3(.5f, -.4f, -.5f), new Vector3(0f, -.5f, .5f), new Vector3(.05f, .5f, 0f)
            }, new[] { 0, 1, 2, 0, 3, 1, 1, 3, 2, 2, 3, 0 });
        }

        private static Mesh Star()
        {
            var points = new Vector3[9];
            var indices = new int[24];
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f, r = i % 2 == 0 ? 1f : .16f;
                points[i + 1] = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f);
                indices[i * 3] = 0;
                indices[i * 3 + 1] = i + 1;
                indices[i * 3 + 2] = (i + 1) % 8 + 1;
            }
            return Shape("Glint", new Color(1f, .87f, .60f), points, indices, true);
        }

        /// <summary>Corners of their own for every triangle, so that each side has its own light.</summary>
        private static Mesh Shape(string name, Color colour, Vector3[] corners, int[] sides, bool both = false)
        {
            int n = sides.Length;
            var points = new Vector3[n];
            var colours = new Color[n];
            var indices = new int[both ? n * 2 : n];
            Color c = colour.linear;
            c.a = 0f; // no wind
            for (int i = 0; i < n; i++)
            {
                points[i] = corners[sides[i]];
                colours[i] = c;
                indices[i] = i;
                if (both) indices[n + i] = i % 3 == 0 ? i : i % 3 == 1 ? i + 1 : i - 1;
            }
            var mesh = new Mesh { name = name, vertices = points, colors = colours, uv = new Vector2[n], triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Free()
        {
            foreach (Mesh mesh in meshes)
                if (mesh != null) Object.Destroy(mesh);
            if (star != null) Object.Destroy(star);
        }
    }
}
