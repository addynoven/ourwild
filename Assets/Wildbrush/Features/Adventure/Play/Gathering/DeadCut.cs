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
        /// <summary>The trunk of the dead pine where the axe meets it, and how high that is.</summary>
        private const float Radius = .55f, Height = 1.05f, Seen = 40f;
        private const int Depths = 12, Across = 8;

        private readonly Mesh[] meshes = new Mesh[Depths + 1];

        public void Draw(Lying tree, float depth, float way, Vector3 eye)
        {
            int step = Mathf.Clamp(Mathf.CeilToInt(depth * Depths), 0, Depths);
            if (step == 0 || (tree.At - eye).sqrMagnitude > Seen * Seen) return;
            Mesh mesh = meshes[step] ??= Make(step / (float)Depths);
            var place = Matrix4x4.TRS(tree.At + Vector3.up * (Height * tree.Scale), Quaternion.Euler(0f, way, 0f), Vector3.one * tree.Scale);
            Graphics.RenderMesh(new RenderParams(Models.Material("Solid")), mesh, 0, place);
        }

        private static Mesh Make(float depth)
        {
            float half = .05f + .15f * depth, wide = (30f + 55f * depth) * Mathf.Deg2Rad;
            // Lips at the bark's ridges, the back of the wedge as deep as it goes without hiding in the trunk.
            float lip = Radius + .02f + .05f * depth, back = Radius + .01f;
            Color light = Colour(.86f, .66f, .42f), shade = Colour(.62f, .43f, .25f);
            var points = new Vector3[Across * 12];
            var colours = new Color[points.Length];
            var indices = new int[points.Length];
            int n = 0;
            for (int i = 0; i < Across; i++)
            {
                float a = -wide + 2f * wide * i / Across, b = -wide + 2f * wide * (i + 1) / Across;
                float ha = half * Open(a / wide), hb = half * Open(b / wide);
                Vector3 ma = Round(a, back, 0f), mb = Round(b, back, 0f);
                // The floor of the cut, seen from above, and its roof.
                Quad(Round(a, lip, -ha), ma, mb, Round(b, lip, -hb), light);
                Quad(ma, Round(a, lip, ha), Round(b, lip, hb), mb, shade);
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
            foreach (Mesh mesh in meshes)
                if (mesh != null) Object.Destroy(mesh);
        }
    }
}
