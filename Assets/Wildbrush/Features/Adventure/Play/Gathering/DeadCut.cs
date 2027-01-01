using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The notch in a trunk: a wedge of light wood lying on the bark, on the side the axe came from, wider and
    /// higher as it goes in. One small mesh for each of a few depths, made when first seen.
    /// </summary>
    internal sealed class DeadCut
    {
        /// <summary>How far one sees it.</summary>
        private const float Seen = 40f;
        private const int Depths = 12, Across = 18, Sides = 72;

        /// <summary>
        /// How far the bark of PineBroken reaches out round that height, every 5 degrees of the model, ridges
        /// included. The game cannot read the mesh itself, so this is measured from the FBX; one thickness for
        /// all sides had the notch lie hidden under the ridges.
        /// </summary>
        private static readonly float[] Bark =
        {
            .59f, .60f, .61f, .62f, .60f, .59f, .59f, .59f, .61f, .64f, .67f, .71f, .74f, .74f, .68f, .64f, .63f, .64f,
            .61f, .61f, .63f, .66f, .70f, .69f, .73f, .70f, .64f, .63f, .62f, .62f, .62f, .62f, .62f, .62f, .63f, .60f,
            .57f, .66f, .66f, .62f, .60f, .57f, .54f, .54f, .56f, .58f, .61f, .66f, .68f, .70f, .66f, .61f, .59f, .58f,
            .56f, .56f, .58f, .59f, .61f, .63f, .64f, .64f, .61f, .59f, .58f, .58f, .57f, .57f, .58f, .58f, .59f, .59f
        };

        /// <summary>The same for each living tree, by its standing name: 72 each, at the height its felled model
        /// is cut (1 m, PineYoungB .5 m). tools/models/trees/build.py prints them.</summary>
        internal static readonly Dictionary<string, float[]> Barks = new Dictionary<string, float[]>
        {
            ["PineTallA"] = new[]
            {
                .72f, .70f, .69f, .68f, .65f, .64f, .62f, .62f, .62f, .62f, .64f, .65f, .67f, .68f, .65f, .63f, .62f, .61f,
                .60f, .60f, .59f, .59f, .64f, .68f, .74f, .81f, .75f, .70f, .66f, .63f, .61f, .60f, .59f, .58f, .58f, .58f,
                .59f, .60f, .62f, .62f, .61f, .59f, .58f, .58f, .58f, .58f, .59f, .60f, .61f, .63f, .63f, .61f, .63f, .65f,
                .69f, .68f, .65f, .63f, .61f, .60f, .60f, .59f, .59f, .59f, .60f, .62f, .64f, .67f, .73f, .83f, .80f, .72f
            },
            ["PineTallB"] = new[]
            {
                .56f, .54f, .55f, .57f, .55f, .54f, .53f, .53f, .57f, .62f, .67f, .62f, .56f, .56f, .55f, .54f, .54f, .54f,
                .54f, .53f, .53f, .54f, .55f, .55f, .53f, .52f, .52f, .52f, .51f, .52f, .52f, .53f, .54f, .54f, .53f, .53f,
                .53f, .55f, .58f, .55f, .52f, .50f, .49f, .48f, .47f, .46f, .47f, .48f, .48f, .47f, .47f, .48f, .49f, .50f,
                .52f, .52f, .50f, .49f, .49f, .48f, .49f, .51f, .54f, .52f, .50f, .50f, .54f, .58f, .64f, .63f, .60f, .58f
            },
            ["PineTallC"] = new[]
            {
                .55f, .55f, .56f, .59f, .62f, .67f, .61f, .61f, .59f, .57f, .55f, .54f, .53f, .53f, .52f, .52f, .52f, .53f,
                .54f, .53f, .53f, .53f, .54f, .55f, .54f, .53f, .52f, .52f, .52f, .52f, .52f, .53f, .54f, .55f, .57f, .56f,
                .55f, .54f, .54f, .55f, .54f, .54f, .54f, .55f, .56f, .57f, .59f, .62f, .66f, .69f, .67f, .64f, .61f, .59f,
                .59f, .60f, .59f, .57f, .59f, .60f, .62f, .65f, .66f, .65f, .67f, .64f, .61f, .59f, .58f, .57f, .56f, .55f
            },
            ["PineThin"] = new[]
            {
                .31f, .31f, .32f, .31f, .31f, .30f, .30f, .30f, .31f, .30f, .30f, .30f, .30f, .31f, .31f, .31f, .31f, .32f,
                .32f, .33f, .32f, .32f, .32f, .33f, .33f, .33f, .34f, .35f, .36f, .37f, .36f, .35f, .34f, .35f, .36f, .37f,
                .36f, .35f, .35f, .36f, .36f, .36f, .36f, .37f, .37f, .36f, .35f, .35f, .35f, .35f, .36f, .36f, .37f, .37f,
                .36f, .34f, .34f, .34f, .35f, .34f, .36f, .36f, .35f, .35f, .36f, .34f, .33f, .32f, .32f, .31f, .31f, .31f
            },
            ["PineYoungA"] = new[]
            {
                .07f, .07f, .07f, .07f, .07f, .07f, .07f, .08f, .08f, .08f, .08f, .08f, .08f, .08f, .08f, .08f, .09f, .09f,
                .09f, .09f, .09f, .09f, .09f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f,
                .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .09f, .09f, .09f, .09f, .09f, .09f, .09f,
                .08f, .08f, .08f, .08f, .08f, .08f, .08f, .08f, .08f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f
            },
            ["PineYoungB"] = new[]
            {
                .06f, .06f, .06f, .06f, .06f, .06f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f,
                .07f, .07f, .07f, .07f, .07f, .06f, .06f, .06f, .06f, .06f, .06f, .06f, .06f, .06f, .05f, .05f, .05f, .05f,
                .05f, .05f, .05f, .05f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f,
                .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .06f, .06f
            },
            ["Birch"] = new[]
            {
                .26f, .26f, .25f, .25f, .25f, .25f, .24f, .24f, .24f, .24f, .24f, .25f, .25f, .24f, .23f, .23f, .23f, .23f,
                .23f, .22f, .22f, .22f, .22f, .22f, .22f, .23f, .23f, .23f, .23f, .24f, .25f, .25f, .24f, .24f, .23f, .23f,
                .24f, .25f, .25f, .25f, .25f, .25f, .26f, .26f, .27f, .26f, .27f, .27f, .27f, .28f, .28f, .28f, .28f, .28f,
                .29f, .29f, .28f, .29f, .28f, .29f, .29f, .28f, .28f, .28f, .29f, .29f, .30f, .28f, .27f, .27f, .27f, .27f
            },
            ["Larch"] = new[]
            {
                .43f, .44f, .45f, .47f, .46f, .46f, .45f, .42f, .41f, .41f, .42f, .40f, .40f, .41f, .40f, .41f, .44f, .45f,
                .43f, .42f, .41f, .41f, .41f, .41f, .41f, .40f, .40f, .40f, .41f, .41f, .41f, .45f, .46f, .47f, .44f, .42f,
                .42f, .42f, .43f, .44f, .46f, .45f, .44f, .44f, .45f, .45f, .47f, .48f, .47f, .43f, .42f, .42f, .42f, .43f,
                .43f, .44f, .46f, .46f, .45f, .45f, .46f, .47f, .46f, .44f, .42f, .41f, .41f, .41f, .41f, .41f, .41f, .42f
            }
        };

        private static readonly Dictionary<string, float> thick = new Dictionary<string, float>();
        private readonly Dictionary<(string, int), Mesh> meshes = new Dictionary<(string, int), Mesh>();

        /// <summary>How high this tree is cut, at scale 1: the smallest one has no trunk left at a metre.</summary>
        public static float HeightOf(string name) => name == "PineYoungB" ? .5f : DeadTree.CutHeight;

        /// <summary>How thick it is there beside the dead pine, which stump, notch and fall were made for.</summary>
        public static float ThickOf(string name)
        {
            if (name == null || !Barks.TryGetValue(name, out float[] bark)) return 1f;
            if (!thick.TryGetValue(name, out float found)) thick[name] = found = Mean(bark) / Mean(Bark);
            return found;
        }

        private static float Mean(float[] all)
        {
            float sum = 0f;
            foreach (float one in all) sum += one;
            return sum / all.Length;
        }

        public void Draw(Lying tree, float depth, float way, Vector3 eye)
        {
            int step = Mathf.Clamp(Mathf.CeilToInt(depth * Depths), 0, Depths);
            if (step == 0 || !OnDemandRendering.willCurrentFrameRender || (tree.At - eye).sqrMagnitude > Seen * Seen) return;
            // Which side of the model it is on: the bark is another there.
            int side = Mathf.RoundToInt(Mathf.Repeat(way - tree.Yaw, 360f) / (360f / Sides)) % Sides;
            var key = (tree.Name ?? "", side * (Depths + 1) + step);
            if (!meshes.TryGetValue(key, out Mesh mesh))
                meshes[key] = mesh = Make(step / (float)Depths, side * 360f / Sides, DeadCutFine.Of(tree.Name) ?? (Barks.TryGetValue(key.Item1, out float[] its) ? its : Bark), ThickOf(tree.Name));
            var place = Matrix4x4.TRS(tree.At + Vector3.up * (tree.CutAt * tree.Scale), Quaternion.Euler(0f, way, 0f), Vector3.one * tree.Scale);
            Graphics.RenderMesh(new RenderParams(Models.Material("Solid")), mesh, 0, place);
        }

        private static float BarkAt(float[] bark, float degrees)
        {
            float at = Mathf.Repeat(degrees, 360f) / (360f / Sides);
            int from = (int)at % Sides;
            return Mathf.Lerp(bark[from], bark[(from + 1) % Sides], at - (int)at);
        }

        private static Mesh Make(float depth, float side, float[] bark, float thick)
        {
            // A thin trunk has a low notch that goes further round it.
            float small = Mathf.Lerp(.3f, 1f, thick), half = (.06f + .13f * depth) * small, wide = (12f + 22f * depth) * Mathf.Lerp(1.6f, 1f, thick) * Mathf.Deg2Rad;
            // Lips at the bark's ridges, the back of the wedge as deep as it goes without hiding in the trunk.
            float lip = (.012f + .014f * depth) * small, back = .004f;
            Color light = Colour(.86f, .66f, .42f), shade = Colour(.62f, .43f, .25f);
            var points = new Vector3[Across * 12];
            var normals = new Vector3[Across * 12];
            var colours = new Color[points.Length];
            var indices = new int[points.Length];
            int n = 0;
            for (int i = 0; i < Across; i++)
            {
                float a = -wide + 2f * wide * i / Across, b = -wide + 2f * wide * (i + 1) / Across;
                float ha = half * Open(a / wide), hb = half * Open(b / wide);
                float ra = BarkAt(bark, side + a * Mathf.Rad2Deg), rb = BarkAt(bark, side + b * Mathf.Rad2Deg);
                Vector3 ma = Round(a, ra + back, 0f), mb = Round(b, rb + back, 0f);
                // The floor of the cut, seen from above, and its roof.
                Quad(Round(a, ra + lip, -ha), ma, mb, Round(b, rb + lip, -hb), light, 1f);
                Quad(ma, Round(a, ra + lip, ha), Round(b, rb + lip, hb), mb, shade, -1f);
            }

            var mesh = new Mesh { name = "Cut", vertices = points, normals = normals, colors = colours, uv = new Vector2[points.Length], triangles = indices };
            mesh.RecalculateBounds();
            return mesh;

            void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Color colour, float up)
            {
                // Clockwise as seen from outside, which is the face Unity shows.
                Corner(p, colour, up);
                Corner(r, colour, up);
                Corner(q, colour, up);
                Corner(p, colour, up);
                Corner(s, colour, up);
                Corner(r, colour, up);
            }

            void Corner(Vector3 p, Color colour, float up)
            {
                // Lit as one smooth wedge: with the bark's own ridges in it, it came out striped.
                normals[n] = new Vector3(p.x, 0f, p.z).normalized * .7f + Vector3.up * (.7f * up);
                points[n] = p;
                colours[n] = colour;
                indices[n] = n;
                n++;
            }
        }

        private static float Open(float across) => Mathf.Max(0f, 1f - across * across);

        private static Vector3 Round(float angle, float radius, float up) => new Vector3(Mathf.Sin(angle) * radius, up, Mathf.Cos(angle) * radius);

        private static Color Colour(float r, float g, float b)
        {
            Color c = new Color(r, g, b).linear;
            c.a = 0f; // no wind
            return c;
        }

        public void Free()
        {
            foreach (Mesh mesh in meshes.Values)
                if (mesh != null) Object.Destroy(mesh);
        }
    }
}
