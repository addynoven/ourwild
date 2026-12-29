using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>The lighthouse on stage. The lighthouse's own file.</summary>
    internal sealed class LighthouseView : ThingLook
    {
        private sealed class Lamp
        {
            public Transform Beam;
            public GameObject Glow;
        }

        public override ThingKind Kind => ThingKind.Lighthouse;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            Transform at = shown.Root.transform;
            Kit kit = stage.Kit;
            float ground = Mathf.Max(stage.World.Height(thing.X, thing.Z), WorldData.WaterLevel);
            at.SetPositionAndRotation(new Vector3(thing.X, ground, thing.Z), Quaternion.Euler(0, thing.Yaw, 0));
            Kit.Show(at, "Rock", kit.LighthouseRock, kit.Stone);
            Kit.Show(at, "Tower", kit.Tower, kit.Paintwork);
            Kit.Show(at, "Lamp", kit.Lamp, kit.LampGlass);
            shown.Parts = new Lamp
            {
                Beam = Kit.Show(at, "Beam", kit.Beams, kit.Beam).transform,
                Glow = stage.Glow(at, Vector3.up * ThingModels.LampHeight, 7.5f, .45f)
            };
        }

        public override void Live(Shown shown, in Thing thing, in Moment moment)
        {
            var lamp = (Lamp)shown.Parts;
            lamp.Beam.gameObject.SetActive(moment.Beacon > .01f);
            lamp.Beam.localRotation = Quaternion.Euler(0, moment.Now * 14f % 360f, 0);
            lamp.Glow.SetActive(moment.Beacon > .5f);
        }
    }
}
