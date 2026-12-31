using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What kind of water lies round a point, told by its shape. No engine.</summary>
    public static class WaterShape
    {
        private const int Ways = 16;
        private const float Step = 1.5f, Farthest = 72f;
        /// <summary>Narrower than this, and long: a stream. Wider than this on the whole: a big lake.</summary>
        private const float StreamWide = 13f, BigWide = 90f;

        /// <param name="wet">Is there water at x, z?</param>
        /// <param name="shore">Metres to the nearest dry land.</param>
        public static WaterKind Measure(Func<float, float, bool> wet, float x, float z, out float shore)
        {
            var far = new float[Ways];
            shore = Farthest;
            for (int i = 0; i < Ways; i++)
            {
                double a = i * 2 * Math.PI / Ways;
                float dx = (float)Math.Sin(a), dz = (float)Math.Cos(a), s = Step;
                while (s < Farthest && wet(x + dx * s, z + dz * s)) s += Step;
                far[i] = s;
                shore = Math.Min(shore, s);
            }
            float narrow = float.MaxValue, wide = 0f, sum = 0f;
            for (int i = 0; i < Ways / 2; i++)
            {
                float across = far[i] + far[i + Ways / 2];
                narrow = Math.Min(narrow, across);
                wide = Math.Max(wide, across);
                sum += across;
            }
            if (narrow < StreamWide && wide > narrow * 2.5f) return WaterKind.Stream;
            return sum / (Ways / 2) > BigWide ? WaterKind.BigLake : WaterKind.SmallLake;
        }
    }

    /// <summary>All water one can fish in: the lakes, the streams and the sea of the land, and the lakes in the caves.</summary>
    internal sealed class Waters
    {
        /// <summary>By the look of a cave's place (docs/adventure-code.md, section 4).</summary>
        private static readonly string[] cavePlans = { "PlanCaveSmall", "PlanCaveWater", "PlanCaveDeep" };
        private const float BigLakeRadius = 50f, LeastDepth = .12f;

        private struct Pool
        {
            public PlanBuilding Frame;
            public float X0, X1, Z0, Z1, Y;
        }

        private readonly AdventurePlay play;
        private readonly List<Pool> pools = new List<Pool>();
        private readonly Func<float, float, bool> wet;

        public Waters(AdventurePlay play)
        {
            this.play = play;
            wet = (x, z) => At(x, z, out _);
            foreach (MapPlace cave in Spots.Of(play.World, PlaceType.Cave))
            {
                Plan plan = cave.Look >= 0 && cave.Look < cavePlans.Length ? Plan.Load(cavePlans[cave.Look]) : null;
                if (plan == null || !plan.All.TryGetValue("water", out object found) || !(found is Dictionary<string, object> water)) continue;
                pools.Add(new Pool
                {
                    Frame = new PlanBuilding(new Vector3(cave.X, play.World.Height(cave.X, cave.Z), cave.Z), cave.Yaw),
                    X0 = Plan.Number(water, "x0"), X1 = Plan.Number(water, "x1"), Z0 = Plan.Number(water, "z0"), Z1 = Plan.Number(water, "z1"),
                    Y = Plan.Number(water, "y")
                });
            }
        }

        public bool InCave => play.Get<ICaves>()?.Inside ?? false;

        /// <summary>Is there water here, and how high does it stand?</summary>
        public bool At(float x, float z, out float level)
        {
            level = WorldData.WaterLevel;
            if (!InCave) return play.World.Height(x, z) < WorldData.WaterLevel - LeastDepth;
            foreach (Pool pool in pools)
            {
                Vector3 p = pool.Frame.In(new Vector3(x, 0f, z));
                if (p.x < pool.X0 || p.x > pool.X1 || p.z < pool.Z0 || p.z > pool.Z1) continue;
                level = pool.Frame.At.y + pool.Y;
                return true;
            }
            return false;
        }

        /// <summary>The surface with its waves, for what floats.</summary>
        public float Surface(float x, float z, float level) =>
            InCave ? level : level + SeaSurface.Height(play.World.Coast, x, z, Time.time);

        /// <summary>The nearest water on this line, looked for from <paramref name="wanted"/> inwards, then outwards.</summary>
        public bool Along(Vector3 from, Vector3 ahead, float wanted, float least, float most, out Vector3 at)
        {
            for (float s = wanted; s >= least; s -= .5f)
                if (Hit(from + ahead * s, out at))
                    return true;
            for (float s = wanted; s <= most; s += .5f)
                if (Hit(from + ahead * s, out at))
                    return true;
            at = default;
            return false;
        }

        private bool Hit(Vector3 spot, out Vector3 at)
        {
            bool there = At(spot.x, spot.z, out float level);
            at = new Vector3(spot.x, level, spot.z);
            return there;
        }

        /// <summary>Where the water ends on the way back to the angler, metres from them.</summary>
        public float Edge(Vector3 from, Vector3 ahead, float far)
        {
            float edge = far;
            for (float s = far; s > .8f; s -= .4f)
            {
                if (!At(from.x + ahead.x * s, from.z + ahead.z * s, out _)) break;
                edge = s;
            }
            return edge;
        }

        /// <summary>The water at this point as a fish knows it. Some hundred questions: once a cast.</summary>
        public void Read(Vector3 at, ref Cast cast)
        {
            WaterKind shape = WaterShape.Measure(wet, at.x, at.z, out float shore);
            float deep = InCave ? 1.5f : WorldData.WaterLevel - play.World.Height(at.x, at.z);
            cast.Depth = Mathf.Clamp01(Mathf.Max(deep / 3f, (shore - 2f) / 22f));
            if (InCave) cast.Water = WaterKind.CaveLake;
            else if (Spots.Nearest(play.World, PlaceType.Lake, at.x, at.z, out MapPlace lake, out float far) && far < lake.Radius * 1.3f)
                cast.Water = lake.Radius >= BigLakeRadius ? WaterKind.BigLake : WaterKind.SmallLake;
            else cast.Water = shape;
            cast.Reeds = !InCave && (shore < 5f || (play.Get<IPlants>()?.Nearest("reed", at, 8f, out _) ?? false));
        }
    }
}
