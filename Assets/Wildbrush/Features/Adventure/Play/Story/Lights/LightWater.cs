using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Water to row to from the cabin. By the land alone, so that all friends find the same spot wherever the
    /// boats lie.
    /// </summary>
    internal static class LightWater
    {
        private const float Cell = 4f;
        private const int Half = 64, Wide = Half * 2 + 1, Furthest = 50;

        /// <summary>Inside the world one can walk and row in.</summary>
        private static bool Ashore(WorldData world, float x, float z) => x * x + z * z < world.WalkRadius * world.WalkRadius;

        /// <summary>
        /// The furthest a boat gets from the water by the cabin, some 200 m at most, with 8 m of water all round.
        /// <paramref name="apart"/>: and so far from <paramref name="avoid"/>. The height is 1.2 m over the water.
        /// </summary>
        public static bool Spot(WorldData world, Vector3 cabin, out Vector3 at, Vector3 avoid = default, float apart = 0f)
        {
            at = default;
            var steps = new int[Wide * Wide];
            var next = new Queue<int>();
            float X(int i) => cabin.x + (i % Wide - Half) * Cell;
            float Z(int i) => cabin.z + (i / Wide - Half) * Cell;
            bool Wet(int i) => Ashore(world, X(i), Z(i)) && world.Height(X(i), Z(i)) < WorldData.WaterLevel - .5f;
            // Ring by ring out from the cabin till there is a water worth rowing on; a puddle is passed over.
            for (int ring = 1; ring < 30; ring++)
            for (int b = -ring; b <= ring; b++)
            for (int a = -ring; a <= ring; a++)
            {
                if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) != ring) continue;
                int first = (Half + b) * Wide + Half + a;
                if (steps[first] != 0 || !Wet(first)) continue;
                steps[first] = 1;
                next.Enqueue(first);
                int size = 0, best = -1, far = 0;
                while (next.Count > 0)
                {
                    int i = next.Dequeue(), x = i % Wide, z = i / Wide;
                    size++;
                    if (x < 2 || z < 2 || x >= Wide - 2 || z >= Wide - 2) continue;
                    bool open = steps[i] <= Furthest && (apart <= 0f || new Vector2(X(i) - avoid.x, Z(i) - avoid.z).magnitude >= apart);
                    for (int v = -2; open && v <= 2; v++)
                    for (int u = -2; open && u <= 2; u++)
                        open = Wet(i + v * Wide + u);
                    if (open && steps[i] > far)
                    {
                        far = steps[i];
                        best = i;
                    }
                    foreach (int step in new[] { 1, -1, Wide, -Wide })
                    {
                        int to = i + step;
                        if (steps[to] != 0 || !Wet(to)) continue;
                        steps[to] = steps[i] + 1;
                        next.Enqueue(to);
                    }
                }
                if (size < 80 || best < 0) continue;
                at = new Vector3(X(best), WorldData.WaterLevel + 1.2f, Z(best));
                return true;
            }
            return false;
        }

        /// <summary>The nearest dry ground.</summary>
        public static Vector3 Shore(WorldData world, Vector3 from)
        {
            for (float far = 6f; far < 200f; far += 2f)
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16f, x = from.x + Mathf.Sin(a) * far, z = from.z + Mathf.Cos(a) * far;
                float high = world.Height(x, z);
                if (Ashore(world, x, z) && high > WorldData.WaterLevel + .2f) return new Vector3(x, high, z);
            }
            return from;
        }
    }
}
