using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play
{
    // The old 4x4's own sums: no Unity, no physics engine. Yaw in degrees, 0 looks to +z.

    /// <summary>Where the car is and how it goes.</summary>
    public struct CarState
    {
        public float X, Z, Yaw, Speed, Steer;
    }

    /// <summary>The land as the car asks about it.</summary>
    public interface ICarLand
    {
        float Height(float x, float z);
        /// <summary>How deep the water stands here; 0 or less on land.</summary>
        float Depth(float x, float z);
        /// <summary>A tree, a rock, a house or the world's end within this far.</summary>
        bool Solid(float x, float z, float radius);
    }

    public static class CarRules
    {
        public const float Fastest = 9f, Backwards = 3.5f, Wheelbase = 2.4f, MostSteer = 32f, HalfTrack = .75f;
        public const float WheelWater = .4f, DeepWater = .9f, Round = .9f, Steepest = .9f, Level = .45f, Away = 30f;
        public const float NearestToCabin = 250f, FurthestFromCabin = 450f;
        /// <summary>Three circles along the car.</summary>
        private static readonly float[] Along = { 1.15f, 0f, -1.15f };

        public static void Way(float yaw, out float x, out float z)
        {
            double a = yaw * Math.PI / 180.0;
            x = (float)Math.Sin(a);
            z = (float)Math.Cos(a);
        }

        /// <summary>How many of the car's circles stand in something.</summary>
        public static int Blocked(ICarLand land, float x, float z, float yaw)
        {
            Way(yaw, out float ax, out float az);
            int count = 0;
            foreach (float along in Along)
            {
                float px = x + ax * along, pz = z + az * along;
                if (land.Depth(px, pz) > DeepWater || land.Solid(px, pz, Round)) count++;
            }
            return count;
        }

        /// <summary>Rise per metre from the back axle to the front one.</summary>
        public static float Slope(ICarLand land, float x, float z, float yaw)
        {
            Way(yaw, out float ax, out float az);
            float half = Wheelbase / 2f;
            return (land.Height(x + ax * half, z + az * half) - land.Height(x - ax * half, z - az * half)) / Wheelbase;
        }

        /// <summary>How far it leans, along or across: the steeper of the two, metres a metre, never below 0.</summary>
        public static float Lean(ICarLand land, float x, float z, float yaw)
        {
            Way(yaw, out float ax, out float az);
            float across = land.Height(x + az * HalfTrack, z - ax * HalfTrack) - land.Height(x - az * HalfTrack, z + ax * HalfTrack);
            return Math.Max(Math.Abs(Slope(land, x, z, yaw)), Math.Abs(across) / (2f * HalfTrack));
        }

        /// <summary>One step. <paramref name="gas"/> and <paramref name="turn"/> from -1 to 1.</summary>
        public static CarState Step(ICarLand land, CarState car, float gas, float turn, float dt)
        {
            gas = Clamp(gas, -1f, 1f);
            turn = Clamp(turn, -1f, 1f);
            // Less lock at speed, and the wheel comes round softly.
            float lock_ = MostSteer * (1f - .45f * Math.Min(1f, Math.Abs(car.Speed) / Fastest));
            car.Steer = Toward(car.Steer, turn * lock_, 90f * dt);
            float wanted = gas >= 0f ? gas * Fastest : gas * Backwards;
            float climb = Slope(land, car.X, car.Z, car.Yaw) * Math.Sign(wanted);
            if (climb > 0f) wanted *= Math.Max(.25f, 1f - climb * 1.2f);
            else if (climb < -.6f) wanted *= .7f;
            if (land.Depth(car.X, car.Z) > WheelWater) wanted *= .35f;
            bool braking = gas != 0f && car.Speed * gas < 0f;
            car.Speed = Toward(car.Speed, wanted, (braking ? 9f : gas != 0f ? 3.5f : 2.5f) * dt);
            car.Speed = Clamp(car.Speed, -Backwards, Fastest);
            if (car.Speed == 0f) return car;

            float yaw = car.Yaw + (float)(car.Speed * Math.Tan(car.Steer * Math.PI / 180.0) / Wheelbase * 180.0 / Math.PI) * dt;
            Way(yaw, out float ax, out float az);
            float x = car.X + ax * car.Speed * dt, z = car.Z + az * car.Speed * dt;
            int now = Blocked(land, x, z, yaw), was = Blocked(land, car.X, car.Z, car.Yaw);
            // Never deeper into something; one who is already in it may still come out.
            // Nor over the edge of a bank it could not come back up; what leans already may lean less.
            float lean = Lean(land, x, z, yaw);
            if (now > was || Slope(land, x, z, yaw) * Math.Sign(car.Speed) > Steepest
                || lean > Steepest && lean > Lean(land, car.X, car.Z, car.Yaw))
            {
                if (now > was && gas != 0f && Glance(land, ref car, was, dt)) return car;
                car.Speed = 0f;
                return car;
            }
            car.X = x;
            car.Z = z;
            car.Yaw = yaw;
            return car;
        }

        /// <summary>Off a trunk to the side where there is room, slowly, the way the wheel is turned first.</summary>
        private static bool Glance(ICarLand land, ref CarState car, int was, float dt)
        {
            int way = Math.Sign(car.Speed), first = car.Steer < 0f ? -1 : 1;
            Way(car.Yaw, out float ax, out float az);
            float lean = Lean(land, car.X, car.Z, car.Yaw);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? first : -first;
                float yaw = car.Yaw + side * way * 40f * dt, aside = side * 1.4f * dt, ahead = way * .5f * dt;
                float x = car.X + az * aside + ax * ahead, z = car.Z - ax * aside + az * ahead;
                if (Blocked(land, x, z, yaw) > was) continue;
                float leans = Lean(land, x, z, yaw);
                if (leans > Steepest && leans > lean) continue;
                car.X = x;
                car.Z = z;
                car.Yaw = yaw;
                car.Speed = way * Math.Min(Math.Abs(car.Speed), 1.5f);
                return true;
            }
            return false;
        }

        /// <summary>The nearest free place for a car that is pushed, at least a step away. False if none within 14 m.</summary>
        public static bool Push(ICarLand land, ref CarState car)
        {
            for (float far = 1f; far <= 14f; far += .5f)
                for (int i = 0; i < 24; i++)
                {
                    // Backwards first: that is where it came from.
                    float a = car.Yaw + 180f + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * 15f;
                    Way(a, out float ax, out float az);
                    float x = car.X + ax * far, z = car.Z + az * far;
                    if (land.Depth(x, z) > WheelWater || Blocked(land, x, z, car.Yaw) > 0 || Lean(land, x, z, car.Yaw) > Level) continue;
                    car.X = x;
                    car.Z = z;
                    car.Speed = 0f;
                    return true;
                }
            return false;
        }

        /// <summary>
        /// Where the car stood since before anybody came: flat dry ground among trees, well away from the cabin,
        /// from the seed alone. Changes nothing of the map.
        /// </summary>
        /// <param name="trees">How many trees stand within this far.</param>
        /// <param name="taken">A place of the map is here.</param>
        public static CarState Choose(ICarLand land, int seed, float cabinX, float cabinZ, Func<float, float, float, int> trees, Func<float, float, bool> taken)
        {
            CarState chosen = default;
            foreach (CarState? spot in Choosing(land, seed, cabinX, cabinZ, trees, taken))
                if (spot.HasValue) chosen = spot.Value;
            return chosen;
        }

        /// <summary>
        /// <see cref="Choose"/> a try at a time, so that a bare seed does not halt the picture with thousands of
        /// them: null for a spot that will not do, and at last the one.
        /// </summary>
        public static IEnumerable<CarState?> Choosing(ICarLand land, int seed, float cabinX, float cabinZ, Func<float, float, float, int> trees, Func<float, float, bool> taken)
        {
            var random = new Random(unchecked(seed * 31 + 0x4a33));
            var found = new CarState { X = cabinX, Z = cabinZ + NearestToCabin };
            // Each round asks for less, so that a bare or hilly seed still has its car.
            for (int round = 0; round < 3; round++)
                for (int i = 0; i < 1500; i++)
                {
                    double a = random.NextDouble() * Math.PI * 2;
                    float far = NearestToCabin + (float)random.NextDouble() * (FurthestFromCabin - NearestToCabin);
                    float x = cabinX + (float)Math.Sin(a) * far, z = cabinZ + (float)Math.Cos(a) * far;
                    float yaw = (float)random.NextDouble() * 360f;
                    if (taken(x, z) || !Flat(land, x, z, round < 2 ? .35f : .9f)
                        || Blocked(land, x, z, yaw) > 0 || land.Solid(x, z, 2.5f)
                        || round == 0 && trees(x, z, 12f) < 4)
                    {
                        yield return null;
                        continue;
                    }
                    var spot = new CarState { X = x, Z = z, Yaw = yaw };
                    // Nor one between trees that it never gets out of.
                    bool leaves = round == 2;
                    if (!leaves)
                        foreach (bool out_ in Leaving(land, spot))
                        {
                            if (leaves = out_) break;
                            yield return null;
                        }
                    if (!leaves) continue;
                    yield return spot;
                    yield break;
                }
            yield return found;
        }

        /// <summary>
        /// Can it be driven away from here, <see cref="Away"/> metres and more? Tries bends of two metres, ahead and
        /// back, always on from the furthest place reached. One try a step; true at last if it can, else it just ends.
        /// </summary>
        public static IEnumerable<bool> Leaving(ICarLand land, CarState from)
        {
            const int most = 45; // An easy way out: few dead ends on it.
            var open = new List<CarState> { from };
            var seen = new HashSet<(int, int, int)>();
            float Far(CarState c) => (c.X - from.X) * (c.X - from.X) + (c.Z - from.Z) * (c.Z - from.Z);
            for (int tries = 0; tries < most && open.Count > 0; tries++)
            {
                int best = 0;
                for (int i = 1; i < open.Count; i++)
                    if (Far(open[i]) > Far(open[best])) best = i;
                CarState at = open[best];
                open.RemoveAt(best);
                if (Far(at) > Away * Away)
                {
                    yield return true;
                    yield break;
                }
                for (int way = -1; way <= 1; way += 2)
                for (int bend = -1; bend <= 1; bend++)
                {
                    CarState next = at;
                    bool free = true;
                    for (int i = 0; free && i < 4; i++)
                    {
                        next.Yaw += way * .5f * (float)(Math.Tan(bend * 28f * Math.PI / 180.0) / Wheelbase * 180.0 / Math.PI);
                        Way(next.Yaw, out float ax, out float az);
                        next.X += ax * way * .5f;
                        next.Z += az * way * .5f;
                        free = Blocked(land, next.X, next.Z, next.Yaw) == 0 && land.Depth(next.X, next.Z) <= WheelWater && Lean(land, next.X, next.Z, next.Yaw) < .6f;
                    }
                    int turn = ((int)Math.Round(next.Yaw / 20f) % 18 + 18) % 18;
                    if (free && seen.Add(((int)Math.Round(next.X), (int)Math.Round(next.Z), turn))) open.Add(next);
                }
                yield return false;
            }
        }

        private static bool Flat(ICarLand land, float x, float z, float within)
        {
            float middle = land.Height(x, z);
            for (int i = 0; i < 8; i++)
            {
                Way(i * 45f, out float ax, out float az);
                float px = x + ax * 2.5f, pz = z + az * 2.5f;
                if (land.Depth(px, pz) > -.2f || Math.Abs(land.Height(px, pz) - middle) > within) return false;
            }
            return land.Depth(x, z) <= -.2f;
        }

        public static float Clamp(float value, float low, float high) => value < low ? low : value > high ? high : value;

        private static float Toward(float from, float to, float by) => Math.Abs(to - from) <= by ? to : from + Math.Sign(to - from) * by;
    }

    /// <summary>The three small repairs, in order.</summary>
    public static class CarRepair
    {
        public const int Steps = 3;

        public static string Words(int step) => step == 0 ? "patch the tyres" : step == 1 ? "oil the engine" : "mend the floor";

        public static Need[] Needs(int step) =>
            step == 0 ? new[] { new Need("resin", 3), new Need("rope", 1) } :
            step == 1 ? new[] { new Need("lamp_oil", 1) } :
            new[] { new Need("plank", 2), new Need("rope", 1) };

        public static string Done(int step) =>
            step == 0 ? "The tyres hold again" : step == 1 ? "The engine turns freely" : "It coughs, then runs. The old car is yours";
    }
}
