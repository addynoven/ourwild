using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The camera behind the car: follows softly, stays level, and never goes into anything.</summary>
    internal sealed class CarCam
    {
        private const float Skin = .4f, Gather = 20f;

        private readonly AdventurePlay play;
        private readonly CarLand land;
        private readonly Boulders boulders;
        private readonly List<Plant> trees = new List<Plant>();
        private readonly List<Boulder> rocks = new List<Boulder>();
        private Vector3 gathered, pivot;
        private float yaw, up, far;
        private int turn = -1;
        private bool placed;

        public CarCam(AdventurePlay play, CarLand land)
        {
            this.play = play;
            this.land = land;
            boulders = new Boulders(play.World);
        }

        /// <summary>The next frame jumps into place.</summary>
        public void Reset() => placed = false;

        /// <summary>Round the car as far as the head is turned from its nose.</summary>
        public void Follow(Transform car, float headYaw, float headPitch, float step)
        {
            Vector3 over = car.position + Vector3.up * CarCamRules.Over;
            float wanted = CarCamRules.ElevationFor(headPitch);
            bool jump = !placed || step <= 0f || (over - pivot).sqrMagnitude > 100f;
            float ease = jump ? 1f : 1f - Mathf.Exp(-5f * step);
            yaw = jump ? headYaw : Mathf.LerpAngle(yaw, headYaw, ease);
            // Bumps are taken softly, the way along the ground is not lagged: it never falls back into the car.
            pivot = new Vector3(over.x, jump ? over.y : Mathf.Lerp(pivot.y, over.y, ease), over.z);
            Around();
            CarCamRules.Choose(pivot, yaw, wanted, CarCamRules.Far, Blocked, out float higher, out float clear);
            up = jump ? higher : Mathf.Lerp(up, higher, ease);
            // In at once, out again slowly. Between two heights on the way up the free length is asked anew.
            float free = CarCamRules.Clear(pivot, yaw, up, CarCamRules.Far, Blocked);
            if (free < Mathf.Min(clear, CarCamRules.Nearest)) { up = higher; free = clear; }
            far = jump || free < far ? free : Mathf.Lerp(far, free, 1f - Mathf.Exp(-2f * step));
            placed = true;
            Vector3 eye = CarCamRules.Place(pivot, yaw, up, far);
            // No roll, whatever the car leans.
            play.Camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(pivot + Vector3.up * .2f - eye, Vector3.up));
        }

        private void Around()
        {
            if (turn == play.World.FelledTurn && (pivot - gathered).sqrMagnitude < 25f) return;
            turn = play.World.FelledTurn;
            gathered = pivot;
            trees.Clear();
            Scatter.Trees(play.World, pivot.x - Gather, pivot.z - Gather, Gather * 2f, trees);
            rocks.Clear();
            boulders.All(pivot.x - Gather, pivot.z - Gather, Gather * 2f, rocks);
        }

        private bool Blocked(Vector3 p)
        {
            if (p.y < Mathf.Max(play.World.Height(p.x, p.z), WorldData.WaterLevel) + Skin) return true;
            if (land.House(p.x, p.y, p.z, Skin)) return true;
            var open = play.Walker?.Open;
            foreach (Plant tree in trees)
            {
                float x = p.x - tree.X, z = p.z - tree.Z, high = p.y - tree.Y;
                if (high > tree.Height) continue;
                // The trunk below, the crown above.
                float keep = high > tree.Height * .2f ? Mathf.Max(Skin, tree.Width * .3f) : Skin + tree.Height * .012f;
                if (x * x + z * z < keep * keep && (open == null || !open(tree.X, tree.Z))) return true;
            }
            foreach (Boulder rock in rocks)
            {
                float x = p.x - rock.X, z = p.z - rock.Z, keep = rock.Reach + Skin;
                if (x * x + z * z < keep * keep && p.y < rock.Y + 6f * rock.Scale) return true;
            }
            return false;
        }
    }
}
