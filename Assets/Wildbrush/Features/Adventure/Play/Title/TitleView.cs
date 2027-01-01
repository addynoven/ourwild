using System;
using System.Collections.Generic;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Where the title's camera stands in a world made for it: anywhere, high up or at a walker's height, looking
    /// anywhere. The only rule is that it is not inside anything.
    /// </summary>
    public struct TitleView
    {
        public const float Eye = 1.7f;
        /// <summary>On foot at X, Z; else circling that point from this far.</summary>
        public bool Low;
        public float X, Z, Yaw, Pitch, Distance;

        /// <summary>A world nobody has seen: any kind, any season.</summary>
        public static WorldCode Code(Random random)
        {
            WorldCode code = WorldCode.Of((WorldKind)random.Next((int)WorldKind.Surprise), random.Next(WorldCode.Seeds));
            code.Season = (CodeSeason)random.Next(4);
            return code;
        }

        public static TitleView Pick(WorldData world, Random random)
        {
            bool low = random.Next(2) == 0;
            // On foot a few places are looked through and the first good one, else the best, is taken.
            TitleView best = default;
            int least = int.MaxValue, looked = 0;
            for (int i = 0; i < 200 && looked < Candidates; i++)
            {
                TitleView view = Any(world, random, low);
                view.Where(world, out float x, out float y, out float z);
                if (!Free(world, x, y, z) || (low && !Clear(world, view))) continue;
                if (!low) return view;
                int faults = Faults(world, view);
                if (faults <= Good) return view;
                looked++;
                if (faults >= least) continue;
                least = faults;
                best = view;
            }
            if (least < int.MaxValue) return best;
            // Over everything there is always room.
            return new TitleView { Yaw = Roll(random, 0f, 360f), Pitch = 40f, Distance = 200f };
        }

        private static TitleView Any(WorldData world, Random random, bool low)
        {
            float turn = Roll(random, 0f, 6.2832f), far = (float)Math.Sqrt(random.NextDouble()) * world.WalkRadius * (low ? .85f : .6f);
            return new TitleView
            {
                Low = low, X = (float)Math.Cos(turn) * far, Z = (float)Math.Sin(turn) * far, Yaw = Roll(random, 0f, 360f),
                Pitch = low ? Roll(random, -6f, 4f) : Roll(random, 14f, 45f), Distance = low ? 0f : Roll(random, 45f, 200f)
            };
        }

        /// <summary>Where the camera itself is.</summary>
        public void Where(WorldData world, out float x, out float y, out float z)
        {
            x = X;
            z = Z;
            y = Math.Max(world.Height(X, Z), WorldData.WaterLevel) + Eye;
            if (Low) return;
            // As OrbitCamera.Pose: far out it climbs higher.
            float t = Math.Max(0f, Math.Min(1f, (Distance - 80f) / 140f));
            double down = (Pitch + 14f * t * t * (3f - 2f * t)) * Math.PI / 180, yaw = Yaw * Math.PI / 180;
            x -= (float)(Math.Sin(yaw) * Math.Cos(down)) * Distance;
            z -= (float)(Math.Cos(yaw) * Math.Cos(down)) * Distance;
            y = Math.Max(world.Height(X, Z), 0f) + (float)Math.Sin(down) * Distance;
        }

        private const int Candidates = 24, Good = 2;

        /// <summary>
        /// How much is wrong with a view on foot, 0 for depth and sky: a slope or rock that fills the upper part,
        /// ground right before the feet, a big rock close ahead. Rays over the heights of the land, five across.
        /// </summary>
        public static int Faults(WorldData world, TitleView view)
        {
            view.Where(world, out float x, out float y, out float z);
            int faults = 0;
            for (int i = -2; i <= 2; i++)
            {
                double yaw = (view.Yaw + i * 16f) * Math.PI / 180;
                float ax = (float)Math.Sin(yaw), az = (float)Math.Cos(yaw);
                // Pitch counts downwards.
                if (Hit(world, x, y, z, ax, az, 18f - view.Pitch) < float.MaxValue) faults++;
                float far = Hit(world, x, y, z, ax, az, 2f - view.Pitch);
                if (far < 9f) faults += 2;
                else if (far < 30f && (world.Stony(x + ax * far, z + az * far) || world.OnWall(x + ax * far, z + az * far))) faults++;
            }
            double turn = view.Yaw * Math.PI / 180;
            float ahead = (float)Math.Sin(turn), up = (float)Math.Cos(turn);
            var rocks = new List<Rock>();
            Scatter.Rocks(world, view.X - 24f, view.Z - 24f, 48f, rocks);
            foreach (Rock rock in rocks)
            {
                float dx = rock.X - view.X, dz = rock.Z - view.Z, far = (float)Math.Sqrt(dx * dx + dz * dz);
                if (far < 24f && rock.Sy > .25f * far && dx * ahead + dz * up > far * .7f) faults += 3;
            }
            return faults;
        }

        /// <summary>Metres to where a ray at this angle above level meets land or water; MaxValue within 60 m of sky.</summary>
        private static float Hit(WorldData world, float x, float y, float z, float ax, float az, float degrees)
        {
            float rise = (float)Math.Tan(degrees * Math.PI / 180);
            for (float far = 2f; far <= 60f; far *= 1.35f)
                if (Math.Max(world.Height(x + ax * far, z + az * far), WorldData.WaterLevel) > y + rise * far)
                    return far;
            return float.MaxValue;
        }

        /// <summary>On foot: no trunk so near before the eyes that it is all one sees.</summary>
        public static bool Clear(WorldData world, TitleView view)
        {
            const float Near = 9f, Side = .75f; // cosine of some 41 degrees: the edge of the picture
            double yaw = view.Yaw * Math.PI / 180;
            float ahead = (float)Math.Sin(yaw), up = (float)Math.Cos(yaw);
            var trees = new List<Plant>();
            Scatter.Trees(world, view.X - Near, view.Z - Near, Near * 2f, trees);
            foreach (Plant tree in trees)
            {
                float dx = tree.X - view.X, dz = tree.Z - view.Z, far = (float)Math.Sqrt(dx * dx + dz * dz);
                if (far < Near && dx * ahead + dz * up > far * Side) return false;
            }
            return true;
        }

        /// <summary>Not under the ground, in a rock, in a tree or in a house.</summary>
        public static bool Free(WorldData world, float x, float y, float z)
        {
            const float Tree = 3f, House = 7f, Tallest = 30f;
            float over = y - Math.Max(world.Height(x, z), WorldData.WaterLevel);
            if (over < Eye - .01f) return false;
            // The slope beside the camera may not stand higher than it either.
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                if (world.Height(x + (float)Math.Cos(a) * 2f, z + (float)Math.Sin(a) * 2f) > y - .7f) return false;
            }
            if (over > Tallest) return true;
            if (over < 8f && world.Stony(x, z)) return false;
            foreach (Cabin cabin in world.Cabins)
                if (Near(cabin.X, cabin.Z, x, z, House)) return false;
            foreach (Thing thing in world.Things)
                if (Near(thing.X, thing.Z, x, z, House)) return false;
            var trees = new List<Plant>();
            Scatter.Trees(world, x - Tree, z - Tree, Tree * 2f, trees);
            foreach (Plant tree in trees)
                if (Near(tree.X, tree.Z, x, z, Tree)) return false;
            return true;
        }

        private static bool Near(float ax, float az, float x, float z, float reach) =>
            (ax - x) * (ax - x) + (az - z) * (az - z) < reach * reach;

        private static float Roll(Random random, float from, float to) => from + (to - from) * (float)random.NextDouble();
    }
}
