using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Many painted cards in one mesh. The mesh stores the foot of each card; the shader pushes the
    /// corners out, so one material draws a whole forest.
    /// </summary>
    public sealed class CardMesh
    {
        private readonly List<Vector3> feet = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Color32> bytes = new List<Color32>();
        // A tinted card may be brighter than 1, which a colour of bytes cannot say.
        private bool bright;
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Vector2> offsets = new List<Vector2>();
        private readonly List<Vector4> data = new List<Vector4>();
        private readonly List<int> indices = new List<int>();
        private Bounds bounds;

        public int Vertices => feet.Count;

        public void Clear()
        {
            feet.Clear();
            colors.Clear();
            bright = false;
            uvs.Clear();
            offsets.Clear();
            data.Clear();
            indices.Clear();
        }

        /// <summary>A standing tree. <paramref name="birth"/> is when it starts to grow in.</summary>
        public void Tree(in Plant p, float birth) =>
            Quad(p, p.Width, 0f, p.Height, false, new Vector4(p.Look % Textures.TreeLooks, p.Yaw, birth, 0), OfTree(p));

        /// <summary>Three tiers of boughs, seen only from above.</summary>
        public void TreeTop(in Plant p, float birth)
        {
            var d = new Vector4(p.Look % Textures.TreeLooks, p.Yaw, birth, 0);
            Ring(p, p.Height * .40f, p.Width * .48f, d);
            Ring(p, p.Height * .62f, p.Width * .35f, d);
            Ring(p, p.Height * .83f, p.Width * .20f, d);
        }

        public void Plant(in Plant p, float birth)
        {
            bool mirrored = (p.Id & 1) == 1;
            Quad(p, p.Width, 0f, p.Height, mirrored,
                new Vector4(Textures.Slot(p.Kind, p.Look), p.Yaw, birth, p.Kind == PlantKind.Grass ? 0 : 1), Of(p));
        }

        private void Quad(in Plant p, float width, float low, float high, bool mirrored, Vector4 info, Color color)
        {
            var foot = new Vector3(p.X, p.Y, p.Z);
            float half = width * .5f, u = mirrored ? 1 : 0;
            Vertex(foot, color, new Vector2(u, 0), new Vector2(-half, low), info);
            Vertex(foot, color, new Vector2(u, 1), new Vector2(-half, high), info);
            Vertex(foot, color, new Vector2(1 - u, 1), new Vector2(half, high), info);
            Vertex(foot, color, new Vector2(1 - u, 0), new Vector2(half, low), info);
            Close(foot, Mathf.Max(width, high));
        }

        private void Ring(in Plant p, float up, float half, Vector4 info)
        {
            var centre = new Vector3(p.X, p.Y + up, p.Z);
            Color color = OfTree(p);
            Vertex(centre, color, new Vector2(0, 0), new Vector2(-half, -half), info);
            Vertex(centre, color, new Vector2(0, 1), new Vector2(-half, half), info);
            Vertex(centre, color, new Vector2(1, 1), new Vector2(half, half), info);
            Vertex(centre, color, new Vector2(1, 0), new Vector2(half, -half), info);
            Vertex(centre, color, new Vector2(.5f, .5f), Vector2.zero, info);
            // A shallow cone: four triangles round a raised middle.
            int n = feet.Count - 5;
            for (int i = 0; i < 4; i++)
            {
                indices.Add(n + i);
                indices.Add(n + (i + 1) % 4);
                indices.Add(n + 4);
            }
            Grow(centre, half * 2, n);
        }

        // Cards without a tint keep the bytes they always had.
        private Color Of(in Plant p)
        {
            if (!p.Tinted) return (Color32)new Color(p.R, p.G, p.B);
            bright = true;
            return new Color(p.R, p.G, p.B);
        }

        // For the tree shader, alpha 0 says the tint is a strong one: its trees differ in light, not in hue.
        private Color OfTree(in Plant p)
        {
            Color color = Of(p);
            if (p.Tinted && color.maxColorComponent > 2f) color.a = 0f;
            return color;
        }

        private void Vertex(Vector3 foot, Color color, Vector2 uv, Vector2 offset, Vector4 info)
        {
            feet.Add(foot);
            colors.Add(color);
            uvs.Add(uv);
            offsets.Add(offset);
            data.Add(info);
        }

        private void Close(Vector3 at, float reach)
        {
            int n = feet.Count - 4;
            indices.Add(n);
            indices.Add(n + 1);
            indices.Add(n + 2);
            indices.Add(n);
            indices.Add(n + 2);
            indices.Add(n + 3);
            Grow(at, reach, n);
        }

        private void Grow(Vector3 at, float reach, int n)
        {
            var box = new Bounds(at, new Vector3(reach * 2, reach * 2, reach * 2));
            if (n == 0) bounds = box;
            else bounds.Encapsulate(box);
        }

        public void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(feet);
            if (bright) mesh.SetColors(colors);
            else
            {
                bytes.Clear();
                foreach (Color color in colors) bytes.Add(color);
                mesh.SetColors(bytes);
            }
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, offsets);
            mesh.SetUVs(2, data);
            mesh.SetTriangles(indices, 0, false);
            mesh.bounds = bounds;
        }
    }
}
