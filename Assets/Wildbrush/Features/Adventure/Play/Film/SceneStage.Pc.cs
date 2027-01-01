#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The two places of tools/pcshots.py that no other scene has: woods towards the sun, the cabin from outside.</summary>
    public sealed partial class SceneStage
    {
        public const string Sunward = "pc-sunward", Outside = "pc-cabin";

        private bool StagePc(string stage)
        {
            if (stage == Sunward) StageSunward();
            else if (stage == Outside) StageOutside();
            else return false;
            return true;
        }

        private void StageSunward()
        {
            Vector4 disc = Shader.GetGlobalVector("_SunDisc");
            float to = Mathf.Atan2(disc.x, disc.z) * Mathf.Rad2Deg;
            MapPlace home = Home();
            float start = Roll(0f, 360f);
            Vector3 best = default, ahead = default;
            int most = -1;
            for (int i = 0; i < 160; i++)
            {
                Vector3 eye = Ground(home.X, home.Z) + Way(start + i * 47f) * (60f + i * 1.5f);
                if (World.Height(eye.x, eye.z) < WorldData.WaterLevel + .3f) continue;
                eye = Ground(eye.x, eye.z, 1.6f);
                List<Vector2> trunks = Trunks(eye, 32f);
                foreach (float turn in new[] { -18f, 0f, 18f })
                {
                    Vector3 way = Way(to + turn);
                    if (!AdRules.Sees(eye, eye + way * 14f, trunks, 1.6f) || Tent(eye, eye + way * 9f)) continue;
                    int seen = 0;
                    foreach (Vector2 trunk in trunks)
                        if (Vector2.Dot((trunk - new Vector2(eye.x, eye.z)).normalized, new Vector2(way.x, way.z)) > .8f) seen++;
                    // Some trees, and not a wall of them: the low sun is to come through.
                    if (seen > 10 || seen <= most) continue;
                    most = seen;
                    best = eye;
                    ahead = way;
                }
            }
            if (most < 4) throw new InvalidOperationException("no woods towards the sun on this map");
            Vector3 at = best + ahead * 12f;
            at.y = Floor(at.x, at.z) + 2.4f;
            Look(best, at);
            Fov = 60f;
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
