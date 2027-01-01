using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>One big boulder: the tall one of a group of stones in the woods, or a big rock of a brush.</summary>
    public struct Boulder
    {
        /// <summary>Its foot, which way it is turned in degrees, and its size.</summary>
        public float X, Y, Z, Yaw, Scale;
        /// <summary>0 to 2: BoulderA, BoulderB, BoulderC.</summary>
        public int Look;

        /// <summary>From its middle to the far end of it, in metres.</summary>
        public float Reach => Boulders.Half(Look) * Scale;
    }

    /// <summary>
    /// Where the big boulders stand: for the picture (ForestView draws them), for whoever walks there, who goes
    /// round them, and for what grows there. Nothing of it is saved, it follows from the world alone.
    /// </summary>
    public sealed class Boulders
    {
        /// <summary>The grid the groups of stones stand on, how far apart its spots are and how many have a group.</summary>
        public const int Grid = 46;
        public const float Apart = 27f, Share = .3f;
        /// <summary>The models' width, height and depth (tools/models/plants/rocks.py, SIZES).</summary>
        private static readonly Vector3[] Sizes = { new Vector3(5.6f, 4.05f, 4.3f), new Vector3(4.4f, 5.8f, 3.15f), new Vector3(7.6f, 2.95f, 4.2f) };
        // Round, not a box: this much of its box is rock. And so far off that none lies on the trodden way.
        private const float Solid = .88f, FromWay = 7f, Widest = 5f;
        /// <summary>
        /// A boulder goes this much of its height into a slope and no further: where it is steeper none lies.
        /// More for a rock that somebody painted there.
        /// </summary>
        private const float Sunk = .35f, SunkPainted = .7f;

        private readonly WorldData world;
        private readonly ForestPath path;
        private readonly float cell;
        private readonly List<Boulder> found = new List<Boulder>();
        private readonly List<Rock> rocks = new List<Rock>();
        private readonly Dictionary<Vector2Int, Boulder[]> squares = new Dictionary<Vector2Int, Boulder[]>();
        private Boulder[] near = Array.Empty<Boulder>();
        // Where the walker stood last, free of all rock.
        private Vector3 stood = new Vector3(float.MaxValue, 0f, 0f);

        /// <param name="cell">What lies round a square of this size is looked up once and kept.</param>
        public Boulders(WorldData world, float cell = 4f)
        {
            this.world = world;
            this.cell = cell;
            path = ForestPath.Of(world);
        }

        internal static float Half(int look) => Math.Max(Sizes[look].x, Sizes[look].z) * .5f * Solid;

        private static int LookOf(long id) => Math.Min(Sizes.Length - 1, (int)(ForestRules.Unit(id, 2) * Sizes.Length));

        /// <summary>Has this spot of the grid a boulder? Not on or beside the way, at a place, or in the water.</summary>
        public static bool At(WorldData world, ForestPath path, long id, float x, float z, out Boulder boulder)
        {
            boulder = default;
            if (Math.Abs(x) > world.WalkRadius || Math.Abs(z) > world.WalkRadius || ForestRules.Unit(id, 1) >= Share) return false;
            if (path != null && path.Distance(x, z) < FromWay || ForestRules.Open(world, path, x, z) < 1f) return false;
            float ground = world.Height(x, z), scale = .8f + .45f * ForestRules.Unit(id, 4);
            if (ground < WorldData.WaterLevel + .1f) return false;
            float yaw = ForestRules.Unit(id, 6) * 360f;
            int look = LookOf(id);
            Vector3 size = Sizes[look] * scale;
            float foot = ForestRules.Foot(world, x, z, yaw, size.x * .5f * Solid, size.z * .5f * Solid);
            if (ground - foot > Sunk * size.y) return false;
            boulder = new Boulder { X = x, Y = foot - .15f * scale, Z = z, Yaw = yaw, Scale = scale, Look = look };
            return true;
        }

        /// <summary>
        /// Is this rock of a brush, or one that fell from a cliff, as big as a boulder? Then it is one of the same
        /// three, as wide as the brush made it. Not on the way or at a place either.
        /// </summary>
        public static bool Painted(WorldData world, ForestPath path, in Rock rock, out Boulder boulder)
        {
            boulder = default;
            if (rock.Sx < KindRules.BigRockMin || ForestRules.Open(world, path, rock.X, rock.Z) < .5f) return false;
            int look = LookOf(ForestRules.SpotId(Grid, Mathf.RoundToInt(rock.X * 8f), Mathf.RoundToInt(rock.Z * 8f)));
            float scale = Mathf.Clamp(rock.Sx / Math.Max(Sizes[look].x, Sizes[look].z), .4f, 4f), yaw = rock.Turn * Mathf.Rad2Deg;
            if (path != null && path.Distance(rock.X, rock.Z) < Half(look) * scale + ForestRules.PathBare) return false;
            Vector3 size = Sizes[look] * scale;
            // Scatter lifts its own boulders by a little of their height; a model stands on its foot.
            float ground = rock.Y - rock.Sy * .12f, foot = ForestRules.Foot(world, rock.X, rock.Z, yaw, size.x * .5f * Solid, size.z * .5f * Solid);
            if (ground - foot > SunkPainted * size.y) return false;
            boulder = new Boulder { X = rock.X, Y = Math.Min(ground, foot) - .06f * scale, Z = rock.Z, Yaw = yaw, Scale = scale, Look = look };
            return true;
        }

        /// <summary>Those of the woods whose middle lies in this square.</summary>
        public void Of(float x0, float z0, float size, List<Boulder> into)
        {
            into.Clear();
            for (int gz = Mathf.FloorToInt(z0 / Apart); gz <= Mathf.FloorToInt((z0 + size) / Apart); gz++)
            for (int gx = Mathf.FloorToInt(x0 / Apart); gx <= Mathf.FloorToInt((x0 + size) / Apart); gx++)
            {
                long id = ForestRules.SpotId(Grid, gx, gz);
                ForestRules.SpotAt(world.Seed, id, gx, gz, Apart, out float x, out float z);
                if (x < x0 || z < z0 || x >= x0 + size || z >= z0 + size) continue;
                if (At(world, path, id, x, z, out Boulder one)) into.Add(one);
            }
        }

        /// <summary>Those of the woods and those of the brushes.</summary>
        public void All(float x0, float z0, float size, List<Boulder> into)
        {
            Of(x0, z0, size, into);
            rocks.Clear();
            Scatter.Rocks(world, x0, z0, size, rocks);
            for (int i = 0; i < rocks.Count; i++)
                if (Painted(world, path, rocks[i], out Boulder one))
                    into.Add(one);
        }

        private void LookRound(float x, float z)
        {
            var square = new Vector2Int(Mathf.FloorToInt(x / cell), Mathf.FloorToInt(z / cell));
            if (squares.TryGetValue(square, out near)) return;
            if (squares.Count > 400) squares.Clear();
            All(square.x * cell - Widest - 1f, square.y * cell - Widest - 1f, cell + 2f * Widest + 2f, found);
            squares[square] = near = found.Count == 0 ? Array.Empty<Boulder>() : found.ToArray();
        }

        /// <summary>Would a thing so wide lie in a boulder here?</summary>
        public bool Covers(float x, float z, float girth)
        {
            LookRound(x, z);
            for (int i = 0; i < near.Length; i++)
                if (Within(near[i], x, z, girth) < 1f)
                    return true;
            return false;
        }

        /// <summary>How far in a boulder a point is, on its own level: 0 the middle, 1 its rim and more outside.</summary>
        public static float Within(in Boulder one, float x, float z, float girth) => Local(one, x, z, girth, out _, out _, out _, out _);

        private static float Local(in Boulder one, float x, float z, float girth, out float lx, out float lz, out float cos, out float sin)
        {
            double turn = one.Yaw * Math.PI / 180;
            cos = (float)Math.Cos(turn);
            sin = (float)Math.Sin(turn);
            float dx = x - one.X, dz = z - one.Z, half = one.Scale * Solid * .5f;
            lx = dx * cos - dz * sin;
            lz = dx * sin + dz * cos;
            float a = lx / (Sizes[one.Look].x * half + girth), b = lz / (Sizes[one.Look].z * half + girth);
            return (float)Math.Sqrt(a * a + b * b);
        }

        /// <summary>
        /// The nearest place beside the boulders for feet at this place: the feet's own when no rock is there.
        /// Asked step by step by one walker: where rocks touch and leave no room, one stays where one stood.
        /// </summary>
        public Vector3 Round(Vector3 feet, float girth)
        {
            LookRound(feet.x, feet.z);
            Vector3 to = feet;
            // Out of one may be into its neighbour.
            bool free = Beside(ref to, girth) || Beside(ref to, girth);
            if (!free)
            {
                float dx = stood.x - feet.x, dz = stood.z - feet.z;
                if (dx * dx + dz * dz < 1f) return new Vector3(stood.x, feet.y, stood.z);
                for (int i = 0; i < 12 && !free; i++) free = Beside(ref to, girth);
            }
            if (free) stood = to;
            return to;
        }

        /// <summary>Out of each boulder in turn; true when the feet were in none.</summary>
        private bool Beside(ref Vector3 feet, float girth)
        {
            bool free = true;
            for (int i = 0; i < near.Length; i++)
            {
                Boulder one = near[i];
                // Over its top, or in a cave under it.
                if (feet.y > one.Y + Sizes[one.Look].y * one.Scale * .9f || feet.y < one.Y - 5f) continue;
                float far = Local(one, feet.x, feet.z, girth, out float lx, out float lz, out float cos, out float sin);
                if (far >= .999f) continue;
                free = false;
                if (far > .001f)
                {
                    lx /= far;
                    lz /= far;
                }
                else lz = Sizes[one.Look].z * one.Scale * Solid * .5f + girth;
                feet.x = one.X + lx * cos + lz * sin;
                feet.z = one.Z - lx * sin + lz * cos;
            }
            return free;
        }
    }
}
