using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A soft coloured light of a cave, in the metres of its model.</summary>
    public struct CaveGlow
    {
        public Vector3 At;
        public float R, G, B, Radius;
    }

    /// <summary>
    /// What a Plan&lt;Cave&gt;.json says beyond a house's plan (docs/adventure-parts.md, section 2): the hole in the
    /// land, the grid of floor and ceiling heights, the water and the glows. In the metres of the model: the
    /// origin on the threshold, +z out into the open. No engine in here, so the tests can walk it.
    /// </summary>
    public sealed class CavePlan
    {
        public float HoleX0, HoleX1, HoleZ0, HoleZ1;
        public float X0, Z0, Step = .5f;
        public int Nx, Nz;
        /// <summary>Row by row in z, then x. NaN is rock.</summary>
        public float[] Floor = new float[0], Ceiling = new float[0];
        public bool HasWater;
        public float WaterY, WaterX0, WaterX1, WaterZ0, WaterZ1;
        public readonly List<CaveGlow> Glows = new List<CaveGlow>();
        /// <summary>Kinds glow, crystal, iron, find, rest.</summary>
        public readonly List<PlanPlace> Spots = new List<PlanPlace>();

        /// <summary>From a read plan, or null when it has no grid to walk on.</summary>
        public static CavePlan Of(Plan plan)
        {
            if (plan == null || !(Map(plan.All, "grid") is Dictionary<string, object> grid)) return null;
            var cave = new CavePlan
            {
                X0 = Plan.Number(grid, "x0"), Z0 = Plan.Number(grid, "z0"), Step = Math.Max(.05f, Plan.Number(grid, "step", .5f)),
                Nx = (int)Plan.Number(grid, "nx"), Nz = (int)Plan.Number(grid, "nz"),
            };
            cave.Floor = Heights(grid, "floor", cave.Nx * cave.Nz);
            cave.Ceiling = Heights(grid, "ceiling", cave.Nx * cave.Nz);
            if (Map(plan.All, "hole") is Dictionary<string, object> hole)
            {
                cave.HoleX0 = Plan.Number(hole, "x0");
                cave.HoleX1 = Plan.Number(hole, "x1");
                cave.HoleZ0 = Plan.Number(hole, "z0");
                cave.HoleZ1 = Plan.Number(hole, "z1");
            }
            if (Map(plan.All, "water") is Dictionary<string, object> water)
            {
                cave.HasWater = true;
                cave.WaterY = Plan.Number(water, "y");
                cave.WaterX0 = Plan.Number(water, "x0");
                cave.WaterX1 = Plan.Number(water, "x1");
                cave.WaterZ0 = Plan.Number(water, "z0");
                cave.WaterZ1 = Plan.Number(water, "z1");
            }
            if (plan.All.TryGetValue("glows", out object glows) && glows is List<object> list)
                foreach (object one in list)
                    if (one is Dictionary<string, object> g)
                        cave.Glows.Add(new CaveGlow
                        {
                            At = new Vector3(Plan.Number(g, "x"), Plan.Number(g, "y"), Plan.Number(g, "z")),
                            R = Plan.Number(g, "r", 1f), G = Plan.Number(g, "g", 1f), B = Plan.Number(g, "b", 1f),
                            Radius = Plan.Number(g, "radius", 3f),
                        });
            cave.Spots.AddRange(plan.Spots);
            return cave;
        }

        private static object Map(Dictionary<string, object> from, string name) => from.TryGetValue(name, out object value) ? value : null;

        private static float[] Heights(Dictionary<string, object> grid, string name, int count)
        {
            var heights = new float[Math.Max(0, count)];
            var list = Map(grid, name) as List<object>;
            for (int i = 0; i < heights.Length; i++)
                heights[i] = list != null && i < list.Count && list[i] is double number ? (float)number : float.NaN;
            return heights;
        }

        public bool InHole(float x, float z, float margin = 0f) =>
            x > HoleX0 - margin && x < HoleX1 + margin && z > HoleZ0 - margin && z < HoleZ1 + margin;

        public bool InGrid(float x, float z) =>
            Nx > 1 && Nz > 1 && x >= X0 && z >= Z0 && x <= X0 + (Nx - 1) * Step && z <= Z0 + (Nz - 1) * Step;

        /// <summary>The floor here, between the four heights around; NaN where one of them is rock.</summary>
        public float FloorAt(float x, float z) => At(Floor, x, z);
        /// <summary>The rock overhead; NaN where there is none or the plan does not say.</summary>
        public float CeilingAt(float x, float z) => At(Ceiling, x, z);

        private float At(float[] heights, float x, float z)
        {
            if (!InGrid(x, z) || heights.Length < Nx * Nz) return float.NaN;
            float gx = (x - X0) / Step, gz = (z - Z0) / Step;
            int ix = Math.Min((int)gx, Nx - 2), iz = Math.Min((int)gz, Nz - 2);
            float fx = gx - ix, fz = gz - iz;
            float a = heights[iz * Nx + ix], b = heights[iz * Nx + ix + 1], c = heights[(iz + 1) * Nx + ix], d = heights[(iz + 1) * Nx + ix + 1];
            // NaN in, NaN out: one corner of rock makes the whole square rock.
            return (a * (1f - fx) + b * fx) * (1f - fz) + (c * (1f - fx) + d * fx) * fz;
        }

        /// <summary>
        /// The floor here, or under rock the nearest floor there is. NaN only for a plan without any floor.
        /// Nobody stands in rock; this is for whoever asks anyway, so that the answer is never "nothing".
        /// </summary>
        public float FloorNear(float x, float z, float within = float.MaxValue) => Near(Floor, x, z, within);

        /// <summary>The rock overhead here, or the nearest there is within this far: NaN where no cave is near.</summary>
        public float CeilingNear(float x, float z, float within) => Near(Ceiling, x, z, within);

        private float Near(float[] Floor, float x, float z, float within)
        {
            float exact = At(Floor, x, z);
            if (!float.IsNaN(exact) || Nx < 1 || Nz < 1 || Floor.Length < Nx * Nz) return exact;
            int cx = Clamp((int)Math.Round((x - X0) / Step), 0, Nx - 1), cz = Clamp((int)Math.Round((z - Z0) / Step), 0, Nz - 1);
            int most = (int)Math.Min(Math.Max(Nx, Nz), Math.Ceiling(Math.Min(within, 1e6f) / Step) + 1);
            for (int ring = 0; ring <= most; ring++)
            {
                float best = float.NaN, nearest = float.MaxValue;
                for (int iz = cz - ring; iz <= cz + ring; iz++)
                for (int ix = cx - ring; ix <= cx + ring; ix++)
                {
                    if (ix < 0 || iz < 0 || ix >= Nx || iz >= Nz) continue;
                    if (Math.Abs(ix - cx) != ring && Math.Abs(iz - cz) != ring) continue;
                    float here = Floor[iz * Nx + ix];
                    if (float.IsNaN(here)) continue;
                    float dx = X0 + ix * Step - x, dz = Z0 + iz * Step - z, far = dx * dx + dz * dz;
                    if (far >= nearest || far > within * within) continue;
                    nearest = far;
                    best = here;
                }
                if (!float.IsNaN(best)) return best;
            }
            return float.NaN;
        }

        /// <summary>The lowest floor: how far down it goes.</summary>
        public float Lowest
        {
            get
            {
                float lowest = 0f;
                foreach (float f in Floor)
                    if (f < lowest)
                        lowest = f;
                return lowest;
            }
        }

        /// <summary>The highest ceiling over the threshold: above it is the hill and the day.</summary>
        public float Highest
        {
            get
            {
                float highest = 0f;
                foreach (float c in Ceiling)
                    if (c > highest)
                        highest = c;
                return highest;
            }
        }

        /// <summary>
        /// Where its rock lies, for the light (Cave.hlsl): the middle and half of its width, how far into the hill
        /// it ends, and its highest ceiling, each with a little room.
        /// </summary>
        public void Box(out float middle, out float half, out float ends, out float top)
        {
            float x0 = Math.Min(HoleX0, X0), x1 = Math.Max(HoleX1, X0 + (Nx - 1) * Step);
            middle = (x0 + x1) * .5f;
            half = (x1 - x0) * .5f + 2f;
            ends = -Math.Min(HoleZ0, Z0) + 2f;
            top = Highest + 1.5f;
        }

        private static int Clamp(int value, int low, int high) => value < low ? low : value > high ? high : value;
    }
}
