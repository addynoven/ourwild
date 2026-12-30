using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Explore;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A solid of a scene, in the world.</summary>
    public struct WorldSolid
    {
        public Vector3 At;
        public float Yaw, Round, HalfX, HalfZ, High;
    }

    /// <summary>A seat of a scene, in the world. Its bed is offered by the part itself.</summary>
    public struct WorldSeat
    {
        public Vector3 At;
        public float Yaw;
        public bool Bed;
    }

    /// <summary>
    /// Rocks, crates, logs and standing stones of the places near the walker: one goes round them, or jumps onto
    /// the low ones; on logs one sits. Plain maths, so that the tests can walk here.
    /// </summary>
    public sealed class PlaceSolids : Building
    {
        private const float Beside = .55f;
        /// <summary>Those near the walker, filled a few times a second.</summary>
        public readonly List<WorldSolid> Near = new List<WorldSolid>();
        public readonly List<WorldSeat> Seats = new List<WorldSeat>();
        private float yaw;

        public override float Yaw => yaw;
        public override bool Indoors(Vector3 feet) => false;

        /// <summary>From the solid's edge to this point, under 0 inside; <paramref name="away"/>: the way out, degrees.</summary>
        private static float Away(in WorldSolid one, float x, float z, out float away)
        {
            float dx = x - one.At.x, dz = z - one.At.z;
            if (one.Round > 0f)
            {
                away = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
                return (float)Math.Sqrt(dx * dx + dz * dz) - one.Round;
            }
            double turn = one.Yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(turn), cos = (float)Math.Cos(turn);
            float ox = Math.Abs(dx * cos - dz * sin) - one.HalfX, oz = Math.Abs(dx * sin + dz * cos) - one.HalfZ;
            away = one.Yaw;
            if (ox <= 0f && oz <= 0f) return Math.Max(ox, oz);
            float px = Math.Max(0f, ox), pz = Math.Max(0f, oz);
            return (float)Math.Sqrt(px * px + pz * pz);
        }

        /// <summary>True beside one of them: the walker then slides along it.</summary>
        public override bool Covers(Vector3 at)
        {
            float best = Beside;
            bool found = false;
            foreach (WorldSolid one in Near)
            {
                float far = Away(one, at.x, at.z, out float turn);
                if (far >= best || at.y > one.At.y + one.High || at.y < one.At.y - 3f) continue;
                best = far;
                yaw = turn;
                found = true;
            }
            return found;
        }

        public override bool Blocked(Vector3 feet, float girth, bool leaving)
        {
            foreach (WorldSolid one in Near)
                if (feet.y > one.At.y - 3f && feet.y < one.At.y + one.High - PlanBuilding.MaxStep && Away(one, feet.x, feet.z, out _) < girth)
                    return true;
            return false;
        }

        public override float Support(float x, float z, float height)
        {
            float best = float.NegativeInfinity;
            foreach (WorldSolid one in Near)
            {
                float top = one.At.y + one.High;
                // Only what is flat enough on top to stand on.
                if (one.High < 1f && top > best && height >= top - PlanBuilding.MaxStep && Away(one, x, z, out _) < 0f) best = top;
            }
            return best;
        }

        public override bool Deed(Explorer walker, Vector3 ahead, out string hint, out Action press)
        {
            hint = null;
            press = null;
            float best = 1.25f;
            foreach (WorldSeat seat in Seats)
            {
                if (seat.Bed) continue;
                Vector3 to = seat.At - walker.Position;
                float far = new Vector2(to.x, to.z).magnitude;
                if (far >= best || Mathf.Abs(to.y) > 1f) continue;
                best = far;
                WorldSeat here = seat;
                Offer = here.At;
                hint = "E  sit";
                press = () => walker.SitAt(here.At + Vector3.up * .72f, here.Yaw, 4f, false);
            }
            return hint != null;
        }
    }

    /// <summary>A ruin or tower with a plan. Costs nothing for a walker who is not there, and only a room under a roof is indoors.</summary>
    public sealed class PlaceBuilding : PlanBuilding
    {
        private readonly Plan plan;
        private readonly float reach;

        public PlaceBuilding(Plan plan, Vector3 at, float yaw) : base(at, yaw)
        {
            this.plan = plan;
            foreach (List<PlanPiece> list in new[] { plan.Floors, plan.Walls, plan.Furniture })
                foreach (PlanPiece p in list)
                    reach = Math.Max(reach, Math.Max(Math.Max(Math.Abs(p.X0), Math.Abs(p.X1)), Math.Max(Math.Abs(p.Z0), Math.Abs(p.Z1))));
            reach = reach * 1.42f + 1f;
            Set("ruin", plan);
        }

        private bool Away(float x, float z)
        {
            float dx = x - At.x, dz = z - At.z;
            return dx * dx + dz * dz > reach * reach;
        }

        /// <summary>Open to the sky, but for the room on top of the tower.</summary>
        protected override bool Roofed(in PlanPiece floor) => floor.Name.StartsWith("room", StringComparison.Ordinal);

        public override bool Indoors(Vector3 feet) => !Away(feet.x, feet.z) && base.Indoors(feet);
        /// <summary>Also outside along its walls: the walker slides the way this is turned.</summary>
        public override bool Covers(Vector3 at) => !Away(at.x, at.z);
        public override float Support(float x, float z, float height) => Away(x, z) ? float.NegativeInfinity : base.Support(x, z, height);
        public override float CeilingAt(Vector3 feet) => Away(feet.x, feet.z) ? float.PositiveInfinity : base.CeilingAt(feet);
        public override bool Blocked(Vector3 feet, float girth, bool leaving) => !Away(feet.x, feet.z) && base.Blocked(feet, girth, leaving);

        /// <summary>A seat of the plan, or a spot where one sits down on the floor.</summary>
        public override bool Deed(Explorer walker, Vector3 ahead, out string hint, out Action press)
        {
            hint = null;
            press = null;
            Vector3 feet = walker.Position;
            if (Away(feet.x, feet.z)) return false;
            if (base.Deed(walker, ahead, out hint, out press)) return true;
            foreach (PlanPlace one in plan.Spots)
            {
                if (one.Kind != "sit") continue;
                Vector3 at = Out(one.At), to = at - feet;
                if (Mathf.Abs(to.y) > .5f || new Vector2(to.x, to.z).magnitude > .8f) continue;
                float turn = Mathf.Repeat(one.Yaw + Yaw, 360f);
                Offer = at + Vector3.up * .3f;
                hint = "E  sit";
                press = () => walker.SitAt(at + Vector3.up * .95f, turn, 4f, false);
                return true;
            }
            return false;
        }
    }
}
