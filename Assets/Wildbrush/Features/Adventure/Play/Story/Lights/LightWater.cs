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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => AdventureMaker.Make = Moored(AdventureMaker.Make);

        private static AdventureMaker.Maker Moored(AdventureMaker.Maker make)
        {
            IEnumerable<float> Made(int seed, int players, WorldData into)
            {
                foreach (float step in make(seed, players, into)) yield return step;
                Moor(into);
            }
            return Made;
        }

        /// <summary>
        /// The Ferry Light is lit from a boat: where none can be rowed to it, one is put in by its landing. The
        /// map's own boat may lie on another water.
        /// </summary>
        public static void Moor(WorldData world)
        {
            if (!Spots.First(world, PlaceType.Cabin, out MapPlace home)) return;
            var cabin = new Vector3(home.X, world.Height(home.X, home.Z), home.Z);
            if (!Spot(world, cabin, out Vector3 lamp)) return;
            // All the water one can row to from the lamp, in the same cells.
            var reached = new HashSet<(int, int)> { (0, 0) };
            var next = new Queue<(int a, int b)>();
            next.Enqueue((0, 0));
            while (next.Count > 0)
            {
                (int a, int b) = next.Dequeue();
                foreach ((int i, int k) in new[] { (a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1) })
                {
                    float x = lamp.x + i * Cell, z = lamp.z + k * Cell;
                    if (Mathf.Abs(i) > Half || Mathf.Abs(k) > Half || reached.Contains((i, k))) continue;
                    if (!Ashore(world, x, z) || world.Height(x, z) >= WorldData.WaterLevel - .3f) continue;
                    reached.Add((i, k));
                    next.Enqueue((i, k));
                }
            }
            bool On(float x, float z) => reached.Contains((Mathf.RoundToInt((x - lamp.x) / Cell), Mathf.RoundToInt((z - lamp.z) / Cell)));
            foreach (Thing thing in world.Things)
                if (thing.Kind == ThingKind.Boat && On(thing.X, thing.Z))
                    return;
            Vector3 landing = Shore(world, lamp);
            // Near enough to dry ground to get in from it.
            bool Boardable(float x, float z)
            {
                for (int i = 0; i < 16; i++)
                    if (world.Height(x + Mathf.Sin(i * Mathf.PI / 8f) * 2.5f, z + Mathf.Cos(i * Mathf.PI / 8f) * 2.5f) > WorldData.WaterLevel + .03f)
                        return true;
                return false;
            }
            for (float far = 1f; far < 60f; far += 1f)
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16f, x = landing.x + Mathf.Sin(a) * far, z = landing.z + Mathf.Cos(a) * far;
                if (!On(x, z) || !Boardable(x, z)) continue;
                for (float yaw = 0f; yaw < 180f; yaw += 45f)
                {
                    if (!Things.Floats(world, x, z, yaw)) continue;
                    world.Things.Add(new Thing { Kind = ThingKind.Boat, X = x, Z = z, Yaw = yaw });
                    return;
                }
            }
        }

        /// <summary>For a lamp ashore: the first such place one can stand at, none on a lake's bed.</summary>
        public static bool Dry(WorldData world, out MapPlace dry, params PlaceType[] types)
        {
            foreach (PlaceType type in types)
            foreach (MapPlace place in Spots.Of(world, type))
                if (world.Height(place.X, place.Z) > WorldData.WaterLevel + .2f)
                {
                    dry = place;
                    return true;
                }
            dry = default;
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
