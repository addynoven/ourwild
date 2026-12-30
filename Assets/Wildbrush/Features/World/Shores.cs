using System;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// All water lies at one height, so water painted on high ground would be a pit. Before that, the land
    /// round it comes down softly to just above the water: a shallow valley, the wider the higher the ground.
    /// Where nothing was raised nearby, the natural meadow is left as it is. All of it is part of the same
    /// stroke, so one undo gives back both.
    /// </summary>
    internal static class Shores
    {
        private const float Rim = WorldData.WaterLevel + .35f, Gentle = .3f, Steepest = .6f, Widest = 100f, Ragged = 6f;
        private const float Meadow = 1.8f;
        private const float CabinPad = 5f, CabinSlope = 12f;

        public static void Lower(Painting painting, float x, float z, float radius, ref Area area)
        {
            WorldData world = painting.World;
            float highest = Highest(world, x, z, radius + Widest, out float raised);
            float slope = Math.Max(Gentle, Math.Min(Steepest, (highest - Rim) / Widest));
            float reach = Math.Min(radius + Widest, radius + 2f + Math.Max(0f, highest - Rim) / slope + Ragged);
            int cliffs = Painting.Map(Layer.Cliff);
            bool anyCliff = world.AnyCliff;
            // A little roughness is not high ground.
            bool high = raised > 1f;
            if (!high && !anyCliff) return;

            // What the ground here may be at most.
            float Most(float wx, float wz)
            {
                float far = (float)Math.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z)) - radius - 1f;
                // An uneven edge: the slope starts a little sooner here and later there.
                far += (Noise.Value(wx * .06f + 3f, wz * .06f) - .5f) * 2f * Math.Min(Ragged, Math.Max(0f, far) * .5f);
                return Rim + slope * Math.Max(0f, far);
            }

            int x0 = Cell(world, x - reach), x1 = Cell(world, x + reach), z0 = Cell(world, z - reach), z1 = Cell(world, z + reach);
            bool lowered = false;
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int land = painting.Get(Painting.LandMap, cx, cz);
                int cliff = anyCliff ? painting.Get(cliffs, cx, cz) : 0;
                float wx = cx + .5f - world.Half, wz = cz + .5f - world.Half;
                float most = Most(wx, wz);
                // A cabin keeps a level place to stand on.
                foreach (Cabin c in world.Cabins)
                {
                    float d = (float)Math.Sqrt((wx - c.X) * (wx - c.X) + (wz - c.Z) * (wz - c.Z));
                    if (d < CabinSlope) most += (Most(c.X, c.Z) - most) * (1f - Noise.Smooth(CabinPad, CabinSlope, d));
                }
                if (cliff > 0)
                {
                    // A painted cliff would stand as a wall round the water.
                    float near = 1f - Noise.Smooth(radius + 8f, radius + 16f, (float)Math.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z)));
                    if (near > 0f)
                    {
                        painting.Put(cliffs, cx, cz, Math.Max(0, cliff - (int)(near * 255f + .5f)));
                        lowered = true;
                    }
                }
                // The meadow itself is never higher than this inside the walking ground.
                if (!high || land <= 0 && most >= Meadow) continue;
                float excess = world.Base(wx, wz) + land * WorldData.LandStep - most;
                if (excess <= 0f) continue;
                // In quarter metres, so that land shaped by hand stays what it was.
                int by = (int)Math.Ceiling(excess * 4f) * 4;
                painting.Put(Painting.LandMap, cx, cz, land - by);
                lowered = true;
            }
            if (lowered) area.Add(Area.Around(x, z, reach + 1f));
        }

        private static int Cell(WorldData world, float v) => Math.Max(0, Math.Min(world.Size - 1, (int)Math.Floor(v + world.Half)));

        /// <summary>The highest raised ground that can be seen from here, looking every few metres, and by how much the most was raised.</summary>
        private static float Highest(WorldData world, float x, float z, float reach, out float raised)
        {
            float highest = Rim;
            raised = 0f;
            for (int cz = Cell(world, z - reach); cz <= Cell(world, z + reach); cz += 6)
            for (int cx = Cell(world, x - reach); cx <= Cell(world, x + reach); cx += 6)
            {
                int land = world.Land[world.Cell(cx, cz)];
                if (land <= 0) continue;
                float wx = cx + .5f - world.Half, wz = cz + .5f - world.Half;
                raised = Math.Max(raised, land * WorldData.LandStep);
                highest = Math.Max(highest, world.Base(wx, wz) + land * WorldData.LandStep);
            }
            return highest;
        }
    }
}
