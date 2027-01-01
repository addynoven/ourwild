#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // The scene "drive": the old car on the forest road ("road") or by the water ("shore"), its driver in it.
    // Any other word: one of the two, and the other where the map has no room for it.
    public sealed partial class SceneStage
    {
        public const string Drive = "drive";
        private const float DriveFov = 40f, DriveShare = .42f;

        private void StageDrive(string where)
        {
            bool either = where != "road" && where != "shore";
            bool shore = either ? dice.Next(2) == 0 : where == "shore";
            if (TryDrive(shore) || either && TryDrive(!shore)) return;
            throw new InvalidOperationException("no open place for the car");
        }

        private bool TryDrive(bool shore)
        {
            var part = play.Get<CarPart>() ?? throw new InvalidOperationException("no car");
            var land = new CarLand(play);
            var path = ForestPath.Of(World);
            MapPlace home = Home();
            bool lake = Spots.First(World, PlaceType.Lake, out MapPlace water);
            Vector3 middle = shore && lake ? Ground(water.X, water.Z) : Ground(home.X, home.Z);
            float start = Roll(0f, 360f);
            int side = dice.Next(2) == 0 ? -1 : 1;
            // From behind at the side, or from the front at the side; the other if the first finds nothing.
            float first = dice.Next(2) == 0 ? 140f : 40f;
            for (int i = 0; i < 1500; i++)
            {
                Vector3 spot = middle + Way(start + i * 47f) * (12f + i * .2f);
                if (land.Depth(spot.x, spot.z) > -.2f) continue;
                if (!shore && (path == null || path.Distance(spot.x, spot.z) > 1.2f)) continue;
                if (shore && !BesideWater(land, spot)) continue;
                spot = Ground(spot.x, spot.z);
                List<Vector2> trunks = null;
                for (int k = 0; k < 12; k++)
                {
                    float yaw = start + k * 30f;
                    // On the road it stands along it.
                    if (!shore && (path.Distance(spot.x + Way(yaw).x * 5f, spot.z + Way(yaw).z * 5f) > 2f
                        || path.Distance(spot.x - Way(yaw).x * 5f, spot.z - Way(yaw).z * 5f) > 2f)) continue;
                    if (CarRules.Blocked(land, spot.x, spot.z, yaw) > 0 || CarRules.Lean(land, spot.x, spot.z, yaw) > CarRules.Level * .6f) continue;
                    trunks = trunks ?? Trunks(spot, 30f);
                    foreach (float round in new[] { first, 180f - first })
                    {
                        CarCamRules.Picture(spot, yaw, round * side, DriveFov, DriveShare, side, out Vector3 eye, out Vector3 at);
                        if (eye.y < Floor(eye.x, eye.z) + 1f || !WholeSeen(eye, spot, yaw, trunks)) continue;
                        part.StagePose(spot.x, spot.z, yaw);
                        Look(eye, at);
                        Subject = spot + Vector3.up * CarCamRules.High * .5f;
                        SubjectSize = CarCamRules.Long * .5f;
                        Fov = DriveFov;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Water within a few metres to one side.</summary>
        private static bool BesideWater(ICarLand land, Vector3 spot)
        {
            for (int i = 0; i < 12; i++)
            {
                CarRules.Way(i * 30f, out float x, out float z);
                if (land.Depth(spot.x + x * 7f, spot.z + z * 7f) > .1f) return true;
            }
            return false;
        }

        /// <summary>Neither trunk nor ground between the eye and the car's middle and both its ends.</summary>
        private bool WholeSeen(Vector3 eye, Vector3 car, float yaw, List<Vector2> trunks)
        {
            foreach (float along in new[] { -.5f, 0f, .5f })
            {
                Vector3 to = car + Way(yaw) * (along * CarCamRules.Long) + Vector3.up;
                if (!AdRules.Sees(eye, to, trunks, 1.3f)) return false;
                for (float t = .1f; t < .95f; t += .05f)
                {
                    Vector3 p = Vector3.Lerp(eye, to, t);
                    if (p.y < World.Height(p.x, p.z) + .2f) return false;
                }
            }
            return true;
        }
    }
}
#endif
