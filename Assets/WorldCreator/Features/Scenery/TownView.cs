using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using WorldCreator.Core;
using WorldCreator.Town;

namespace WorldCreator.Scenery
{
    /// <summary>
    /// Draws the town as one mesh per spatial chunk, so hundreds of houses cost a few dozen draw
    /// calls, and only chunks that changed are built again.
    /// </summary>
    public sealed class TownView
    {
        private static readonly int TownTime = Shader.PropertyToID("_TownTime");

        private readonly TownLayout layout = new TownLayout();
        private readonly Dictionary<(int, int, int), MeshFilter> chunks = new Dictionary<(int, int, int), MeshFilter>();
        private readonly Transform root;
        private readonly Material material;

        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector4> grow = new List<Vector4>();
        private readonly List<int> indices = new List<int>();

        public TownView()
        {
            root = new GameObject("Town").transform;
            root.position = new Vector3(Config.OriginX, Config.OriginY, Config.OriginZ);
            material = new Material(Resources.Load<Shader>("Town"));
        }

        /// <summary>The chunk meshes, for colliders.</summary>
        public IEnumerable<MeshFilter> Chunks => chunks.Values;

        public void Show(IReadOnlyList<Part> parts)
        {
            foreach (var dirty in layout.Update(parts, Time.time))
            {
                if (dirty.Value.Count == 0)
                {
                    if (chunks.TryGetValue(dirty.Key, out MeshFilter old))
                    {
                        Object.Destroy(old.sharedMesh);
                        Object.Destroy(old.gameObject);
                        chunks.Remove(dirty.Key);
                    }
                    continue;
                }
                Build(Chunk(dirty.Key).sharedMesh, dirty.Value);
            }
        }

        /// <summary>Call every frame: drives the growing animation.</summary>
        public void Tick() => Shader.SetGlobalFloat(TownTime, Time.time);

        private MeshFilter Chunk((int, int, int) key)
        {
            if (chunks.TryGetValue(key, out MeshFilter filter)) return filter;
            var go = new GameObject($"Chunk {key}");
            go.transform.SetParent(root, false);
            filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            chunks[key] = filter;
            return filter;
        }

        private void Build(Mesh mesh, List<GrowingPart> parts)
        {
            positions.Clear();
            normals.Clear();
            colors.Clear();
            grow.Clear();
            indices.Clear();
            foreach (GrowingPart g in parts)
            {
                Vector3 pivot = Pivot(g.Part);
                var growth = new Vector4(pivot.x, pivot.y, pivot.z, g.Birth);
                foreach (Prim p in g.Part.Prims) Append(p, growth);
            }
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, grow);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>Houses rise from their floor, rocks hang down from their top.</summary>
        private static Vector3 Pivot(Part part)
        {
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            foreach (Prim p in part.Prims)
            {
                minX = Mathf.Min(minX, p.X);
                maxX = Mathf.Max(maxX, p.X);
                minZ = Mathf.Min(minZ, p.Z);
                maxZ = Mathf.Max(maxZ, p.Z);
                minY = Mathf.Min(minY, p.Y - p.Sy / 2);
                maxY = Mathf.Max(maxY, p.Y + p.Sy / 2);
            }
            return new Vector3((minX + maxX) / 2, part.Kind == PartKind.Rock ? maxY : minY, (minZ + maxZ) / 2);
        }

        private void Append(in Prim p, Vector4 growth)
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
