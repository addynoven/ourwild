using System;
using UnityEngine;
using Wildbrush.Explore;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// One cave in the world as the walker needs it. In its hole the floor of the plan carries and the land above
    /// does not; further in, under the hill, the same holds for feet that are below the land. Rock and steep floor
    /// are in the way, and so is the rim of the hole wherever the floor does not meet the land: one comes in by
    /// the threshold only. Plain maths, no engine: the tests walk it.
    /// </summary>
    public sealed class CaveBuilding : Building
    {
        /// <summary>Feet this far under the land are under the hill, in the cave.</summary>
        public const float Under = .8f;
        /// <summary>One wades this deep into a cave's water.</summary>
        public const float Wade = .5f;
        /// <summary>Rock this near to a hall or tunnel belongs to the cave.</summary>
        public const float Beside = 1.5f;
        /// <summary>Steeper than this (metres up for a metre along) is a wall. The models keep to 0.8.</summary>
        public const float Steep = 1.5f;
        /// <summary>Floor and land may differ by this much where they meet.</summary>
        public const float Seam = .6f;
        /// <summary>Lower rock than this over the floor is no way through; under more one ducks.</summary>
        public const float Head = 1.3f;
        /// <summary>Light, fog and sky are gone this far behind the threshold.</summary>
        public const float DarkAfter = 8f;
        /// <summary>The hole may reach this far past the first floor at the threshold.</summary>
        public const float Lip = .75f;

        private static readonly float[] RoundX = { 1f, .7071f, 0f, -.7071f, -1f, -.7071f, 0f, .7071f };
        private static readonly float[] RoundZ = { 0f, .7071f, 1f, .7071f, 0f, -.7071f, -1f, -.7071f };

        private readonly Func<float, float, float> land;
        private readonly float sin, cos;

        public CavePlan Plan { get; }
        /// <summary>The threshold, on the land.</summary>
        public Vector3 At { get; }
        public override float Yaw { get; }

        /// <param name="land">The height of the land without any hole.</param>
        public CaveBuilding(CavePlan plan, Vector3 at, float yaw, Func<float, float, float> land)
        {
            Plan = plan;
            At = at;
            Yaw = yaw;
            this.land = land;
            sin = (float)Math.Sin(yaw * Math.PI / 180.0);
            cos = (float)Math.Cos(yaw * Math.PI / 180.0);
        }

        /// <summary>From the plan's metres to the world, and back.</summary>
        public Vector3 Out(Vector3 local) => new Vector3(At.x + local.x * cos + local.z * sin, At.y + local.y, At.z + local.z * cos - local.x * sin);
        public Vector3 In(Vector3 world)
        {
            float x = world.x - At.x, z = world.z - At.z;
            return new Vector3(x * cos - z * sin, world.y - At.y, x * sin + z * cos);
        }

        /// <summary>In the hole, or under the hill where the plan has its grid.</summary>
        private bool Within(float lx, float lz, float x, float z, float height)
        {
            if (Plan.InHole(lx, lz)) return true;
            if (!Plan.InGrid(lx, lz)) return false;
            // Under the cave's own rock, or in the rock right beside it: so nobody on a steep hill above is
            // taken for someone below, and nobody below comes up through the hill by stepping at a wall.
            float over = Plan.CeilingNear(lx, lz, Beside);
            return !float.IsNaN(over) && height < At.y + over && height < land(x, z) - Under;
        }

        /// <summary>
        /// The floor to tread on, NaN for rock. Where the hole reaches a little further than the floor and that
        /// floor lies level with the land (the lip of the threshold), the nearest floor counts.
        /// </summary>
        private float Tread(float lx, float lz)
        {
            float floor = Plan.FloorAt(lx, lz);
            if (!float.IsNaN(floor) || !Plan.InHole(lx, lz)) return floor;
            float near = Plan.FloorNear(lx, lz, Lip);
            if (float.IsNaN(near)) return near;
            float x = At.x + lx * cos + lz * sin, z = At.z + lz * cos - lx * sin;
            return Math.Abs(At.y + near - land(x, z)) <= Seam ? near : float.NaN;
        }

        /// <summary>Is someone with feet here in the cave and not on the land?</summary>
        public bool Holds(Vector3 feet)
        {
            Vector3 p = In(feet);
            return Within(p.x, p.z, feet.x, feet.z, feet.y);
        }

        /// <summary>0 at the threshold to 1 where daylight is gone; 0 outside.</summary>
        public float Depth(Vector3 feet)
        {
            Vector3 p = In(feet);
            if (!Within(p.x, p.z, feet.x, feet.z, feet.y)) return 0f;
            float deep = -p.z / DarkAfter;
            return deep < 0f ? 0f : deep > 1f ? 1f : deep;
        }

        public override bool Hollow(float x, float z, float height, out float floor)
        {
            Vector3 p = In(new Vector3(x, height, z));
            floor = 0f;
            if (!Within(p.x, p.z, x, z, height)) return false;
            float f = Plan.FloorNear(p.x, p.z);
            if (float.IsNaN(f)) return false;
            floor = At.y + f;
            return true;
        }

        public override bool Indoors(Vector3 feet)
        {
            Vector3 p = In(feet);
            return Within(p.x, p.z, feet.x, feet.z, feet.y) && !float.IsNaN(Plan.CeilingAt(p.x, p.z));
        }

        /// <summary>The hole and the hill over the cave: nobody is put down there from above.</summary>
        public override bool Covers(Vector3 at)
        {
            Vector3 p = In(at);
            return Plan.InHole(p.x, p.z, 1f) || Plan.InGrid(p.x, p.z);
        }

        public override float CeilingAt(Vector3 feet)
        {
            Vector3 p = In(feet);
            if (!Within(p.x, p.z, feet.x, feet.z, feet.y)) return float.PositiveInfinity;
            float over = Plan.CeilingAt(p.x, p.z);
            return float.IsNaN(over) ? float.PositiveInfinity : At.y + over;
        }

        public override bool Blocked(Vector3 feet, float girth, bool leaving)
        {
            Vector3 p = In(feet);
            if (!Within(p.x, p.z, feet.x, feet.z, feet.y))
            {
                // On the land: the rim of the hole is in the way, but for where its floor meets the land.
                if (!Plan.InHole(p.x, p.z, girth)) return false;
                for (int i = 0; i < RoundX.Length; i++)
                {
                    float lx = p.x + RoundX[i] * girth, lz = p.z + RoundZ[i] * girth;
                    if (!Plan.InHole(lx, lz)) continue;
                    float edge = Tread(lx, lz);
                    if (float.IsNaN(edge) || Math.Abs(At.y + edge - feet.y) > Seam) return true;
                }
                return false;
            }
            float floor = Tread(p.x, p.z);
            if (float.IsNaN(floor)) return true;
            // Still water is to look at: one wades in to the knee and no further.
            if (Plan.HasWater && floor < Plan.WaterY - Wade && p.x > Plan.WaterX0 && p.x < Plan.WaterX1 && p.z > Plan.WaterZ0 && p.z < Plan.WaterZ1) return true;
            float over = Plan.CeilingAt(p.x, p.z);
            if (!float.IsNaN(over) && (over - floor < Head || p.y + Head > over)) return true;
            for (int i = 0; i < RoundX.Length; i++)
            {
                float lx = p.x + RoundX[i] * girth, lz = p.z + RoundZ[i] * girth;
                float x = At.x + lx * cos + lz * sin, z = At.z + lz * cos - lx * sin;
                if (Within(lx, lz, x, z, feet.y))
                {
                    float beside = Tread(lx, lz);
                    if (float.IsNaN(beside) || Math.Abs(beside - floor) > Steep * girth) return true;
                }
                else if (Math.Abs(land(x, z) - (At.y + floor)) > Seam) return true;
            }
            return false;
        }
    }
}
