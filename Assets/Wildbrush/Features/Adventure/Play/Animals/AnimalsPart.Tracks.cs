using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    // The bear's traces as things to see: paw prints, a scratched snag and its bed at the den. Made from the
    // map alone, so friends find the same ones.
    internal sealed partial class AnimalsPart
    {
        private const float TracesSeen = 110f;

        private readonly List<(GameObject shown, Vector2 at)> traces = new List<(GameObject, Vector2)>();
        private readonly List<Mesh> traceMeshes = new List<Mesh>();

        private readonly List<Vector3> corners = new List<Vector3>(), normals = new List<Vector3>();
        private readonly List<Color> colours = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        private static Color Paint(int rgb)
        {
            Color given = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0);
            Color c = given.linear;
            c.a = 0f; // alpha is how far the wind moves it
            return c;
        }

        private void MakeTraces()
        {
            if (wilds.Without.Contains(Species.Bear)) return;
            foreach (Den den in wilds.AllDens)
            {
                Vector2 home = den.Home;
                Vector2 out_ = wilds.Footing.HasHome ? (wilds.Footing.Home - home).normalized : Vector2.up;
                Bed(home);
                Snag(home, out_);
                if (den.Round.Count < 2) Trail(home + out_ * 4f, out_);
                for (int i = 1; i < den.Round.Count; i++)
                {
                    Vector2 way = (den.Round[i] - home).normalized;
                    Trail(home + way * 4f, way);
                    Trail(den.Round[i] - way * 2f, -way);
                }
            }
        }

        private void ShowTraces()
        {
            var me = new Vector2(Play.Walker.Position.x, Play.Walker.Position.z);
            foreach ((GameObject shown, Vector2 at) in traces)
                shown.SetActive((at - me).sqrMagnitude < TracesSeen * TracesSeen);
        }

        private void FreeTraces()
        {
            foreach (Mesh mesh in traceMeshes) Object.Destroy(mesh);
            traceMeshes.Clear();
            traces.Clear();
            Play.World.Trodden.Clear();
        }

        /// <summary>A flat patch on the ground, its rim a little uneven.</summary>
        private void Patch(Vector2 at, Vector2 forward, float side, float ahead, Color colour, float lift)
        {
            var right = new Vector2(forward.y, -forward.x);
            int first = corners.Count;
            Corner(OnGround(at) + Vector3.up * lift, Vector3.up, colour);
            const int round = 9;
            for (int i = 0; i < round; i++)
            {
                float a = i * Mathf.PI * 2f / round;
                Vector2 p = at + right * (Mathf.Cos(a) * side) + forward * (Mathf.Sin(a) * ahead);
                Corner(OnGround(p) + Vector3.up * lift, Vector3.up, colour);
            }
            for (int i = 0; i < round; i++) Triangle(first, first + 1 + (i + 1) % round, first + 1 + i);
        }

        private void Corner(Vector3 at, Vector3 normal, Color colour)
        {
            corners.Add(at);
            normals.Add(normal);
            colours.Add(colour);
        }

        private void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>Broad hind pads, five toes before each and the dots of the claws, left and right in turn.</summary>
        private void Trail(Vector2 from, Vector2 way)
        {
            var right = new Vector2(way.y, -way.x);
            Color mud = Paint(0x2a1a10);
            for (int i = 0; i < 16; i++)
            {
                Vector2 at = from + way * (i * .8f) + right * (i % 2 == 0 ? .22f : -.22f);
                if (Play.World.Height(at.x, at.y) < WorldData.WaterLevel + .05f) continue;
                Play.World.Trodden.Add((at.x, at.y));
                Patch(at, way, .12f, .10f, mud, .035f);
                for (int toe = -2; toe <= 2; toe++)
                {
                    Vector2 tip = at + right * (toe * .058f) + way * (.165f - .012f * toe * toe);
                    Patch(tip, way, .027f, .033f, mud, .035f);
                    Patch(tip + way * .058f, way, .008f, .018f, mud, .035f);
                }
            }
            Done("BearTracks", from + way * 6f);
            // Grass that stood here already is laid again without these spots.
            Vector2 mid = from + way * 6f;
            Play.Studio.View?.Touch(Area.Around(mid.x, mid.y, 8f));
        }

        /// <summary>A trodden round of dark earth with dry grass dragged into a ring.</summary>
        private void Bed(Vector2 at)
        {
            var dice = new System.Random(Play.World.Seed * 13 + (int)at.x);
            Patch(at, Vector2.up, 1.1f, .95f, Paint(0x33241a), .03f);
            for (int i = 0; i < 90; i++)
            {
                float a = (float)dice.NextDouble() * 6.283f, far = .8f + (float)dice.NextDouble() * .7f;
                var p = at + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * far;
                float lie = a + 1.57f + ((float)dice.NextDouble() - .5f);
                Patch(p, new Vector2(Mathf.Sin(lie), Mathf.Cos(lie)), .025f, .22f, Paint(i % 3 == 0 ? 0x8a6a3a : 0xb39258), .05f + (float)dice.NextDouble() * .07f);
            }
            Done("BearBed", at);
        }

        /// <summary>A broken trunk near the den, clawed pale higher than one's head on every side.</summary>
        private void Snag(Vector2 home, Vector2 toward)
        {
            float turn = Mathf.Atan2(toward.x, toward.y);
            Vector2 at = home + toward * 9f;
            for (int i = 0; i < 12; i++)
            {
                float a = turn + (i % 2 == 0 ? 1f : -1f) * (.35f + i * .22f);
                Vector2 p = home + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 8f;
                if (!wilds.Footing.Open(p.x, p.y, .6f)) continue;
                at = p;
                break;
            }
            Vector3 foot = OnGround(at) - Vector3.up * .15f;
            Color bark = Paint(0x4a3020), wood = Paint(0xd9b47c);
            const int sides = 9;
            int first = corners.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 6.283f / sides;
                var n = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Corner(foot + n * .34f, n, bark);
                Corner(foot + n * .23f + Vector3.up * (2.7f + .28f * Mathf.Sin(i % sides * 2.4f)), n, bark);
            }
            for (int i = 0; i < sides; i++)
            {
                int k = first + i * 2;
                Triangle(k, k + 1, k + 3);
                Triangle(k, k + 3, k + 2);
                // the broken top
                int top = corners.Count;
                Corner(corners[k + 1], Vector3.up, wood);
                Corner(corners[k + 3], Vector3.up, wood);
                Corner(foot + Vector3.up * 2.55f, Vector3.up, wood);
                Triangle(top, top + 2, top + 1);
            }
            // Four claws side by side, drawn down and a little across.
            for (int face = 0; face < 3; face++)
            for (int claw = 0; claw < 4; claw++)
            {
                float a = turn + face * 2.094f + (claw - 1.5f) * .24f;
                int k = corners.Count;
                for (int step = 0; step < 2; step++)
                {
                    float y = step == 0 ? 2.25f - .04f * claw : 1.45f - .07f * claw, slant = a + step * .2f;
                    float r = Mathf.Lerp(.34f, .23f, y / 2.7f) + .012f;
                    foreach (float wide in new[] { -.06f, .06f })
                    {
                        var n = new Vector3(Mathf.Sin(slant + wide), 0f, Mathf.Cos(slant + wide));
                        Corner(foot + n * r + Vector3.up * y, n, wood);
                    }
                }
                Triangle(k, k + 2, k + 3);
                Triangle(k, k + 3, k + 1);
            }
            Done("BearScratches", at);
        }

        private void Done(string name, Vector2 at)
        {
            if (corners.Count > 0)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(corners);
                mesh.SetNormals(normals);
                mesh.SetColors(colours);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                traceMeshes.Add(mesh);
                traces.Add((Kit.Show(Play.Root, name, mesh, Models.Material("Solid")), at));
            }
            corners.Clear();
            normals.Clear();
            colours.Clear();
            triangles.Clear();
        }
    }
}
