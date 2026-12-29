// after Shadeland (MIT), src/props/beach.js: the beach finds on stage. Placed shells and driftwood are one thing each;
// the finds that lie by themselves are drawn in two meshes (paint and wood) by BeachFindsView.
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    internal sealed class ShellLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Shell;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            shown.Root.transform.position = new Vector3(thing.X, stage.World.Height(thing.X, thing.Z), thing.Z);
            var m = new SolidMesh();
            int variant = ((thing.Seed % 3) + 3) % 3;
            BeachModels.Add(m, FindKind.Shell, variant, Vector3.zero, thing.Yaw, .12f * thing.Size, BeachFinds.Roll(thing.Seed, 0, 0, 7));
            Mesh mesh = m.Build();
            stage.Own.Add(mesh);
            Kit.Show(shown.Root.transform, "Shell", mesh, stage.Kit.Paintwork);
        }
    }

    internal sealed class DriftwoodLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Driftwood;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            shown.Root.transform.position = new Vector3(thing.X, stage.World.Height(thing.X, thing.Z), thing.Z);
            var m = new SolidMesh();
            int variant = ((thing.Seed % 3) + 3) % 3;
            BeachModels.Add(m, FindKind.Driftwood, variant, Vector3.zero, thing.Yaw, thing.Length, BeachFinds.Roll(thing.Seed, 0, 0, 7));
            Mesh mesh = m.Build();
            stage.Own.Add(mesh);
            Kit.Show(shown.Root.transform, "Driftwood", mesh, stage.Kit.Timber);
        }
    }

    /// <summary>The finds that lie by themselves on a world's beach, drawn under one transform in two meshes.</summary>
    public static class BeachFindsView
    {
        public static void Show(Stage stage, Transform parent, IReadOnlyList<Find> finds)
        {
            var paint = new SolidMesh();
            var wood = new SolidMesh();
            foreach (Find find in finds)
            {
                Vector3 at = new Vector3(find.X, stage.World.Height(find.X, find.Z), find.Z);
                BeachModels.Add(find.Kind == FindKind.Driftwood ? wood : paint, find.Kind, find.Variant, at, find.Turn, find.Size, find.Tint);
            }
            if (paint.Vertices > 0)
            {
                Mesh mesh = paint.Build();
                stage.Own.Add(mesh);
                Kit.Show(parent, "Finds", mesh, stage.Kit.Paintwork);
            }
            if (wood.Vertices > 0)
            {
                Mesh mesh = wood.Build();
                stage.Own.Add(mesh);
                Kit.Show(parent, "Driftwood finds", mesh, stage.Kit.Timber);
            }
        }
    }
}
