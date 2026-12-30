using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// The way from one season to the next: the share of autumn, winter and spring on screen (what is left
    /// is summer), going straight to the chosen one in about eight seconds, also when the choice changes on
    /// the way. Season.hlsl lets each spot of the land turn a little before or after its neighbour.
    /// </summary>
    public sealed class SeasonGlide
    {
        public const float Seconds = 8f;

        public float Autumn { get; private set; }
        public float Winter { get; private set; }
        public float Spring { get; private set; }

        /// <summary>At once, as when a world is opened.</summary>
        public void Set(Season season)
        {
            Autumn = season == Season.Autumn ? 1f : 0f;
            Winter = season == Season.Winter ? 1f : 0f;
            Spring = season == Season.Spring ? 1f : 0f;
        }

        public void Tick(Season target, float dt)
        {
            float a = target == Season.Autumn ? 1f : 0f, w = target == Season.Winter ? 1f : 0f,
                s = target == Season.Spring ? 1f : 0f;
            // The share that has furthest to go sets the pace; all of them arrive together.
            float far = Math.Max(Math.Abs(a - Autumn), Math.Max(Math.Abs(w - Winter), Math.Abs(s - Spring)));
            if (far <= 0f) return;
            float part = Math.Min(1f, Math.Max(0f, dt) / Seconds / far);
            Autumn = part >= 1f ? a : Autumn + (a - Autumn) * part;
            Winter = part >= 1f ? w : Winter + (w - Winter) * part;
            Spring = part >= 1f ? s : Spring + (s - Spring) * part;
        }
    }

    /// <summary>What takes a footprint.</summary>
    public enum PrintOn
    {
        Nothing,
        Snow,
        WetSand
    }

    public struct Print
    {
        public float X, Z, Yaw, Born, Size;
        public PrintOn On;
    }

    /// <summary>
    /// The tracks left behind: one print for each step, left and right in turn, the oldest given up for the
    /// newest, all of them filling in again after a while. After the stamps of GroundsJS (CREDITS.md).
    /// </summary>
    public sealed class Trail
    {
        public const int Most = 384;
        /// <summary>Seconds till a print is gone: snow fills it slowly, the sea's edge soon.</summary>
        public const float SnowLasts = 100f, SandLasts = 14f;
        /// <summary>A grown walker's step, and how far each foot lands from the middle, in metres.</summary>
        public const float Stride = .7f, Apart = .11f;

        private struct Walker
        {
            public float X, Z;
            public bool Right;
        }

        private readonly Print[] prints = new Print[Most];
        private readonly Dictionary<object, Walker> walkers = new Dictionary<object, Walker>();
        private int next;

        public int Count { get; private set; }
        /// <summary>Goes up with every new print, so that the picture knows when to be drawn again.</summary>
        public int Changes { get; private set; }
        public Print this[int i] => prints[i];

        public static float Lasts(PrintOn on) => on == PrintOn.Snow ? SnowLasts : SandLasts;

        /// <summary>What someone standing at this height treads on. A deck, a porch or water takes none.</summary>
        public static PrintOn Under(WorldData world, float x, float y, float z)
        {
            float ground = world.Height(x, z);
            if (y > ground + .12f || ground < WorldData.WaterLevel + .03f) return PrintOn.Nothing;
            float shore = world.Coast.Any ? world.Shore(x, z) : -100f;
            // Wet sand by the sea takes prints in every season; snow does not reach down onto it.
            if (shore > -1.8f) return PrintOn.WetSand;
            return world.Season == Season.Winter && ground > WorldData.WaterLevel + .2f ? PrintOn.Snow : PrintOn.Nothing;
        }

        /// <summary>
        /// Where a walker (the player, an animal) stands now. <paramref name="size"/>: 1 for a grown walker,
        /// less for an animal, whose steps and prints are smaller by as much.
        /// </summary>
        public void Step(object who, float x, float z, PrintOn on, float now, float size = 1f)
        {
            if (!walkers.TryGetValue(who, out Walker walker))
            {
                if (walkers.Count > 64) walkers.Clear();
                walkers[who] = new Walker { X = x, Z = z };
                return;
            }
            float dx = x - walker.X, dz = z - walker.Z, far = (float)Math.Sqrt(dx * dx + dz * dz);
            if (far < Stride * size) return;
            walker.X = x;
            walker.Z = z;
            // Put down somewhere else is not a step.
            if (on != PrintOn.Nothing && far < 3f)
            {
                walker.Right = !walker.Right;
                float fx = dx / far, fz = dz / far, side = (walker.Right ? Apart : -Apart) * size;
                prints[next] = new Print
                {
                    // To the right of the way (fx, fz) lies (fz, -fx).
                    X = x + fz * side, Z = z - fx * side, Yaw = (float)Math.Atan2(fx, fz), Born = now, Size = size, On = on
                };
                next = (next + 1) % Most;
                Count = Math.Min(Most, Count + 1);
                Changes++;
            }
            walkers[who] = walker;
        }

        public void Clear()
        {
            walkers.Clear();
            next = Count = 0;
            Changes++;
        }
    }
}
