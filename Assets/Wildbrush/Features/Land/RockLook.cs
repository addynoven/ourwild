using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    // Rocks on stage, placed ones and the cliffs' own. The cliffs and rocks' own file.

    /// <summary>Turns rocks into meshes painted by Crag.shader.</summary>
    public static class CragView
    {
        private static readonly RockGather gather = new RockGather();
        private static Material material;

        private static Material Paint => material != null ? material : material = new Material(Resources.Load<Shader>("Crag"));

        /// <summary>A slow machine gets the plainer shapes, and at the plainest no pebbles or grass.</summary>
        private static bool Coarse => Quality.Step < 2;

        /// <summary>An empty mesh on stage, for the cliffs of one patch of the world.</summary>
        public static Mesh Stage(Transform parent)
        {
            var mesh = new Mesh();
            Kit.Show(parent, "Crags", mesh, Paint);
            return mesh;
        }

        /// <summary>
        /// The rock that dresses the steep ground of one square, made over as many frames as it takes: laid out
        /// cell by cell, then shaped rock by rock. What the mesh showed before stays until all of it is ready.
        /// </summary>
        public sealed class Work
        {
            private readonly RockGather own = new RockGather();
            private readonly List<Crag> crags = new List<Crag>();
            private Cliffs.Dressing dressing;
            private Mesh mesh;
            private bool far;
            private int quality, next;

            public bool Busy { get; private set; }

            /// <summary>False, cheaply, where nothing is steep: then there is nothing to go on with.</summary>
            public bool Begin(Mesh into, WorldData world, float x0, float z0, float size, bool isFar)
            {
                Busy = false;
                if (!Cliffs.Rugged(world, x0, z0, size))
                {
                    into.Clear();
                    return false;
                }
                own.Clear();
                crags.Clear();
                next = 0;
                mesh = into;
                far = isFar;
                quality = Quality.Step;
                dressing = new Cliffs.Dressing(world, x0, z0, size);
                return Busy = true;
            }

            /// <summary>Go on until <paramref name="until"/>, a time of <see cref="System.Diagnostics.Stopwatch"/>; always a bit at least.</summary>
            public void Go(long until)
            {
                while (Busy)
                {
                    if (dressing != null)
                    {
                        if (!dressing.Next(crags)) dressing = null;
                    }
                    else if (next < crags.Count) CragMeshes.Add(own, crags[next++], far, quality);
                    else
                    {
                        Fill(mesh, own);
                        Stop();
                    }
                    if (System.Diagnostics.Stopwatch.GetTimestamp() >= until) return;
                }
            }

            public void Stop()
            {
                Busy = false;
                dressing = null;
                mesh = null;
            }
        }

        internal static void Single(Stage stage, Shown shown, in Thing thing)
        {
            gather.Clear();
            CragMeshes.Add(gather, Cliffs.Single(stage.World, thing), Coarse);
            var mesh = new Mesh();
            Fill(mesh, gather);
            stage.Own.Add(mesh);
            Kit.Show(shown.Root.transform, "Rock", mesh, Paint);
        }

        private static void Fill(Mesh mesh, RockGather gather)
        {
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(gather.Points);
            mesh.SetNormals(gather.Normals);
            mesh.SetUVs(0, gather.Uvs);
            mesh.SetUVs(1, gather.Paint);
            mesh.SetUVs(2, gather.Facets);
            mesh.SetUVs(3, gather.Own);
            mesh.SetTriangles(gather.Triangles, 0);
            mesh.RecalculateBounds();
        }
    }

    internal sealed class RockLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Rock;
        public override void Show(Stage stage, Shown shown, in Thing thing) => CragView.Single(stage, shown, thing);
    }

    internal sealed class BoulderLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Boulder;
        public override void Show(Stage stage, Shown shown, in Thing thing) => CragView.Single(stage, shown, thing);
    }

    internal sealed class SeaStackLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.SeaStack;
        public override void Show(Stage stage, Shown shown, in Thing thing) => CragView.Single(stage, shown, thing);
    }
}
