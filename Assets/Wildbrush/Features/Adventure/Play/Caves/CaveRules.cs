using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The light in a cave, the same sums as Cave.hlsl. Nothing of the frame is darkened: each point under the hill
    /// loses the day by how far in it lies and keeps a cool dimness that is never black. The lantern, crystals,
    /// glow caps and the water add their own light to that, and a dark blue haze takes what is far.
    /// </summary>
    public static class CaveLight
    {
        /// <summary>
        /// Daylight falls off over ten metres from the threshold. The lantern is seen to about nine: its light ends
        /// softly at twelve.
        /// </summary>
        public const float Fall = 10f, LanternReach = 9f, LanternThrow = 12f, LanternStrength = 1.9f;
        /// <summary>How much further the lantern throws its light in the hall of the lake.</summary>
        public const float OverWater = 1.6f;
        /// <summary>
        /// What stays of a thing's day brightness where no daylight comes (a little less at the far end), the
        /// brightness of the cave's air and how thick it is a metre.
        /// </summary>
        public const float Gloom = .27f, FarGloom = .65f, FarAfter = 40f, Air = .035f, AirThick = .028f;

        /// <summary>How much of the day is gone this many metres into the hill, 0 to 1.</summary>
        public static float Gone(float into) => Shade(into / Fall);

        /// <summary>The dimness that stays this far in.</summary>
        public static float Dim(float into) => Gloom * (1f + (FarGloom - 1f) * Clamp(into / FarAfter));

        /// <summary>What the lantern adds on a wall this far from it (Light.hlsl: SpotGlow, then SoftLight).</summary>
        public static float Lantern(float metres)
        {
            float fall = Clamp(1f - metres / LanternThrow), most = LanternStrength * fall * fall;
            return 1.33f * (1f - (float)Math.Exp(-most / 1.33f));
        }

        /// <summary>How much of a thing this far away is left in the cave's air, 1 all of it.</summary>
        public static float Seen(float metres) => (float)Math.Exp(-Math.Max(metres, 0f) * AirThick);

        /// <summary>
        /// How bright a wall is, 1 as by day: <paramref name="into"/> metres into the hill and
        /// <paramref name="away"/> metres from the walker, who holds the lantern (1) or not (0).
        /// </summary>
        public static float Bright(float into, float away, float lantern)
        {
            float seen = Seen(away), own = (Dim(into) + Lantern(away) * Clamp(lantern)) * seen + Air * (1f - seen);
            return Mix(1f, own, Gone(into));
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
