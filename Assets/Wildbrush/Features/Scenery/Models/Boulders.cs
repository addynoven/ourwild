using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>One big boulder of the woods: the tall one of a group of stones.</summary>
    public struct Boulder
    {
        /// <summary>Its foot, which way it is turned in degrees, and its size.</summary>
        public float X, Y, Z, Yaw, Scale;
        /// <summary>0 to 2: BoulderA, BoulderB, BoulderC.</summary>
        public int Look;
    }

    /// <summary>
    /// Where the big boulders stand: for the picture (ForestView draws them) and for whoever walks there, who goes
    /// round them. Nothing of it is saved, it follows from the world alone.
    /// </summary>
    public sealed class Boulders
    {
        /// <summary>The grid the groups of stones stand on, how far apart its spots are and how many have a group.</summary>
        public const int Grid = 46;
        public const float Apart = 27f, Share = .3f;
        /// <summary>The models' width, height and depth (tools/models/plants/rocks.py, SIZES).</summary>
        private static readonly Vector3[] Sizes = { new Vector3(5.6f, 4.05f, 4.3f), new Vector3(4.4f, 5.8f, 3.15f), new Vector3(7.6f, 2.95f, 4.2f) };
        // Round, not a box: this much of its box is rock. And so far off that none lies on the trodden way.
        private const float Solid = .88f, FromWay = 7f, Widest = 5f, Cell = 4f;

        private readonly WorldData world;
        private readonly ForestPath path;
        private readonly List<Boulder> near = new List<Boulder>();
        private int cellX = int.MinValue, cellZ;

        public Boulders(WorldData world)
        {
            this.world = world;
            path = ForestPath.Of(world);
        }

        /// <summary>Has this spot of the grid a boulder? Not on or beside the way, at a place, or in the water.</summary>
        public static bool At(WorldData world, ForestPath path, long id, float x, float z, out Boulder boulder)
        {
            boulder = default;
            if (Math.Abs(x) > world.WalkRadius || Math.Abs(z) > world.WalkRadius || ForestRules.Unit(id, 1) >= Share) return false;
            if (path != null && path.Distance(x, z) < FromWay || ForestRules.Open(world, path, x, z) < 1f) return false;
            float ground = world.Height(x, z), scale = .8f + .45f * ForestRules.Unit(id, 4);
            if (ground < WorldData.WaterLevel + .1f) return false;
            boulder = new Boulder
            {
                X = x, Y = ground - .15f * scale, Z = z, Yaw = ForestRules.Unit(id, 6) * 360f, Scale = scale,
                Look = Math.Min(Sizes.Length - 1, (int)(ForestRules.Unit(id, 2) * Sizes.Length))
            };
            return true;
        }

        /// <summary>Those whose middle lies in this square.</summary>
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

        /// <summary>The nearest place beside the boulders for feet at this place: the feet's own when no rock is there.</summary>
        public Vector3 Round(Vector3 feet, float girth)
        {
            int cx = Mathf.FloorToInt(feet.x / Cell), cz = Mathf.FloorToInt(feet.z / Cell);
            if (cx != cellX || cz != cellZ)
            {
                cellX = cx;
                cellZ = cz;
                Of(cx * Cell - Widest - 1f, cz * Cell - Widest - 1f, Cell + 2f * Widest + 2f, near);
            }
            for (int i = 0; i < near.Count; i++)
            {
                Boulder one = near[i];
                // Over its top, or in a cave under it.
                if (feet.y > one.Y + Sizes[one.Look].y * one.Scale * .9f || feet.y < one.Y - 5f) continue;
                float far = Local(one, feet.x, feet.z, girth, out float lx, out float lz, out float cos, out float sin);
                if (far >= 1f) continue;
                if (far > .001f)
                {
                    lx /= far;
                    lz /= far;
                }
                else lz = Sizes[one.Look].z * one.Scale * Solid * .5f + girth;
                feet.x = one.X + lx * cos + lz * sin;
                feet.z = one.Z - lx * sin + lz * cos;
            }
            return feet;
        }
    }
}
