using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The notch in a trunk: a wedge of light wood lying on the bark, on the side the axe came from, wider and
    /// higher as it goes in. One small mesh for each of a few depths, made when first seen.
    /// </summary>
    internal sealed class DeadCut
    {
        /// <summary>How high the axe meets the trunk, and how far one sees it.</summary>
        private const float Height = 1.05f, Seen = 40f;
        private const int Depths = 12, Across = 8, Sides = 24;

        /// <summary>
        /// How far the bark of PineBroken reaches out round that height, every 15 degrees of the model, ridges
        /// included. The game cannot read the mesh itself, so this is measured from the FBX; one thickness for
        /// all sides had the notch lie hidden under the ridges.
        /// </summary>
        private static readonly float[] Bark =
        {
            .62f, .62f, .61f, .70f, .76f, .76f, .64f, .73f, .73f, .72f, .67f, .67f,
            .67f, .67f, .60f, .65f, .72f, .72f, .62f, .64f, .65f, .62f, .58f, .60f
        };

        private readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();

        public void Draw(Lying tree, float depth, float way, Vector3 eye)
        {
            int step = Mathf.Clamp(Mathf.CeilToInt(depth * Depths), 0, Depths);
            if (step == 0 || (tree.At - eye).sqrMagnitude > Seen * Seen) return;
            // Which side of the model it is on: the bark is another there.
            int side = Mathf.RoundToInt(Mathf.Repeat(way - tree.Yaw, 360f) / (360f / Sides)) % Sides;
            if (!meshes.TryGetValue(side * (Depths + 1) + step, out Mesh mesh))
                meshes[side * (Depths + 1) + step] = mesh = Make(step / (float)Depths, side * 360f / Sides);
            var place = Matrix4x4.TRS(tree.At + Vector3.up * (Height * tree.Scale), Quaternion.Euler(0f, way, 0f), Vector3.one * tree.Scale);
            Graphics.RenderMesh(new RenderParams(Models.Material("Solid")), mesh, 0, place);
        }

        private static float BarkAt(float degrees)
        {
            float at = Mathf.Repeat(degrees, 360f) / (360f / Sides);
            int from = (int)at % Sides;
            return Mathf.Lerp(Bark[from], Bark[(from + 1) % Sides], at - (int)at);
        }

        private static Mesh Make(float depth, float side)
        {
            float half = .05f + .15f * depth, wide = (30f + 55f * depth) * Mathf.Deg2Rad;
            // Lips at the bark's ridges, the back of the wedge as deep as it goes without hiding in the trunk.
            float lip = .02f + .04f * depth, back = .005f;
            Color light = Colour(.86f, .66f, .42f), shade = Colour(.62f, .43f, .25f);
            var points = new Vector3[Across * 12];
            var colours = new Color[points.Length];
            var indices = new int[points.Length];
            int n = 0;
            for (int i = 0; i < Across; i++)
            {
                float a = -wide + 2f * wide * i / Across, b = -wide + 2f * wide * (i + 1) / Across;
                float ha = half * Open(a / wide), hb = half * Open(b / wide);
                float ra = BarkAt(side + a * Mathf.Rad2Deg), rb = BarkAt(side + b * Mathf.Rad2Deg);
                Vector3 ma = Round(a, ra + back, 0f), mb = Round(b, rb + back, 0f);
                // The floor of the cut, seen from above, and its roof.
                Quad(Round(a, ra + lip, -ha), ma, mb, Round(b, rb + lip, -hb), light);
                Quad(ma, Round(a, ra + lip, ha), Round(b, rb + lip, hb), mb, shade);
            }

            var mesh = new Mesh { name = "Cut", vertices = points, colors = colours, uv = new Vector2[points.Length], triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Color colour)
            {
                // Clockwise as seen from outside, which is the face Unity shows.
                Corner(p, colour);
                Corner(r, colour);
                Corner(q, colour);
                Corner(p, colour);
                Corner(s, colour);
                Corner(r, colour);
            }

            void Corner(Vector3 p, Color colour)
            {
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
