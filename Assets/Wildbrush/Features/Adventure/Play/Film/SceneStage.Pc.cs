#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The two places of tools/pcshots.py that no other scene has: woods towards the sun, the cabin from outside.</summary>
    public sealed partial class SceneStage
    {
        public const string Sunward = "pc-sunward", Outside = "pc-cabin", River = "pc-river";

        private bool StagePc(string stage)
        {
            if (stage == Sunward) StageSunward();
            else if (stage == Outside) StageOutside();
            else if (stage == River) StageRiver();
            else return false;
            return true;
        }

        /// <summary>
        /// Inside a pine wood, the low sun off to one side so that both lights are in the picture: 8 to 14 pines
        /// ahead within 30 m, the nearest 4 to 8 m off, and no leaf tree among them.
        /// </summary>
        private void StageSunward()
        {
            Vector4 disc = Shader.GetGlobalVector("_SunDisc");
            float to = Mathf.Atan2(disc.x, disc.z) * Mathf.Rad2Deg;
            MapPlace home = Home();
            float start = Roll(0f, 360f);
            Vector3 best = default, ahead = default;
            int most = int.MaxValue;
            var plants = new List<Plant>();
            for (int i = 0; i < 600; i++)
            {
                Vector3 eye = Ground(home.X, home.Z) + Way(start + i * 47f) * (40f + i * .6f);
                if (World.Height(eye.x, eye.z) < WorldData.WaterLevel + .3f) continue;
                eye = Ground(eye.x, eye.z, 1.6f);
                plants.Clear();
                Scatter.Trees(World, eye.x - 32f, eye.z - 32f, 64f, plants);
                foreach (float turn in new[] { 32f, -32f })
                {
                    Vector3 way = Way(to + turn);
                    if (Tent(eye, eye + way * 9f)) continue;
                    int pines = 0, leaves = 0;
                    float nearest = float.MaxValue;
                    foreach (Plant tree in plants)
                    {
                        var off = new Vector2(tree.X - eye.x, tree.Z - eye.z);
                        float far = off.magnitude;
                        // Nothing stands in the lens.
                        if (far < 3.5f) nearest = 0f;
                        if (far > 30f || Vector2.Dot(off / Mathf.Max(far, .01f), new Vector2(way.x, way.z)) < .7f) continue;
                        if (tree.Look >= Planting.PineLooks) leaves++;
                        else pines++;
                        nearest = Mathf.Min(nearest, far);
                    }
                    if (nearest < 4f || nearest > 8f || pines < 6) continue;
                    int off_ = Mathf.Abs(pines - 11) + leaves * 3;
                    if (off_ >= most) continue;
                    most = off_;
                    best = eye;
                    ahead = way;
                }
            }
            if (most == int.MaxValue) throw new InvalidOperationException("no pine wood on this map");
            Vector3 at = best + ahead * 12f;
            at.y = Floor(at.x, at.z) + 2.6f;
            Look(best, at);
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
