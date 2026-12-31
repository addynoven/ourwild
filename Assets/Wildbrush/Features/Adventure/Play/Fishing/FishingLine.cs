using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The line in its soft curve, the float at its end, and rings where the land's water draws none (caves).</summary>
    internal sealed class FishingLine
    {
        private const int Points = 24, Rings = 4, RingPoints = 28;
        private const float RingLife = 2.6f, Tall = .15f;

        private struct Ring
        {
            public LineRenderer Line;
            public Vector3 At;
            public float Age, Strength;
        }

        private readonly LineRenderer line;
        private readonly Vector3[] points = new Vector3[Points], round = new Vector3[RingPoints];
        private readonly Ring[] rings = new Ring[Rings];
        private readonly Transform bob;
        private readonly Mesh mesh;
        private int nextRing;
        private float sag = .3f, tight, shiver;

        public FishingLine(Transform root)
        {
            line = Thread(root, "Line", Points);
            for (int i = 0; i < Rings; i++)
            {
                rings[i].Line = Thread(root, "Ring", RingPoints);
                rings[i].Line.loop = true;
                rings[i].Age = RingLife;
            }
            mesh = Bobber();
            bob = Kit.Show(root, "Float", mesh, Models.Material("Solid")).transform;
            Show(false);
        }

        private static LineRenderer Thread(Transform root, string name, int points)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var line = go.AddComponent<LineRenderer>();
            // Glow: a hair of light has no shaded side.
            line.sharedMaterial = Models.Material("Glow");
            line.positionCount = points;
            line.useWorldSpace = true;
            line.numCapVertices = 0;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        public void Show(bool on)
        {
            line.enabled = on;
            if (bob.gameObject.activeSelf != on) bob.gameObject.SetActive(on);
        }

        /// <param name="slack">0 a straight line to 1 the softest curve; it goes there softly.</param>
        /// <param name="tension">0 to 1: the line grows pale and hums.</param>
        /// <param name="level">The water it may lie on, or minus infinity.</param>
        public void Draw(Vector3 tip, Vector3 end, float slack, float tension, float level, Vector3 eye, float step)
        {
            sag = Mathf.Lerp(sag, slack, 1f - Mathf.Exp(-(slack < sag ? 9f : 2.5f) * step));
            tight = Mathf.Lerp(tight, tension, 1f - Mathf.Exp(-6f * step));
            shiver += step * 70f;
            float length = Vector3.Distance(tip, end), hang = Mathf.Min(length * .22f, 2.2f) * sag;
            float hum = Mathf.InverseLerp(.65f, 1.1f, tight) * .012f;
            Vector3 aside = Vector3.Cross(Vector3.up, end - tip).normalized;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f), belly = 4f * t * (1f - t);
                Vector3 p = Vector3.Lerp(tip, end, t);
                p.y -= hang * belly;
                // It lies on the water; it does not hang through it.
                if (p.y < level + .012f && tip.y > level) p.y = Mathf.Min(level + .012f, Mathf.Lerp(tip.y, end.y, t));
                points[i] = p + aside * (Mathf.Sin(shiver + t * 26f) * hum * belly);
            }
            line.SetPositions(points);
            line.startWidth = Wide(tip, eye);
            line.endWidth = Wide(end, eye);
            float dark = 1f - .72f * Atmosphere.Night;
            line.startColor = line.endColor = Paint(Color.Lerp(new Color(.50f, .52f, .54f), new Color(.98f, .95f, .88f), tight), dark);
        }

        /// <summary>A hair near by; far off never thinner than the screen can show.</summary>
        private static float Wide(Vector3 at, Vector3 eye) => Mathf.Max(.0022f, Vector3.Distance(at, eye) * .0011f);

        /// <summary>The models' shader takes linear colours, with the wind in the alpha: none here.</summary>
        internal static Color Paint(Color colour, float bright)
        {
            Color c = (colour * bright).linear;
            c.a = 0f;
            return c;
        }

        /// <param name="lean">Which way its top leans, a little.</param>
        public void Float(Vector3 at, Vector3 lean, Vector3 eye)
        {
            // Small as it is, it must be found again after a look away.
            float size = Mathf.Clamp(Vector3.Distance(at, eye) / 7f, 1f, 2.4f);
            bob.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, Vector3.up + lean));
            bob.localScale = Vector3.one * size;
        }

        /// <summary>A ring of our own, for water that has none.</summary>
        public void AddRing(Vector3 at, float strength)
        {
            ref Ring ring = ref rings[nextRing];
            nextRing = (nextRing + 1) % Rings;
            ring.At = at;
            ring.Age = 0f;
            ring.Strength = strength;
        }

        public void TickRings(float step, Vector3 eye)
        {
            for (int i = 0; i < Rings; i++)
            {
                ref Ring ring = ref rings[i];
                if (ring.Age >= RingLife)
                {
                    if (ring.Line.enabled) ring.Line.enabled = false;
                    continue;
                }
                ring.Age += step;
                float t = Mathf.Clamp01(ring.Age / RingLife), wide = .08f + 1.7f * (1f - (1f - t) * (1f - t));
                for (int k = 0; k < RingPoints; k++)
                {
                    float a = k * Mathf.PI * 2f / RingPoints;
                    round[k] = ring.At + new Vector3(Mathf.Sin(a) * wide, .015f, Mathf.Cos(a) * wide);
                }
                ring.Line.SetPositions(round);
                ring.Line.startWidth = ring.Line.endWidth = Wide(ring.At, eye) * 2.4f * (1f - t) * Mathf.Clamp01(.4f + ring.Strength);
                ring.Line.startColor = ring.Line.endColor = Paint(new Color(.62f, .78f, .84f), 1f - .6f * Atmosphere.Night);
                ring.Line.enabled = true;
            }
        }

        /// <summary>A small wooden float: cream below, rust red above, a thin tip.</summary>
        private static Mesh Bobber()
        {
            const int sides = 10;
            Color cream = new Color(.93f, .87f, .72f), red = new Color(.78f, .22f, .12f), wood = new Color(.95f, .72f, .38f);
            (float y, float r, Color colour)[] rows =
            {
                (-.045f, .001f, cream), (-.034f, .020f, cream), (-.012f, .033f, cream), (.006f, .035f, cream),
                (.006f, .035f, red), (.026f, .029f, red), (.044f, .014f, red), (.052f, .005f, red), (.052f, .005f, wood), (Tall, .004f, wood), (Tall + .002f, .0005f, wood)
            };
            var points = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            foreach ((float y, float r, Color colour) in rows)
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    points.Add(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r));
                    colours.Add(Paint(colour, 1f));
                }
            for (int row = 0; row < rows.Length - 1; row++)
                for (int i = 0; i < sides; i++)
                {
                    int a = row * sides + i, b = row * sides + (i + 1) % sides;
                    triangles.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            var made = new Mesh { name = "Float" };
            made.SetVertices(points);
            made.SetColors(colours);
            made.SetTriangles(triangles, 0);
            made.RecalculateNormals();
            made.RecalculateBounds();
            return made;
        }

        public void End() => Object.Destroy(mesh);
    }
}
