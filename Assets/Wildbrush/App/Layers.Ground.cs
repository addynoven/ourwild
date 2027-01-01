#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    // Where the ground is under what a picture shows: what is ground, what stands on it, what lies under it.
    internal sealed partial class Layers
    {
        /// <summary>The height of land or water (indoors: of the cabin's floor), kept a metre apart round the eye.</summary>
        private sealed class Ground
        {
            private const int Half = 256, Side = Half * 2 + 2;
            private readonly float[] kept = new float[Side * Side];
            private readonly bool[] known = new bool[Side * Side];
            private readonly WorldData world;
            private readonly float x0, z0;
            private readonly bool indoors;
            private readonly Vector2 house;
            private readonly float floor;

            public Ground(StudioScreen studio, Vector3 eye)
            {
                world = studio.World;
                x0 = Mathf.Floor(eye.x) - Half;
                z0 = Mathf.Floor(eye.z) - Half;
                if (studio.Walker == null || !studio.Walker.Indoors) return;
                float near = float.MaxValue;
                foreach (Cabin cabin in world.Cabins)
                {
                    float far = new Vector2(cabin.X - eye.x, cabin.Z - eye.z).sqrMagnitude;
                    if (far >= near) continue;
                    near = far;
                    indoors = true;
                    house = new Vector2(cabin.X, cabin.Z);
                    floor = CabinPlan.Base(world, cabin);
                }
            }

            /// <summary>Metres the point is over the ground; not a number far from the eye.</summary>
            public float Over(Vector3 p)
            {
                if (indoors && (new Vector2(p.x, p.z) - house).sqrMagnitude < 36f) return p.y - floor;
                float x = p.x - x0, z = p.z - z0;
                if (!(x >= 0f && z >= 0f && x < Side - 1 && z < Side - 1)) return float.NaN;
                int i = (int)x, k = (int)z;
                return p.y - Mathf.Lerp(Mathf.Lerp(At(i, k), At(i + 1, k), x - i), Mathf.Lerp(At(i, k + 1), At(i + 1, k + 1), x - i), z - k);
            }

            private float At(int i, int k)
            {
                int n = k * Side + i;
                if (!known[n])
                {
                    kept[n] = Mathf.Max(world.Height(x0 + i, z0 + k), WorldData.WaterLevel);
                    known[n] = true;
                }
                return kept[n];
            }
        }

        /// <summary>From a pixel and its distance to the place in the world. Row 0 is the bottom one.</summary>
        private readonly struct Sight
        {
            public readonly Vector3 Eye;
            public readonly Quaternion Look;
            public readonly float Shift, Across, Tall;
            private readonly int width, height;
            private readonly Vector3 right, up, ahead;

            public Sight(Vector3 eye, Quaternion look, float shift, float across, float tall, int width, int height)
            {
                Eye = eye;
                Look = look;
                Shift = shift;
                Across = across;
                Tall = tall;
                this.width = width;
                this.height = height;
                right = look * Vector3.right;
                up = look * Vector3.up;
                ahead = look * Vector3.forward;
            }

            /// <summary>For a picture of this size of the same view.</summary>
            public Sight Sized(int w, int h) => new Sight(Eye, Look, Shift, Across, Tall, w, h);

            public Vector3 At(int pixel, float distance)
            {
                float x = Shift - Across + 2f * Across * (pixel % width + .5f) / width;
                // Whole rows: the division must round down.
                float y = -Tall + 2f * Tall * (pixel / width + .5f) / height;
                return Eye + (right * x + up * y + ahead) * distance;
            }
        }

        /// <summary>
        /// Into the picture cut at the band's start goes, where something nearer hid the band, the ground of the
        /// picture cut nearer; and what is seen there through the clipped ground, lower than it, is nothing.
        /// </summary>
        private static void GoOn(Ground ground, Sight sight, float[] full, float from,
            Color32[] behind, float[] behindDistance, Color32[] nearer, float[] nearerDistance)
        {
            for (int i = 0; i < behind.Length; i++)
            {
                // What the full picture shows of the band stays as it is: the lake, whatever.
                if (full[i] >= from) continue;
                float d = nearerDistance[i];
                if (d < from)
                {
                    float over = ground.Over(sight.At(i, d));
                    if (over <= LayerRules.Low && over >= -Under(d))
                    {
                        behind[i] = nearer[i];
                        behindDistance[i] = d;
                        continue;
                    }
                }
                d = behindDistance[i];
                if (d < LayerRules.Sky * .5f && ground.Over(sight.At(i, d)) < -Under(d)) behindDistance[i] = LayerRules.Sky;
            }
        }

        /// <summary>How far under the kept heights the drawn land may lie: its far parts are coarse.</summary>
        private static float Under(float distance) => .2f + .01f * distance;

        private static List<float> Stands(Ground ground, Sight sight, float[] distance)
        {
            var found = new List<float>();
            for (int i = 0; i < distance.Length; i += 31)
                if (distance[i] < LayerRules.Sky * .5f && ground.Over(sight.At(i, distance[i])) > LayerRules.Standing)
                    found.Add(distance[i]);
            return found;
        }

        private static bool[] Level(Ground ground, Sight sight, float[] distance, int width, int height)
        {
            Sight small = sight.Sized(width, height);
            var level = new bool[distance.Length];
            for (int i = 0; i < distance.Length; i++)
            {
                if (distance[i] >= LayerRules.Sky * .5f) continue;
                float over = ground.Over(small.At(i, distance[i]));
                level[i] = over <= LayerRules.Low && over >= -Under(distance[i]);
            }
            return level;
        }

        /// <summary>The distances along the view of the trunks and houses that are in it.</summary>
        private List<float> Trunks(Sight sight)
        {
            const float reach = 160f;
            var found = new List<float>();
            var plants = new List<Plant>();
            Scatter.Trees(studio.World, sight.Eye.x - reach, sight.Eye.z - reach, reach * 2f, plants);
            Quaternion back = Quaternion.Inverse(sight.Look);
            bool Seen(float x, float z, out float distance)
            {
                Vector3 v = back * new Vector3(x - sight.Eye.x, 0f, z - sight.Eye.z);
                distance = v.z;
                return v.z > 1f && Mathf.Abs(v.x / v.z - sight.Shift) < sight.Across * 1.05f;
            }
            foreach (Plant tree in plants)
                if (!studio.World.Felled.Contains(tree.Id) && Seen(tree.X, tree.Z, out float at))
                    found.Add(at);
            // A house is wide: all of its depth counts.
            foreach (Cabin cabin in studio.World.Cabins)
                if (Seen(cabin.X, cabin.Z, out float at))
                    for (float d = -4f; d <= 4f; d += 2f) found.Add(at + d);
            return found;
        }
    }
}
#endif
