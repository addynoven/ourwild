#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The two places of tools/pcshots.py that no other scene has: woods towards the sun, the cabin from outside.</summary>
    public sealed partial class SceneStage
    {
        public const string Sunward = "pc-sunward", Outside = "pc-cabin", River = "pc-river";

        private bool StagePc(string stage, string stageArg)
        {
            if (stage == Outside)
            {
                StageOutside();
                // "dark": with the lamps and the stove out.
                if (stageArg == "dark") play.Get<CabinHome>()?.StageLights(stageArg);
            }
            else if (stage == River) StageRiver();
            else return false;
            return true;
        }

        // The pines of the sunset picture: metres off and degrees right of the middle. The sun stands 25 left.
        private static readonly Vector2[] Pines =
        {
            new Vector2(6.5f, -43f), new Vector2(8f, 41f), new Vector2(12f, -11f), new Vector2(14f, 21f),
            new Vector2(20f, -37f), new Vector2(21f, 5f), new Vector2(23f, 32f),
            new Vector2(38f, -44f), new Vector2(42f, -17f), new Vector2(40f, -3f), new Vector2(39f, 15f), new Vector2(44f, 27f), new Vector2(41f, 46f),
            new Vector2(78f, -46f), new Vector2(82f, -34f), new Vector2(80f, -19f), new Vector2(84f, -9f), new Vector2(79f, 1f),
            new Vector2(83f, 9f), new Vector2(77f, 21f), new Vector2(81f, 34f), new Vector2(80f, 44f)
        };

        /// <summary>
        /// On a rise with the land falling away towards the low sun. The wood's own trees ahead are taken out and
        /// pines set by hand, so that the sky shows between the trunks; behind and beside, the wood stays.
        /// <paramref name="arg"/>: which of the best rises, from 0.
        /// </summary>
        private void StageSunward(string arg)
        {
            Vector4 disc = Shader.GetGlobalVector("_SunDisc");
            // "rank", "rank:yaw" (look that way) or "rank:yaw:hour": the rise that yaw would pick, then turned so that
            // the sun of that hour stands just left of the middle.
            string[] asked = (arg ?? "").Split(':');
            float yaw = asked.Length > 1 ? float.Parse(asked[1], System.Globalization.CultureInfo.InvariantCulture)
                : Mathf.Atan2(disc.x, disc.z) * Mathf.Rad2Deg + 25f;
            Vector3 ahead = Way(yaw);
            MapPlace home = Home();
            var boulders = new Boulders(World);
            var found = new List<(float worth, Vector3 eye)>();
            for (int i = 0; i < 900; i++)
            {
                Vector3 eye = Ground(home.X, home.Z) + Way(i * 47f) * (15f + i * .18f);
                if (World.Height(eye.x, eye.z) < WorldData.WaterLevel + .4f || Tent(eye, eye + ahead * 9f)) continue;
                eye = Ground(eye.x, eye.z, 1.9f);
                bool rock = false;
                foreach (float turn in new[] { -40f, -20f, 0f, 20f, 40f })
                    for (float far = 1f; far < 16f; far += 1.5f)
                    {
                        Vector3 p = eye + Way(yaw + turn) * far;
                        rock |= boulders.Covers(p.x, p.z, .4f);
                    }
                if (rock) continue;
                // How high the land stands in the view, and how much water lies in it.
                float high = 0f, water = 0f;
                for (int k = -3; k <= 3; k++)
                {
                    Vector3 way = Way(yaw + k * 13f);
                    float most = -30f;
                    for (float far = 6f; far < 220f; far += 5f)
                    {
                        float h = World.Height(eye.x + way.x * far, eye.z + way.z * far);
                        if (h < WorldData.WaterLevel && far < 90f) water += .02f;
                        most = Mathf.Max(most, Mathf.Atan2(h - eye.y, far) * Mathf.Rad2Deg);
                    }
                    high += most / 7f;
                }
                found.Add((water - high, eye));
            }
            if (found.Count == 0) throw new InvalidOperationException("no rise on this map");
            found.Sort((a, b) => b.worth.CompareTo(a.worth));
            int.TryParse(asked[0], out int rank);
            var taken = new List<Vector3>();
            foreach (var one in found)
            {
                if (taken.Exists(t => (t - one.eye).sqrMagnitude < 30f * 30f)) continue;
                taken.Add(one.eye);
                if (taken.Count > rank) break;
            }
            Vector3 best = taken[taken.Count - 1];
            if (asked.Length > 2)
            {
                // The job's hour has not reached the sky yet: the sun's way is worked out as Atmosphere does.
                float hour = float.Parse(asked[2], System.Globalization.CultureInfo.InvariantCulture);
                yaw = -23f + (hour - DayClock.Start) * 15f + 18f;
                ahead = Way(yaw);
            }
            Debug.Log($"pc sunward: rise {rank} at {best}, view yaw {yaw:0}");

            var mine = new List<Plant>();
            long id = 1000;
            foreach (Vector2 pine in Pines)
            {
                Vector3 p = best + Way(yaw + pine.y) * pine.x;
                // A grown pine of the usual shapes: none broken, fallen or thin.
                do id++;
                while (ForestRules.Unit(id, 1) < .05f || ForestRules.Unit(id, 3) < .75f);
                var tree = Plant.At(PlantKind.Pine, 0, p.x, World.Height(p.x, p.z) - .3f, p.z, 6f, pine.x < 30f ? 19f : 15f);
                tree.Id = id;
                mine.Add(tree);
            }
            // Behind them the far woods: slim pines in clumps, layer behind layer, which the mist makes pale.
            var dice = new System.Random(7);
            float Roll01() => (float)dice.NextDouble();
            foreach ((float from, float to, int clumps) in new[] { (40f, 58f, 15), (65f, 92f, 34), (108f, 152f, 56), (195f, 250f, 55) })
                for (int k = 0; k < clumps; k++)
                {
                    // Spread over the view, each clump its own few.
                    float turn = Mathf.Lerp(-56f, 56f, (k + Roll01()) / clumps), far = Mathf.Lerp(from, to, Roll01());
                    Vector3 middle = best + Way(yaw + turn) * far;
                    for (int n = 2 + dice.Next(5); n > 0; n--)
                    {
                        Vector3 p = middle + new Vector3(Roll01() - .5f, 0f, Roll01() - .5f) * 11f;
                        if (Vector3.Distance(p, best) < 38f) continue;
                        // Slim shapes, and one in three a full grown pine that stands over the hill line. Where
                        // water lies they stand in it: the mist has their feet.
                        bool grown = dice.Next(3) == 0;
                        do id++;
                        while (ForestRules.Unit(id, 1) < .05f || (ForestRules.Unit(id, 3) >= .1f) != grown);
                        var tree = Plant.At(PlantKind.Pine, 0, p.x, Floor(p.x, p.z) - .3f, p.z, 5f, grown ? 20f : 16f);
                        tree.Id = id;
                        mine.Add(tree);
                    }
                }
            ForestView.Staged = (x0, z0, size, plants) =>
            {
                plants.RemoveAll(p =>
                {
                    var off = new Vector3(p.X - best.x, 0f, p.Z - best.z);
                    return off.magnitude < 7f || off.magnitude < 45f && Vector3.Angle(off, ahead) < 58f;
                });
                foreach (Plant tree in mine)
                    if (tree.X >= x0 && tree.X < x0 + size && tree.Z >= z0 && tree.Z < z0 + size) plants.Add(tree);
            };
            play.Land?.Touch(Area.Around(best.x, best.z, 270f));
            Look(best, best + ahead * 12f + Vector3.up * 2.9f);
            Fov = 60f;
        }

        /// <summary>A shore in front and a narrow water with the most pines on its other side.</summary>
        private void StageRiver()
        {
            var plants = new List<Plant>();
            Vector3 best = default, ahead = default;
            float most = 0f;
            foreach (MapPlace lake in Spots.Of(World, PlaceType.Lake))
                for (int k = 0; k < 48; k++)
                {
                    Vector3 way = Way(k * 7.5f);
                    for (float far = 3f; far < 130f; far += .75f)
                    {
                        float x = lake.X + way.x * far, z = lake.Z + way.z * far;
                        if (World.Height(x, z) < WorldData.WaterLevel + .12f) continue;
                        var eye = new Vector3(x, World.Height(x, z) + 1.9f, z) + way * 3f;
                        Vector3 in_ = -way;
                        // Across the water to the first land on the other side.
                        float across = 0f;
                        for (float past = 8f; past < 70f; past += 2f)
                            if (World.Height(x + in_.x * past, z + in_.z * past) > WorldData.WaterLevel + .15f)
                            {
                                across = past;
                                break;
                            }
                        if (across < 12f || Tent(eye, eye + in_ * 10f)) break;
                        var there = new Vector2(x + in_.x * (across + 12f), z + in_.z * (across + 12f));
                        plants.Clear();
                        Scatter.Trees(World, there.x - 30f, there.y - 30f, 60f, plants);
                        int pines = 0;
                        foreach (Plant tree in plants)
                            if (tree.Look < Planting.PineLooks) pines++;
                        float worth = pines / (20f + across);
                        if (worth <= most) break;
                        most = worth;
                        best = eye;
                        ahead = in_;
                        break;
                    }
                }
            if (most <= 0f) throw new InvalidOperationException("no narrow water on this map");
            Vector3 at = best + ahead * 24f;
            at.y = WorldData.WaterLevel + 1.6f;
            Look(best, at);
            Fov = 62f;
        }

        private void StageOutside()
        {
            MapPlace home = Home();
            Vector3 house = Ground(home.X, home.Z);
            List<Vector2> trunks = Trunks(house, 30f);
            foreach (float far in new[] { 13f, 16f, 11f, 19f })
            foreach (float turn in new[] { 35f, -35f, 60f, -60f, 10f, 110f, -110f, 150f, -150f, 180f })
            {
                Vector3 eye = house + Way(home.Yaw + turn) * far;
                if (World.Height(eye.x, eye.z) < WorldData.WaterLevel + .2f) continue;
                eye = Ground(eye.x, eye.z, 1.7f);
                Vector3 near = eye + (house - eye).normalized * (far - 6f);
                if (!AdRules.Sees(eye, near, trunks, 1.2f)) continue;
                Look(eye, house + Vector3.up * 2f);
                Of(house + Vector3.up * 2f, 4f);
                Fov = 55f;
                return;
            }
            throw new InvalidOperationException("no clear view of the cabin");
        }
    }
}
#endif
