// after Shadeland (MIT), src/props/beach.js: the shapes of the finds (scallop, whelk, starfish, pebble, driftwood,
// seaweed), made as solid painted meshes in our colours. Three shapes a kind, at most about 400 triangles each.
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>The beach finds in code. Each shape is a grid of points whose normals come from their neighbours, so nothing shows facets.</summary>
    public static class BeachModels
    {
        /// <summary>The palette of the scene: cream, rose, grey violet, and the one orange starfish.</summary>
        public static readonly Color Cream = new Color(.94f, .89f, .80f, 1f);
        public static readonly Color Rose = new Color(.85f, .62f, .64f, 1f);
        public static readonly Color GreyViolet = new Color(.56f, .53f, .63f, 1f);
        public static readonly Color Orange = new Color(.92f, .52f, .22f, 1f);

        /// <summary>Wood is drawn with the wood picture, which the shader brightens by 1.75.</summary>
        public const float WoodBrightness = 1.75f;

        /// <summary>Where and how a shape stands: its point, turn (degrees) and size in metres.</summary>
        private readonly struct Place
        {
            private readonly Vector3 at;
            private readonly Quaternion turn;
            private readonly float size;

            public Place(Vector3 at, float turnDegrees, float size)
            {
                this.at = at;
                turn = Quaternion.Euler(0, turnDegrees, 0);
                this.size = size;
            }

            public Vector3 At => at;
            public float Size => size;
            public float TurnRadians => turn.eulerAngles.y * Mathf.Deg2Rad;
            public Vector3 Point(Vector3 local) => at + turn * (local * size);
            public Vector3 Dir(Vector3 n) => turn * n;
        }

        /// <summary>The colour a find is painted: its kind's colour, moved a little by its tint.</summary>
        public static Color Colour(FindKind kind, int variant, float tint)
        {
            switch (kind)
            {
                case FindKind.Shell: return Color.Lerp(Cream, Rose, variant == 1 ? .55f : .12f + .2f * tint);
                case FindKind.Snail: return Color.Lerp(Cream, GreyViolet, .15f + .25f * tint);
                case FindKind.Starfish: return Color.Lerp(Orange, Cream, .08f * tint);
                case FindKind.Pebble: return Color.Lerp(GreyViolet, Cream, variant == 1 ? .15f : .5f + .3f * tint);
                case FindKind.Driftwood: return Color.Lerp(GreyViolet, Cream, .35f + .2f * tint) / WoodBrightness;
                default: return Color.Lerp(GreyViolet, Rose, .15f + .25f * tint);
            }
        }

        /// <summary>
        /// Adds one find to <paramref name="m"/>. <paramref name="at"/> is its point on the ground, <paramref name="turn"/>
        /// the way it lies in degrees, <paramref name="size"/> metres (driftwood: its length).
        /// </summary>
        public static void Add(SolidMesh m, FindKind kind, int variant, Vector3 at, float turn, float size, float tint)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            Color color = Colour(kind, variant, tint);
            switch (kind)
            {
                case FindKind.Shell: Scallop(m, new Place(at, turn, size), variant, color); break;
                case FindKind.Snail: Spire(m, new Place(at, turn, size), variant, color); break;
                case FindKind.Starfish: Starfish(m, new Place(at, turn, size), variant, color); break;
                case FindKind.Pebble: Pebble(m, new Place(at, turn, size), variant, color); break;
                case FindKind.Driftwood: Driftwood(m, new Place(at, turn, 1f), variant, size, color); break;
                default: Weed(m, new Place(at, turn, size), variant, color); break;
            }
        }

        /// <summary>A grid of points as a painted sheet; the normal of each point comes from its neighbours.</summary>
        private static void Sheet(SolidMesh m, Place place, Vector3[,] p, Color color, bool inward = false)
        {
            int w = p.GetLength(0), h = p.GetLength(1), start = m.Vertices;
            for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
            {
                Vector3 du = p[Mathf.Min(i + 1, w - 1), j] - p[Mathf.Max(i - 1, 0), j];
                Vector3 dv = p[i, Mathf.Min(j + 1, h - 1)] - p[i, Mathf.Max(j - 1, 0)];
                Vector3 n = Vector3.Cross(du, dv);
                n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                if (inward) n = -n;
                m.Add(place.Point(p[i, j]), place.Dir(n), color, new Vector2(i / (float)(w - 1), j / (float)(h - 1)));
            }
            for (int i = 0; i < w - 1; i++)
            for (int j = 0; j < h - 1; j++)
            {
                int a = start + i * h + j, b = a + h;
                if (inward)
                {
                    m.Triangle(a, a + 1, b);
                    m.Triangle(a + 1, b + 1, b);
                }
                else
                {
                    m.Triangle(a, b, a + 1);
                    m.Triangle(a + 1, b, b + 1);
                }
            }
        }

        /// <summary>A scallop: a fan hinged at the origin, its ribs running out from the hinge, domed.</summary>
        private static void Scallop(SolidMesh m, Place place, int variant, Color color)
        {
            const int fan = 20, rings = 8;
            int ribs = 9 + variant * 2;
            var p = new Vector3[fan + 1, rings + 1];
            for (int i = 0; i <= fan; i++)
            {
                float a = Mathf.Lerp(-1.1f, 1.1f, i / (float)fan);
                float edge = .92f + .06f * Mathf.Cos(a * 3f + variant);
                for (int j = 0; j <= rings; j++)
                {
                    float t = j / (float)rings, r = t * edge;
                    float dome = .22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * .92f + .04f)) * (1f - .25f * Mathf.Abs(a) / 1.1f);
                    float rib = .03f * Mathf.Cos(a * ribs) * Mathf.Sin(Mathf.PI * t);
                    p[i, j] = new Vector3(r * Mathf.Cos(a), dome + rib, r * Mathf.Sin(a));
                }
            }
            Sheet(m, place, p, color);
        }

        /// <summary>A whelk or snail: a turned spire, wider low down, its outside facing out.</summary>
        private static void Spire(SolidMesh m, Place place, int variant, Color color)
        {
            const int around = 10, turns = 16;
            float roundness = variant == 1 ? .85f : .75f;
            var p = new Vector3[around + 1, turns + 1];
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2f;
                for (int j = 0; j <= turns; j++)
                {
                    float t = j / (float)turns;
                    float r = .26f * Mathf.Pow(1f - t, roundness) * (.55f + .45f * Mathf.Sin(Mathf.PI * (.15f + .8f * t))) + .03f;
                    p[i, j] = new Vector3(r * Mathf.Cos(a), .5f * t, r * Mathf.Sin(a));
                }
            }
            Sheet(m, place, p, color, inward: true);
        }

        /// <summary>A starfish: five arms, domed a little, the orange of the scene.</summary>
        private static void Starfish(SolidMesh m, Place place, int variant, Color color)
        {
            const int around = 40, rings = 5;
            float sharp = 1.4f + .2f * variant;
            var p = new Vector3[around + 1, rings + 1];
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2f;
                float arm = Mathf.Abs(Mathf.Cos(2.5f * a));
                float reach = .36f + .64f * Mathf.Pow(arm, sharp);
                for (int j = 0; j <= rings; j++)
                {
                    float s = j / (float)rings, r = s * reach;
                    p[i, j] = new Vector3(r * Mathf.Cos(a), .07f * (1f - s * s), r * Mathf.Sin(a));
                }
            }
            Sheet(m, place, p, color);
        }

        /// <summary>A pebble: a rounded stone half buried, the boulder shape of the scene.</summary>
        private static void Pebble(SolidMesh m, Place place, int variant, Color color)
        {
            float radius = place.Size * .5f;
            Vector3 at = place.At;
            m.Boulder(new Rock
            {
                X = at.x, Y = at.y + radius * .25f, Z = at.z,
                Sx = radius, Sy = radius * .6f, Sz = radius,
                R = color.r, G = color.g, B = color.b, Turn = place.TurnRadians + variant
            }, variant == 2 ? 2 : 1);
        }

        /// <summary>A stick of driftwood along x in metres: a log, a bend or a fork, with stubs. Built in metres, not scaled.</summary>
        private static void Driftwood(SolidMesh m, Place place, int variant, float length, Color color)
        {
            float half = length * .5f, r = .045f;
            var from = new Vector3(-half, 0f, 0f);
            var to = new Vector3(half, 0f, 0f);
            if (variant == 2)
            {
                var bend = new Vector3(0f, .08f, 0f);
                Tube(m, place, from, bend, r, r * .9f, color);
                Tube(m, place, bend, to, r * .9f, r * .7f, color);
            }
            else Tube(m, place, from, to, r, r * .8f, color);
            Tube(m, place, new Vector3(-.2f * length, 0f, 0f), new Vector3(-.2f * length + .12f, .1f, .06f), r * .5f, r * .15f, color);
            if (variant == 1)
                Tube(m, place, new Vector3(.25f * length, 0f, 0f), new Vector3(.25f * length - .1f, .1f, -.07f), r * .45f, r * .15f, color);
        }

        /// <summary>A round limb from one point to another, its radius changing along it.</summary>
        private static void Tube(SolidMesh m, Place place, Vector3 from, Vector3 to, float r0, float r1, Color color)
        {
            const int sides = 7, rings = 6;
            Vector3 dir = (to - from).normalized;
            Vector3 u = Vector3.Cross(dir, Vector3.up);
            if (u.sqrMagnitude < 1e-6f) u = Vector3.Cross(dir, Vector3.forward);
            u.Normalize();
            Vector3 v = Vector3.Cross(dir, u);
            var p = new Vector3[sides + 1, rings + 1];
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                for (int j = 0; j <= rings; j++)
                {
                    float t = j / (float)rings;
                    float radius = Mathf.Lerp(r0, r1, t) * (1f + .1f * Mathf.Sin(t * 7f + r0 * 100f));
                    p[i, j] = Vector3.Lerp(from, to, t) + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius;
                }
            }
            Sheet(m, place, p, color);
        }

        /// <summary>A few blades of seaweed lying on the sand, each a thin ribbon curling up at its end.</summary>
        private static void Weed(SolidMesh m, Place place, int variant, Color color)
        {
            int blades = 3 + variant;
            for (int b = 0; b < blades; b++)
            {
                float ang = b * 2.4f + variant;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var across = Vector3.Cross(dir, Vector3.up);
                float len = .6f + .25f * (b % 3);
                var p = new Vector3[2, 7];
                for (int i = 0; i < 2; i++)
                for (int j = 0; j < 7; j++)
                {
                    float u = j / 6f, width = (i - .5f) * .1f * (1f - .5f * u);
                    p[i, j] = dir * (u * len) + across * width + Vector3.up * (.03f + .15f * u * u);
                }
                Sheet(m, place, p, color);
            }
        }
    }
}
