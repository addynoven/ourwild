using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    public enum Layer
    {
        Raise,
        Water,
        Forest,
        Meadow,
        Rocks
    }

    public struct Cabin
    {
        public float X, Z, Yaw; // yaw in degrees
    }

    /// <summary>Where and how the walker was when they last went back to painting.</summary>
    public struct Departure
    {
        public float X, Y, Z, Yaw, Pitch;
        public bool Flying;
    }

    /// <summary>
    /// The painted world: a grid of one metre cells, a list of cabins and a seed. No Unity types, so
    /// it can be tested and saved.
    /// </summary>
    public sealed class WorldData : ILand
    {
        public const int Size = 384;           // cells each way
        public const float Half = Size / 2f;   // the grid runs from -Half to +Half
        public const float WalkRadius = 165f;  // about two minutes on foot across
        public const float WaterLevel = -.78f, Bed = -1.7f;
        public const int Layers = 5;

        /// <summary>Raise is in quarter metres; the others 0 to 255.</summary>
        public readonly byte[][] Maps = new byte[Layers][];
        public readonly List<Cabin> Cabins = new List<Cabin>();
        public int Seed;
        /// <summary>Not part of the painting: undo leaves it alone and <see cref="SameAs"/> ignores it.</summary>
        public Departure? Left;
        /// <summary>The time of day, 0 to 24, and whether the clock stands.</summary>
        public float Hour = DayClock.Start;
        public bool Stopped;

        public WorldData(int seed)
        {
            Seed = seed;
            for (int i = 0; i < Layers; i++) Maps[i] = new byte[Size * Size];
        }

        public static int Cell(int x, int z) => z * Size + x;

        /// <summary>A layer at a point, blended between cells, 0 to 255.</summary>
        public float Sample(Layer layer, float x, float z)
        {
            float gx = x + Half - .5f, gz = z + Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            byte[] map = Maps[(int)layer];
            float At(int a, int b) => a < 0 || b < 0 || a >= Size || b >= Size ? 0f : map[Cell(a, b)];
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return near + (far - near) * fz;
        }

        /// <summary>The meadow before anyone painted on it: gentle, never below the water.</summary>
        public float Base(float x, float z)
        {
            float ox = (Seed % 97) * 13.1f, oz = (Seed % 89) * 7.7f;
            float h = .1f + Noise.Value(x * .045f + ox, z * .045f + oz) * 1.3f + Noise.Value(x * .13f + oz, z * .13f + ox) * .35f;
            float r = (float)Math.Sqrt(x * x + z * z);
            // Past the walking ground the land rises into wooded hills.
            h += Noise.Smooth(WalkRadius + 5, WalkRadius + 110, r) * (7f + 9f * Noise.Value(x * .02f + ox, z * .02f));
            return h;
        }

        public float Height(float x, float z)
        {
            float h = Base(x, z) + Sample(Layer.Raise, x, z) * .25f;
            // The banks wander a little, so a straight drag does not leave a ruled edge.
            float wx = x + (Noise.Value(x * .16f, z * .16f) - .5f) * 4.5f, wz = z + (Noise.Value(z * .16f + 40f, x * .16f) - .5f) * 4.5f;
            float water = Sample(Layer.Water, wx, wz) / 255f;
            if (water <= 0f) return h;
            return h + (Bed - h) * Noise.Smooth(.12f, .75f, water);
        }

        public bool Underwater(float x, float z) => Height(x, z) < WaterLevel;

        public WorldData Clone()
        {
            var copy = new WorldData(Seed);
            for (int i = 0; i < Layers; i++) Array.Copy(Maps[i], copy.Maps[i], Maps[i].Length);
            copy.Cabins.AddRange(Cabins);
            copy.Left = Left;
            copy.Hour = Hour;
            copy.Stopped = Stopped;
            return copy;
        }

        public bool SameAs(WorldData other)
        {
            if (Seed != other.Seed || Cabins.Count != other.Cabins.Count) return false;
            for (int i = 0; i < Cabins.Count; i++)
                if (!Cabins[i].Equals(other.Cabins[i]))
                    return false;
            for (int i = 0; i < Layers; i++)
                if (!((ReadOnlySpan<byte>)Maps[i]).SequenceEqual(other.Maps[i]))
                    return false;
            return true;
        }
    }
}
