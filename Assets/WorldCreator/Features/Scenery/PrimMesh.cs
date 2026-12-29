using System.Collections.Generic;
using UnityEngine;
using WorldCreator.Town;

namespace WorldCreator.Scenery
{
    /// <summary>Collects primitives into one flat-shaded mesh, the way the town shader wants it.</summary>
    public sealed class PrimMesh
    {
        /// <summary>For things that are simply there, with no growing in.</summary>
        private static readonly Vector4 Grown = new Vector4(0, 0, 0, -10f);

        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector4> grow = new List<Vector4>();
        private readonly List<int> indices = new List<int>();

        /// <summary>A finished mesh from a few primitives.</summary>
        public static Mesh Make(params Prim[] prims)
        {
            var builder = new PrimMesh();
            foreach (Prim p in prims) builder.Add(p, Grown);
            var mesh = new Mesh();
            builder.Apply(mesh);
            return mesh;
        }

        /// <summary>The material every solid thing shares.</summary>
        public static Material NewMaterial() => new Material(Resources.Load<Shader>("Town"));

        public void Clear()
        {
            positions.Clear();
            normals.Clear();
            colors.Clear();
            grow.Clear();
            indices.Clear();
        }

        public void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, grow);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        public void Add(in Prim p, Vector4 growth)
        {
            Vector3[] shape = PrimitiveShapes.Get(p.Shape);
            Color color = new Color32((byte)(p.Color >> 16), (byte)(p.Color >> 8), (byte)p.Color, 255);
            color = color.linear;
            color.a = p.Glow ? 1f : 0f;
            float cos = Mathf.Cos(p.Ry), sin = Mathf.Sin(p.Ry);
            var centre = new Vector3(p.X, p.Y, p.Z);
            for (int i = 0; i < shape.Length; i += 3)
            {
                Vector3 a = Place(shape[i], p, cos, sin) + centre;
                Vector3 b = Place(shape[i + 1], p, cos, sin) + centre;
                Vector3 c = Place(shape[i + 2], p, cos, sin) + centre;
                Vector3 n = Vector3.Cross(b - a, c - a).normalized; // flat shading: a carved look
                Vertex(a, n, color, growth);
                Vertex(b, n, color, growth);
                Vertex(c, n, color, growth);
            }
        }

        private static Vector3 Place(Vector3 v, in Prim p, float cos, float sin)
        {
            float x = v.x * p.Sx, z = v.z * p.Sz;
            return new Vector3(x * cos + z * sin, v.y * p.Sy, -x * sin + z * cos);
        }

        private void Vertex(Vector3 position, Vector3 normal, Color color, Vector4 growth)
        {
            indices.Add(positions.Count);
            positions.Add(position);
            normals.Add(normal);
            colors.Add(color);
            grow.Add(growth);
        }
    }
}
