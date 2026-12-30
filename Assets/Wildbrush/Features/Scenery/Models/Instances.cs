using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Many copies of models, kept by square cells of the land and drawn instanced, with no game object for
    /// any of them. A cell out of view or too far is skipped whole; each copy left takes the level of detail
    /// its distance asks for. A large world fills and empties cells as the walker moves.
    /// </summary>
    public sealed class Instances
    {
        public const float CellSize = 16f;
        private const int Batch = 500; // well under what one instanced call takes with two matrices each

        private struct One
        {
            public Matrix4x4 Place;
            public Vector3 At;
            public float Scale;
        }

        private sealed class Kind
        {
            public Model Model;
            public float Reach;
            public readonly List<One> Ones = new List<One>();
        }

        private sealed class Cell
        {
            public Bounds Bounds;
            public float Reach;
            public bool Filled;
            public readonly Dictionary<Model, Kind> Kinds = new Dictionary<Model, Kind>();
        }

        private readonly Dictionary<Vector2Int, Cell> cells = new Dictionary<Vector2Int, Cell>();
        private readonly Plane[] planes = new Plane[6];
        private List<Matrix4x4>[] levels = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        private readonly Matrix4x4[] batch = new Matrix4x4[Batch];

        public int Count { get; private set; }
        /// <summary>Copies drawn by the last <see cref="Draw"/>.</summary>
        public int Drawn { get; private set; }

        public static Vector2Int CellOf(float x, float z) => new Vector2Int(Mathf.FloorToInt(x / CellSize), Mathf.FloorToInt(z / CellSize));

        /// <summary>
        /// Which level of detail something this big takes at this distance, of as many as it has. The finest
        /// near by, one coarser for every time the distance grows about two and a half times.
        /// </summary>
        public static int Level(float distance, float size, int levels)
        {
            float near = 9f + size * 2.5f;
            int level = distance < near ? 0 : distance < near * 2.3f ? 1 : distance < near * 5f ? 2 : 3;
            return Mathf.Clamp(level, 0, Mathf.Max(0, levels - 1));
        }

        /// <summary>One more copy. <paramref name="reach"/>: beyond this far it is not drawn.</summary>
        public void Add(Model model, Vector3 at, float yaw, float scale, float reach = 400f)
        {
            if (model == null) return;
            Vector2Int key = CellOf(at.x, at.z);
            if (!cells.TryGetValue(key, out Cell cell)) cells[key] = cell = new Cell();
            if (!cell.Kinds.TryGetValue(model, out Kind kind)) cell.Kinds[model] = kind = new Kind { Model = model };
            kind.Reach = Mathf.Max(kind.Reach, reach);
            cell.Reach = Mathf.Max(cell.Reach, reach);
            kind.Ones.Add(new One { Place = Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), Vector3.one * scale), At = at, Scale = scale });
            var box = new Bounds(at + model.Bounds.center * scale, model.Bounds.size * scale * 1.5f);
            if (cell.Filled) cell.Bounds.Encapsulate(box);
            else cell.Bounds = box;
            cell.Filled = true;
            Count++;
        }

        /// <summary>Forget a whole cell (it has gone out of the walker's reach).</summary>
        public void Remove(Vector2Int key)
        {
            if (!cells.TryGetValue(key, out Cell cell)) return;
            foreach (Kind kind in cell.Kinds.Values) Count -= kind.Ones.Count;
            cells.Remove(key);
        }

        public void Draw(Camera camera)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            Vector3 eye = camera.transform.position;
            // A narrow view makes things large: they keep their detail further off.
            float zoom = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f) / Mathf.Tan(Mathf.PI / 6f);
            Drawn = 0;
            foreach (Cell cell in cells.Values)
            {
                if (cell.Bounds.SqrDistance(eye) > cell.Reach * cell.Reach || !GeometryUtility.TestPlanesAABB(planes, cell.Bounds)) continue;
                foreach (Kind kind in cell.Kinds.Values)
                {
                    int count = Mathf.Min(levels.Length, kind.Model.Lods.Count);
                    foreach (One one in kind.Ones)
                    {
                        float far = Vector3.Distance(eye, one.At);
                        if (far > kind.Reach) continue;
                        levels[Level(far * zoom, kind.Model.Bounds.size.y * one.Scale, count)].Add(one.Place);
                    }
                    for (int level = 0; level < count; level++)
                    {
                        if (levels[level].Count == 0) continue;
                        Drawn += levels[level].Count;
                        Send(kind.Model.Lods[level], levels[level], cell.Bounds, camera);
                        levels[level].Clear();
                    }
                }
            }
        }

        private void Send(List<ModelPart> parts, List<Matrix4x4> places, Bounds bounds, Camera camera)
        {
            foreach (ModelPart part in parts)
                for (int sub = 0; sub < part.Mesh.subMeshCount; sub++)
                {
                    var how = new RenderParams(part.Materials[Mathf.Min(sub, part.Materials.Length - 1)])
                    {
                        camera = camera,
                        worldBounds = bounds,
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = false,
                        lightProbeUsage = LightProbeUsage.Off
                    };
                    for (int from = 0; from < places.Count; from += Batch)
                    {
                        int n = Mathf.Min(Batch, places.Count - from);
                        for (int i = 0; i < n; i++) batch[i] = places[from + i] * part.Local;
                        Graphics.RenderMeshInstanced(how, part.Mesh, sub, batch, n);
                    }
                }
        }
    }
}
