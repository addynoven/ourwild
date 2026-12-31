using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// How far one sees in the dark. The world's own fog does it (Air.hlsl: 1 - exp(-((d - start) * density)^1.15)),
    /// with a fog that has no colour left: so the dark has a soft edge and nothing pops.
    /// </summary>
    public static class CaveLight
    {
        /// <summary>Bare eyes: about two metres. The lantern: a circle of nine.</summary>
        public const float BareStart = 1f, BareDensity = 1.04f, LanternStart = 4f, LanternDensity = .41f, LanternReach = 9f;

        /// <param name="lantern">0 without, 1 with the lantern in the hand.</param>
        public static float Start(float lantern) => BareStart + (LanternStart - BareStart) * Clamp(lantern);
        public static float Density(float lantern) => BareDensity + (LanternDensity - BareDensity) * Clamp(lantern);

        /// <summary>How much of a thing this far away is left to see, 1 all of it to 0 nothing.</summary>
        public static float Seen(float metres, float lantern)
        {
            float through = Math.Max(metres - Start(lantern), 0f) * Density(lantern);
            return (float)Math.Exp(-Math.Pow(through, 1.15));
        }

        /// <summary>The way in is soft at both ends: 0 at the threshold, 1 where daylight is gone.</summary>
        public static float Shade(float depth)
        {
            depth = Clamp(depth);
            return depth * depth * (3f - 2f * depth);
        }

        public static float Mix(float outside, float inside, float shade) => outside + (inside - outside) * shade;

        private static float Clamp(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }

    /// <summary>What was mined and found in the caves: a mined crystal or vein is back after four days.</summary>
    public sealed class CaveVeins
    {
        public const int Regrow = 4;
        private const byte Version = 1;

        private readonly Dictionary<int, int> mined = new Dictionary<int, int>();
        private readonly HashSet<int> taken = new HashSet<int>();

        public static int Key(int cave, int spot) => cave * 1024 + spot;

        /// <summary>
        /// Pieces from one vein by bare hands. A map has only three to six of iron, and the cabin wants thirty pieces,
        /// with four players twice as many (WholeGameTests counts the days).
        /// </summary>
        public static int Gives(string kind) => kind == "iron" ? 4 : kind == "crystal" ? 2 : 1;

        public bool There(int key, int today) => !mined.TryGetValue(key, out int day) || today - day >= Regrow;
        public void Mine(int key, int today) => mined[key] = today;
        /// <summary>The find of this cave was taken.</summary>
        public bool Taken(int key) => taken.Contains(key);
        public void Take(int key) => taken.Add(key);
        public bool Any => mined.Count > 0 || taken.Count > 0;

        public void Write(BinaryWriter to, int today)
        {
            to.Write(Version);
            var left = new List<KeyValuePair<int, int>>();
            foreach (KeyValuePair<int, int> one in mined)
                if (today - one.Value < Regrow)
                    left.Add(one);
            to.Write(left.Count);
            foreach (KeyValuePair<int, int> one in left)
            {
                to.Write(one.Key);
                to.Write(one.Value);
            }
            to.Write(taken.Count);
            foreach (int key in taken) to.Write(key);
        }

        public void Read(BinaryReader from)
        {
            mined.Clear();
            taken.Clear();
            if (from.ReadByte() != Version) return;
            for (int i = Math.Min(from.ReadInt32(), 100000); i > 0; i--)
            {
                int key = from.ReadInt32();
                mined[key] = from.ReadInt32();
            }
            for (int i = Math.Min(from.ReadInt32(), 100000); i > 0; i--) taken.Add(from.ReadInt32());
        }
    }

    /// <summary>
    /// The hole of a cave as the ground's shader gets it (Holes.hlsl): the middle, half the size, and the turn.
    /// <see cref="Cut"/> is the same sum as the shader's, for the tests.
    /// </summary>
    public struct CaveHole
    {
        public const int Most = 8;
        public float X, Z, HalfX, HalfZ, Cos, Sin;

        public static CaveHole Of(CaveBuilding cave)
        {
            CavePlan plan = cave.Plan;
            float mx = (plan.HoleX0 + plan.HoleX1) * .5f, mz = (plan.HoleZ0 + plan.HoleZ1) * .5f;
            float sin = (float)Math.Sin(cave.Yaw * Math.PI / 180.0), cos = (float)Math.Cos(cave.Yaw * Math.PI / 180.0);
            return new CaveHole
            {
                X = cave.At.x + mx * cos + mz * sin, Z = cave.At.z + mz * cos - mx * sin,
                HalfX = Math.Abs(plan.HoleX1 - plan.HoleX0) * .5f, HalfZ = Math.Abs(plan.HoleZ1 - plan.HoleZ0) * .5f,
                Cos = cos, Sin = sin,
            };
        }

        /// <summary>Is the ground at this point of the world not drawn?</summary>
        public bool Cut(float x, float z)
        {
            float dx = x - X, dz = z - Z;
            return Math.Abs(dx * Cos - dz * Sin) < HalfX && Math.Abs(dx * Sin + dz * Cos) < HalfZ;
        }
    }
}
