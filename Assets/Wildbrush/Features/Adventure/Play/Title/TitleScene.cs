using System;
using System.Collections.Generic;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What the title's picture is of. Kept between starts as these numbers.</summary>
    public enum TitleKind { Lake, Woods, Mountains, Coast, Islands, River }

    /// <summary>
    /// The world behind the title and where one looks into it: a kind of picture that is not the last one, made as
    /// one of the adventure's lands or one of god mode's, and of many spots on its heights the one with the most depth.
    /// </summary>
    public static class TitleScene
    {
        private const int Kinds = 6;
        /// <summary>Spots looked at by their heights alone, and how many of the best are then checked for trees.</summary>
        private const int Spots = 160, Finalists = 14;
        /// <summary>Degrees each ray stands from the middle of the picture; the three inner ones are the open middle.</summary>
        private static readonly float[] Rays = { -36f, -24f, -12f, 0f, 12f, 24f, 36f };
        /// <summary>Degrees of the picture above and below its middle.</summary>
        private const float Half = 28f;

        /// <summary>Any kind but the last one; -1 when there is none.</summary>
        public static TitleKind Next(Random random, int last)
        {
            if (last < 0 || last >= Kinds) return (TitleKind)random.Next(Kinds);
            return (TitleKind)((last + 1 + random.Next(Kinds - 1)) % Kinds);
        }

        /// <summary>
        /// The same for a browser or a phone: a small god mode world (its valley has a river), made a piece at a
        /// time, and a look into it from above. When all is done the view is in <paramref name="chosen"/>.
        /// </summary>
        public static IEnumerable<float> Small(TitleKind kind, Random random, Made into, List<TitleView> chosen)
        {
            foreach (float share in WorldMaker.Steps(Code(kind, random), into)) yield return share * .8f;
            foreach (float share in Picking(into.World, kind, random, false, chosen)) yield return .8f + .2f * share;
        }

        private static WorldCode Code(TitleKind kind, Random random)
        {
            WorldKind wanted = kind == TitleKind.Mountains ? WorldKind.Mountains : kind == TitleKind.Coast ? WorldKind.Coast
                : kind == TitleKind.Islands ? WorldKind.Island : kind == TitleKind.Woods ? WorldKind.DeepWoods
                : kind == TitleKind.River ? WorldKind.Valley : WorldKind.Lakes;
            WorldCode code = WorldCode.Of(wanted, random.Next(WorldCode.Seeds));
            code.Season = (CodeSeason)random.Next(4);
            return code;
        }

        /// <summary>
        /// A world nobody has seen for this kind of picture: half the time one of the adventure's lands, which only
        /// they have for a river; woods are god mode's.
        /// </summary>
        public static WorldData Make(TitleKind kind, Random random, out string what)
        {
            bool land = kind == TitleKind.River || kind != TitleKind.Woods && random.Next(2) == 0;
            WorldData world;
            if (land)
            {
                LandKind wanted = kind == TitleKind.Mountains ? LandKind.Mountains : kind == TitleKind.Coast ? LandKind.Coast
                    : kind == TitleKind.Islands ? LandKind.Islands : kind == TitleKind.River ? LandKind.River : LandKind.Valley;
                int seed;
                do seed = random.Next();
                while (BigMaker.LandOf(AdventureMaker.Fold(seed)) != wanted);
                world = AdventureMaker.Whole(seed);
                // An adventure builds these itself; here they stand as something to see.
                foreach (MapPlace p in world.Spots)
                    if (p.Type == PlaceType.Cabin) world.Cabins.Add(new Cabin { X = p.X, Z = p.Z, Yaw = p.Yaw });
                    else if (p.Type == PlaceType.Lighthouse)
                        world.Things.Add(new Thing { Kind = ThingKind.Lighthouse, X = p.X, Z = p.Z, Yaw = p.Yaw, Size = 1f });
                what = wanted + " land";
            }
            else
            {
                WorldCode code = Code(kind, random);
                world = WorldMaker.Make(code);
                what = kind + " " + code;
            }
            if (land) world.Season = (Season)random.Next(4);
            return world;
        }

        /// <summary>The best of many spots: by the heights first, then the few best by what grows there.</summary>
        public static TitleView Pick(WorldData world, TitleKind kind, Random random)
        {
            var chosen = new List<TitleView>(1);
            // A river seen from the bank is a flat strip of water: from above it winds.
            foreach (float _ in Picking(world, kind, random, kind != TitleKind.River, chosen)) { }
            return chosen[0];
        }

        private static IEnumerable<float> Picking(WorldData world, TitleKind kind, Random random, bool onFoot, List<TitleView> into)
        {
            var best = new List<(float score, TitleView view)>(Finalists + 1);
            for (int i = 0; i < Spots; i++)
            {
                if (i % 8 == 7) yield return .5f * i / Spots;
                TitleView view = Any(world, random, onFoot);
                // A big land is built round the eye over the frames only when that is near the middle of the map
                // (WorldView.Tick): from further off all of it would come in one long halt.
                if (world.Big && !NearMiddle(world, view)) continue;
                view.Where(world, out float x, out float y, out float z);
                if (y < Math.Max(world.Height(x, z), WorldData.WaterLevel) + TitleView.Eye - .01f) continue;
                float score = Land(world, view, kind);
                if (best.Count == Finalists && score <= best[Finalists - 1].score) continue;
                if (!TitleView.Free(world, x, y, z)) continue;
                int at = best.FindIndex(b => b.score < score);
                best.Insert(at < 0 ? best.Count : at, (score, view));
                if (best.Count > Finalists) best.RemoveAt(Finalists);
            }
            // Over everything there is always room.
            if (best.Count == 0)
            {
                into.Add(new TitleView { Yaw = (float)random.NextDouble() * 360f, Pitch = 18f, Distance = 100f });
                yield break;
            }
            TitleView chosen = best[0].view;
            float most = float.MinValue;
            var trees = new List<Plant>();
            foreach ((float score, TitleView view) in best)
            {
                yield return .5f;
                float whole = score + Woods(world, view, kind, trees);
                if (whole <= most) continue;
                most = whole;
                chosen = view;
            }
            into.Add(chosen);
        }

        private static TitleView Any(WorldData world, Random random, bool onFoot)
        {
            bool low = onFoot && random.Next(5) < 2;
            float turn = Roll(random, 0f, 6.2832f),
                far = (float)Math.Sqrt(random.NextDouble()) * (world.Big ? Middle : world.WalkRadius * (low ? .85f : .6f));
            return new TitleView
            {
                Low = low, X = (float)Math.Cos(turn) * far, Z = (float)Math.Sin(turn) * far, Yaw = Roll(random, 0f, 360f),
                Pitch = low ? Roll(random, -4f, 4f) : Roll(random, 8f, 20f), Distance = low ? 0f : Roll(random, 35f, 110f)
            };
        }

        /// <summary>Metres from the middle, height and all, within which the eye of a big land's picture stays.</summary>
        private const float Middle = 55f;

        private static bool NearMiddle(WorldData world, in TitleView view)
        {
            float ground = world.Height(view.X, view.Z);
            return view.X * view.X + view.Z * view.Z + ground * ground < Middle * Middle;
        }

        /// <summary>
        /// What the heights alone say of a view, along a few rays: a far ridge or far land, sky, an open middle,
        /// and for the kinds with water how much of it is seen and whether a shore lies beyond.
        /// </summary>
        private static float Land(WorldData world, in TitleView view, TitleKind kind)
        {
            view.Where(world, out float x, out float y, out float z);
            float top = Tan(Half - view.Pitch), bottom = Tan(-Half - view.Pitch), frame = top - bottom;
            float water = 0f, leftWater = 0f, rightWater = 0f, far = 0f, sky = 0f, wall = 0f, middle = 0f, ridge = -90f;
            float lowest = float.MaxValue, highest = float.MinValue;
            int shores = 0;
            foreach (float ray in Rays)
            {
                double yaw = (view.Yaw + ray) * Math.PI / 180;
                float ax = (float)Math.Sin(yaw), az = (float)Math.Cos(yaw), horizon = float.MinValue, near = 0f, wet = 0f;
                bool shore = false;
                for (float d = 3f; d < 500f; d *= 1.22f)
                {
                    float h = world.Height(x + ax * d, z + az * d);
                    bool under = h < WorldData.WaterLevel;
                    float t = (Math.Max(h, WorldData.WaterLevel) - y) / d;
                    if (t <= horizon) continue;
                    // What of the frame this ground covers that nothing nearer does.
                    float share = Math.Max(0f, Math.Min(t, top) - Math.Max(horizon, bottom)) / frame;
                    horizon = t;
                    if (under && d > 12f) wet += share;
                    else if (!under)
                    {
                        if (wet > .01f && d > 40f) shore = true;
                        if (d > 120f)
                        {
                            far += share;
                            ridge = Math.Max(ridge, (float)(Math.Atan(t) * 180 / Math.PI));
                        }
                    }
                    if (d < 25f) near += share;
                }
                water += wet / Rays.Length;
                if (ray < 0f) leftWater += wet;
                else if (ray > 0f) rightWater += wet;
                if (shore) shores++;
                sky += Math.Max(0f, top - Math.Max(horizon, bottom)) / frame / Rays.Length;
                if (near > .65f)
                {
                    if (Math.Abs(ray) <= 12f) middle += 1f / 3f;
                    else wall += 1f / 4f;
                }
                lowest = Math.Min(lowest, horizon);
                highest = Math.Max(highest, horizon);
            }
            float wall01 = Clamp(far / .12f);
            float score = 2f * wall01 + (sky < .18f ? sky / .18f : sky > .6f ? Clamp((.9f - sky) / .3f) : 1f)
                + Clamp((highest - lowest) / .18f) - 4f * middle - wall;
            float banks = shores / (float)Rays.Length;
            switch (kind)
            {
                case TitleKind.Lake: return score + 3f * Clamp(water / .2f) + 3f * banks - (water < .03f ? 6f : 0f);
                case TitleKind.River: return score + 2f * Clamp(water / .1f) + 4f * banks - (water < .02f ? 6f : 0f);
                case TitleKind.Coast:
                    return score + 3f * Clamp(water / .25f) + 2f * Clamp(Math.Abs(leftWater - rightWater) / .5f) - (water < .05f ? 6f : 0f);
                case TitleKind.Islands: return score + 2f * Clamp(water / .25f) + 4f * banks - (water < .05f ? 6f : 0f);
                case TitleKind.Mountains: return score + 4f * Clamp((ridge - 2f) / 9f);
                default: return score + wall01;
            }
        }

        /// <summary>Trees as a frame near by and as depth further off, and none right before the eyes.</summary>
        private static float Woods(WorldData world, in TitleView view, TitleKind kind, List<Plant> trees)
        {
            view.Where(world, out float x, out float y, out float z);
            double yaw = view.Yaw * Math.PI / 180;
            float ahead = (float)Math.Sin(yaw), up = (float)Math.Cos(yaw);
            trees.Clear();
            Scatter.Trees(world, x + ahead * 45f - 55f, z + up * 45f - 55f, 110f, trees);
            int near = 0, blocking = 0, beyond = 0;
            // Twelfths of the picture's width in which near trees stand up into its upper part.
            var walled = new bool[12];
            foreach (Plant tree in trees)
            {
                float dx = tree.X - x, dz = tree.Z - z, d = (float)Math.Sqrt(dx * dx + dz * dz);
                float along = dx * ahead + dz * up;
                // Behind, or out of the picture at the side; a high view looks over what is far below.
                if (along < d * .75f || tree.Y + tree.Height < y - d * Tan(view.Pitch + Half)) continue;
                if (d < 60f && (tree.Y + tree.Height - y) / d > Tan(12f - view.Pitch))
                {
                    double side = Math.Atan2(dx * up - dz * ahead, along) * 180 / Math.PI, half = Math.Atan(tree.Width * .5f / d) * 180 / Math.PI;
                    for (int i = (int)Math.Floor((side - half + 42) / 7); i <= (int)Math.Floor((side + half + 42) / 7); i++)
                        if (i >= 0 && i < walled.Length) walled[i] = true;
                }
                if (d < 14f && along > d * .96f && tree.Y + tree.Height > y - 2f) blocking++;
                else if (d < 28f) near++;
                else beyond++;
            }
            float most = kind == TitleKind.Woods ? 3f : 1.5f;
            int shut = 0;
            foreach (bool one in walled)
                if (one) shut++;
            return (near == 0 ? 0f : near <= 8 ? 1.5f : .5f) + most * Clamp(beyond / 40f) - 3f * Math.Min(blocking, 2)
                - 12f * Math.Max(0f, shut / (float)walled.Length - .4f);
        }

        private static float Tan(float degrees) => (float)Math.Tan(degrees * Math.PI / 180);
        private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        private static float Roll(Random random, float from, float to) => from + (to - from) * (float)random.NextDouble();
    }
}
