using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The few small things no model is named for: the pot, the flames, a garden bed, wet soil.</summary>
    internal sealed class Shapes
    {
        private static readonly Color Iron = new Color(.20f, .19f, .24f), Bark = new Color(.26f, .17f, .16f),
            Plank = new Color(.46f, .31f, .22f), Soil = new Color(.27f, .18f, .15f), Dark = new Color(.13f, .09f, .09f);

        private readonly List<Mesh> made = new List<Mesh>();
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Color> colours = new List<Color>();
        private readonly List<int> indices = new List<int>();

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
        {
            int n = points.Count;
            points.Add(a);
            points.Add(b);
            points.Add(c);
            points.Add(d);
            Color linear = colour.linear; // as the models' files have it
            linear.a = 0f;
            for (int i = 0; i < 4; i++) colours.Add(linear);
            indices.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }

        private void Box(Vector3 middle, Vector3 size, Color colour)
        {
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = middle + Vector3.Scale(size / 2f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Quad(p[0], p[2], p[3], p[1], colour);
            Quad(p[5], p[7], p[6], p[4], colour);
            Quad(p[4], p[6], p[2], p[0], colour);
            Quad(p[1], p[3], p[7], p[5], colour);
            Quad(p[2], p[6], p[7], p[3], colour);
            Quad(p[4], p[0], p[1], p[5], colour);
        }

        /// <summary>A round band from one ring to the next.</summary>
        private void Band(float low, float lowRadius, float high, float highRadius, Color colour)
        {
            const int sides = 10;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var q = new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b));
                Quad(p * lowRadius + Vector3.up * low, p * highRadius + Vector3.up * high, q * highRadius + Vector3.up * high, q * lowRadius + Vector3.up * low, colour);
            }
        }

        private GameObject Done(Transform parent, string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            points.Clear();
            colours.Clear();
            indices.Clear();
            made.Add(mesh);
            return Kit.Show(parent, name, mesh, Models.Material("Solid"));
        }

        /// <summary>A small iron pot with its bail, the bottom at the origin.</summary>
        public GameObject Pot(Transform parent)
        {
            Band(0f, .08f, .04f, .14f, Iron);
            Band(.04f, .14f, .17f, .15f, Iron);
            Band(.17f, .15f, .19f, .12f, Iron * 1.3f);
            Band(.19f, .12f, .17f, .001f, Dark);
            Box(new Vector3(-.14f, .24f, 0), new Vector3(.012f, .12f, .012f), Iron);
            Box(new Vector3(.14f, .24f, 0), new Vector3(.012f, .12f, .012f), Iron);
            Box(new Vector3(0, .30f, 0), new Vector3(.29f, .012f, .012f), Iron);
            return Done(parent, "Pot");
        }

        /// <summary>Two forked sticks and one across, for the pot to hang from over a fire.</summary>
        public GameObject Rack(Transform parent)
        {
            Box(new Vector3(-.55f, .42f, 0), new Vector3(.05f, .84f, .05f), Bark);
            Box(new Vector3(.55f, .42f, 0), new Vector3(.05f, .84f, .05f), Bark);
            Box(new Vector3(0, .84f, 0), new Vector3(1.2f, .035f, .035f), Bark);
            return Done(parent, "Rack");
        }

        /// <summary>A low wooden frame with soil in it.</summary>
        public GameObject BedFrame(Transform parent)
        {
            Box(new Vector3(0, .06f, -.45f), new Vector3(1.6f, .2f, .09f), Plank);
            Box(new Vector3(0, .06f, .45f), new Vector3(1.6f, .2f, .09f), Plank);
            Box(new Vector3(-.76f, .06f, 0), new Vector3(.09f, .2f, .82f), Plank);
            Box(new Vector3(.76f, .06f, 0), new Vector3(.09f, .2f, .82f), Plank);
            Box(new Vector3(0, .02f, 0), new Vector3(1.45f, .2f, .82f), Soil);
            return Done(parent, "Bed");
        }

        /// <summary>A round dark patch: watered soil.</summary>
        public GameObject Wet(Transform parent)
        {
            Band(.006f, .17f, .012f, .001f, Dark);
            return Done(parent, "Wet soil");
        }

        /// <summary>A few crossed cards for the flame shader, the foot at the origin.</summary>
        public GameObject Flames(Transform parent, Material material)
        {
            var at = new Vector3[20];
            var uvs = new Vector2[20];
            var cards = new Vector2[20];
            var all = new int[30];
            var each = new (float x, float z, float yaw, float wide, float high)[]
            {
                (0f, 0f, 0f, .55f, .7f), (.04f, .03f, 60f, .46f, .55f), (-.05f, -.02f, 120f, .46f, .6f), (.1f, -.08f, 30f, .28f, .36f), (-.1f, .08f, 100f, .28f, .4f)
            };
            for (int i = 0; i < each.Length; i++)
            {
                float a = each[i].yaw * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * each[i].wide * .5f;
                var foot = new Vector3(each[i].x, 0, each[i].z);
                int n = i * 4;
                at[n] = foot - side;
                at[n + 1] = foot - side + Vector3.up * each[i].high;
                at[n + 2] = foot + side + Vector3.up * each[i].high;
                at[n + 3] = foot + side;
                uvs[n] = new Vector2(0, 0);
                uvs[n + 1] = new Vector2(0, 1);
                uvs[n + 2] = new Vector2(1, 1);
                uvs[n + 3] = new Vector2(1, 0);
                for (int k = 0; k < 4; k++) cards[n + k] = new Vector2(i * 7.3f, 0);
                int t = i * 6;
                all[t] = n;
                all[t + 1] = n + 1;
                all[t + 2] = n + 2;
                all[t + 3] = n;
                all[t + 4] = n + 2;
                all[t + 5] = n + 3;
            }
            var mesh = new Mesh { name = "Flames", vertices = at, uv = uvs, uv2 = cards, triangles = all };
            mesh.RecalculateBounds();
            made.Add(mesh);
            return Kit.Show(parent, "Flames", mesh, material);
        }

        public void Discard()
        {
            foreach (Mesh mesh in made) Object.Destroy(mesh);
            made.Clear();
        }
    }
}
