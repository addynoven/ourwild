using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// The tracks in snow and wet sand on screen: a small painted shape laid on the land for every print of
    /// the <see cref="Trail"/>. The idea of a stamp for each planted foot that fills in again is GroundsJS's.
    /// </summary>
    public sealed class Footprints
    {
        /// <summary>Half the width and length of a grown walker's print, a little larger than life so it reads.</summary>
        private const float HalfWide = .12f, HalfLong = .21f, Lift = .025f;

        private readonly Trail trail = new Trail();
        private readonly Mesh mesh = new Mesh { name = "Footprints" };
        private readonly Material material = new Material(Resources.Load<Shader>("SeasonPrints"));
        private readonly List<Vector3> corners = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Vector3> ages = new List<Vector3>();
        private readonly List<int> indices = new List<int>();
        private int drawn = -1;
        private WorldData seen;

        /// <summary>One walker's place this frame; <paramref name="size"/> below 1 for an animal.</summary>
        public void Step(WorldData world, object who, Vector3 at, float size = 1f)
        {
            if (seen != world) Clear(world);
            trail.Step(who, at.x, at.z, Trail.Under(world, at.x, at.y, at.z), Time.time, size);
        }

        public void Clear(WorldData world)
        {
            seen = world;
            trail.Clear();
        }

        /// <summary>Once a frame, after the steps.</summary>
        public void Draw()
        {
            if (seen == null || trail.Count == 0 || !OnDemandRendering.willCurrentFrameRender) return;
            if (drawn != trail.Changes)
            {
                long from = LandCost.Start();
                Build();
                LandCost.Stop("land: footprints", from);
            }
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }

        private void Build()
        {
            drawn = trail.Changes;
            corners.Clear();
            uvs.Clear();
            ages.Clear();
            indices.Clear();
            for (int i = 0; i < trail.Count; i++)
            {
                Print p = trail[i];
                var ahead = new Vector2(Mathf.Sin(p.Yaw), Mathf.Cos(p.Yaw));
                var right = new Vector2(ahead.y, -ahead.x);
                var age = new Vector3(p.Born, Trail.Lasts(p.On), p.On == PrintOn.WetSand ? 1f : 0f);
                int n = corners.Count;
                for (int k = 0; k < 4; k++)
                {
                    var uv = new Vector2(k == 1 || k == 2 ? 1 : -1, k >= 2 ? 1 : -1);
                    Vector2 at = new Vector2(p.X, p.Z) + (right * (uv.x * HalfWide) + ahead * (uv.y * HalfLong)) * p.Size;
                    corners.Add(new Vector3(at.x, seen.Height(at.x, at.y) + Lift, at.y));
                    uvs.Add(uv);
                    ages.Add(age);
                }
                indices.Add(n);
                indices.Add(n + 3);
                indices.Add(n + 2);
                indices.Add(n);
                indices.Add(n + 2);
                indices.Add(n + 1);
            }
            mesh.Clear();
            mesh.SetVertices(corners);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, ages);
            mesh.SetTriangles(indices, 0);
        }
    }
}
