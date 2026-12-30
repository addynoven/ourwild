using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>Plain shapes made in code, to try the spot with before the models are there (<c>-standins</c>).</summary>
    public static class StandIns
    {
        private sealed class Shape
        {
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<Color> colours = new List<Color>();
            private readonly List<int> indices = new List<int>(), glow = new List<int>();

            private void Corner(Vector3 p, Color colour, float wind)
            {
                Color c = colour.linear; // as the models' files have it
                c.a = wind;
                points.Add(p);
                colours.Add(c);
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color colour, float wind = 0f, bool shines = false, float tip = -1f)
            {
                int n = points.Count;
                Corner(a, colour, wind);
                Corner(b, colour, wind);
                Corner(c, colour, tip < 0f ? wind : tip);
                (shines ? glow : indices).AddRange(new[] { n, n + 1, n + 2 });
            }

            public void Box(Vector3 middle, Vector3 size, Color colour, float yaw = 0f, bool shines = false)
            {
                var turn = Quaternion.Euler(0, yaw, 0);
                var p = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    p[i] = middle + turn * Vector3.Scale(size / 2f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                int[] faces = { 0, 2, 3, 1, 5, 7, 6, 4, 4, 6, 2, 0, 1, 3, 7, 5, 2, 6, 7, 3, 4, 0, 1, 5 };
                for (int f = 0; f < 24; f += 4)
                {
                    Triangle(p[faces[f]], p[faces[f + 1]], p[faces[f + 2]], colour, 0f, shines);
                    Triangle(p[faces[f]], p[faces[f + 2]], p[faces[f + 3]], colour, 0f, shines);
                }
            }

            /// <summary>A ragged cone: tree crowns, stones, flames.</summary>
            public void Cone(Vector3 foot, float radius, float height, int sides, Color colour, float ragged, float wind = 0f, bool shines = false)
            {
                Vector3 Ring(int i)
                {
                    float a = i % sides * Mathf.PI * 2f / sides;
                    float r = radius * (i % 2 == 0 ? 1f : 1f - ragged);
                    return foot + new Vector3(Mathf.Sin(a) * r, i % 2 == 0 ? -height * ragged * .3f : 0f, Mathf.Cos(a) * r);
                }
                Vector3 top = foot + Vector3.up * height;
                for (int i = 0; i < sides; i++) Triangle(Ring(i), Ring(i + 1), top, colour, wind * .5f, shines, wind);
            }

            public Model Done(string name)
            {
                var mesh = new Mesh { name = name + "_LOD0" };
                mesh.SetVertices(points);
                mesh.SetColors(colours);
                mesh.subMeshCount = glow.Count > 0 ? 2 : 1;
                mesh.SetTriangles(indices, 0);
                if (glow.Count > 0) mesh.SetTriangles(glow, 1);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var model = new Model { Name = name };
                model.Add(0, new ModelPart
                {
                    Mesh = mesh,
                    Materials = glow.Count > 0 ? new[] { Models.Material("Solid"), Models.Material("Glow") } : new[] { Models.Material("Solid") }
                });
                return model.Done();
            }
        }

        private static readonly Color Bark = new Color(.24f, .16f, .18f), Needle = new Color(.12f, .28f, .30f),
            Blade = new Color(.55f, .50f, .25f), Stone = new Color(.40f, .42f, .52f), Plank = new Color(.45f, .28f, .22f),
            Cloth = new Color(.55f, .30f, .22f), Fur = new Color(.55f, .34f, .22f), Fire = new Color(1f, .62f, .2f),
            Lit = new Color(1f, .75f, .38f), Skin = new Color(.75f, .52f, .42f), Coat = new Color(.22f, .30f, .42f);

        public static Model Make(string kind)
        {
            var s = new Shape();
            var random = new System.Random(kind.Length * 31);
            switch (kind)
            {
                case "pine":
                    s.Cone(Vector3.zero, .22f, 7f, 6, Bark, 0f);
                    for (int i = 0; i < 6; i++)
                        s.Cone(new Vector3(0, 1.6f + i * 1.05f, 0), 2.1f - i * .28f, 1.9f - i * .1f, 14, Needle, .45f, .2f + i * .1f);
                    break;
                case "grass":
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * 2.4f, r = (float)random.NextDouble() * .3f, h = .45f + (float)random.NextDouble() * .5f;
                        var foot = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                        var side = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * .025f;
                        s.Triangle(foot - side, foot + side, foot * 1.8f + Vector3.up * h, Blade, 0f, false, 1f);
                    }
                    break;
                case "bush":
                    for (int i = 0; i < 5; i++)
                        s.Cone(new Vector3(Mathf.Sin(i * 1.3f) * .4f, 0, Mathf.Cos(i * 1.3f) * .4f), .5f, .7f + i * .1f, 9, Needle, .5f, .4f);
                    break;
                case "rock":
                    s.Cone(Vector3.zero, .8f, .65f, 7, Stone, .3f);
                    s.Cone(new Vector3(.45f, 0, .2f), .45f, .4f, 5, Stone, .2f);
                    break;
                case "log":
                    s.Box(new Vector3(0, .2f, 0), new Vector3(3f, .38f, .4f), Bark, 3f);
                    s.Box(new Vector3(.6f, .45f, .1f), new Vector3(.12f, .5f, .12f), Bark, 20f);
                    break;
                case "tent":
                    var ridge = new Vector3(0, 1.3f, 0);
                    Vector3 front = new Vector3(0, 0, -1.3f), back = new Vector3(0, 0, 1.3f), wide = new Vector3(1.1f, 0, 0);
                    s.Triangle(front - wide, back - wide, ridge + back, Cloth);
                    s.Triangle(front - wide, ridge + back, ridge + front, Cloth);
                    s.Triangle(back + wide, front + wide, ridge + front, Cloth);
                    s.Triangle(back + wide, ridge + front, ridge + back, Cloth);
                    s.Triangle(back - wide, back + wide, ridge + back, Cloth * .7f);
                    break;
                case "campfire":
                    for (int i = 0; i < 9; i++)
                        s.Cone(new Vector3(Mathf.Sin(i * .7f) * .55f, 0, Mathf.Cos(i * .7f) * .55f), .16f, .18f, 5, Stone, .2f);
                    for (int i = 0; i < 4; i++) s.Box(new Vector3(0, .1f, 0), new Vector3(.75f, .1f, .11f), Bark, i * 47f);
                    s.Cone(new Vector3(0, .12f, 0), .26f, .7f, 8, Fire, .4f, .9f, true);
                    s.Cone(new Vector3(.08f, .12f, .05f), .14f, .5f, 6, Lit, .3f, .9f, true);
                    break;
                case "deer":
                    s.Box(new Vector3(0, .95f, 0), new Vector3(.36f, .46f, 1.05f), Fur);
                    for (int i = 0; i < 4; i++)
                        s.Box(new Vector3(i % 2 == 0 ? -.12f : .12f, .38f, i < 2 ? -.4f : .4f), new Vector3(.08f, .76f, .1f), Fur * .7f);
                    break;
                case "deerhead":
                    // Its origin is where the neck leaves the body.
                    s.Box(new Vector3(0, .25f, .12f), new Vector3(.16f, .55f, .2f), Fur);
                    s.Box(new Vector3(0, .55f, .27f), new Vector3(.2f, .2f, .36f), Fur);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Triangle(new Vector3(i * .06f, .62f, .2f), new Vector3(i * .12f, .62f, .2f), new Vector3(i * .3f, 1.02f, .14f), Bark);
                        s.Triangle(new Vector3(i * .17f, .8f, .18f), new Vector3(i * .2f, .84f, .18f), new Vector3(i * .1f, 1.0f, .3f), Bark);
                    }
                    break;
                case "arms":
                    // Origin at the eye.
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(new Vector3(i * .26f, -.34f, .34f), new Vector3(.1f, .1f, .32f), Coat, i * -14f);
                        s.Box(new Vector3(i * .2f, -.32f, .55f), new Vector3(.08f, .06f, .12f), Skin, i * -14f);
                    }
                    break;
                case "body":
                    // Origin at the feet, no head.
                    s.Box(new Vector3(0, 1.15f, -.08f), new Vector3(.42f, .55f, .24f), Coat);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(new Vector3(i * .12f, .48f, -.02f), new Vector3(.17f, .82f, .2f), Coat * .7f);
                        s.Box(new Vector3(i * .12f, .06f, .06f), new Vector3(.17f, .12f, .32f), Bark);
                    }
                    break;
                case "rod":
                    s.Box(new Vector3(0, .55f, 0), new Vector3(.025f, 1.5f, .025f), Plank);
                    break;
                case "lantern":
                    s.Box(new Vector3(0, -.14f, 0), new Vector3(.12f, .16f, .12f), Lit, 0f, true);
                    s.Box(new Vector3(0, -.04f, 0), new Vector3(.16f, .04f, .16f), Bark);
                    s.Box(new Vector3(0, -.24f, 0), new Vector3(.16f, .04f, .16f), Bark);
                    break;
                case "axe":
                    s.Box(new Vector3(0, .25f, 0), new Vector3(.05f, .7f, .05f), Plank);
                    s.Box(new Vector3(0, .55f, .09f), new Vector3(.04f, .14f, .2f), Stone);
                    break;
                case "mug":
                    s.Box(new Vector3(0, 0, 0), new Vector3(.1f, .12f, .1f), Cloth);
                    s.Box(new Vector3(.07f, 0, 0), new Vector3(.04f, .08f, .02f), Cloth);
                    break;
                default:
                    s.Box(new Vector3(0, .5f, 0), Vector3.one, Stone);
                    break;
            }
            return s.Done("StandIn_" + kind);
        }

        /// <summary>The cabin after its plan: its floors, walls and furniture as boxes, and a roof.</summary>
        public static Model Cabin(CabinShape c)
        {
            var s = new Shape();
            void Box(PlanBox b, Color colour, float low) =>
                s.Box(new Vector3((b.x0 + b.x1) / 2, (low + b.y1) / 2, (b.z0 + b.z1) / 2), new Vector3(b.x1 - b.x0, b.y1 - low, b.z1 - b.z0), colour);
            foreach (PlanBox f in c.floors) s.Box(new Vector3((f.x0 + f.x1) / 2, f.y - .06f, (f.z0 + f.z1) / 2), new Vector3(f.x1 - f.x0, .12f, f.z1 - f.z0), Plank);
            foreach (PlanBox w in c.walls) Box(w, Plank * .75f, w.y0);
            foreach (PlanBox f in c.furniture) Box(f, Cloth, f.y0);
            for (float x = -4f; x <= 5.2f; x += 1.5f) s.Box(new Vector3(x, -.1f, 6.5f), new Vector3(.18f, 1.3f, .18f), Bark);
            var ridge = new Vector3(0, 4.9f, 0);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 a = new Vector3(i * 4.5f, 3.1f, -3.5f), b = new Vector3(i * 4.5f, 3.1f, 3.5f);
                s.Triangle(a, b, ridge + Vector3.forward * 3.5f, Bark);
                s.Triangle(a, ridge + Vector3.forward * 3.5f, ridge - Vector3.forward * 3.5f, Bark);
                s.Triangle(new Vector3(-4f, 3.2f, i * 2.99f), new Vector3(4f, 3.2f, i * 2.99f), ridge + Vector3.forward * (i * 3f), Plank * .7f);
            }
            foreach (PlanSpot l in c.lamps) s.Box(new Vector3(l.x, l.y, l.z), Vector3.one * .18f, Lit, 0f, true);
            return s.Done("StandIn_cabin");
        }
    }
}
