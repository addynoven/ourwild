using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>Circles a point of the land; turning and zooming ease towards where you asked to be.</summary>
    public sealed class OrbitCamera
    {
        public const float Field = 46f;
        public readonly Camera Camera;
        public Vector3 Target;
        private float yaw, pitch = 19f, distance = 58f;
        private float shownYaw, shownPitch = 19f, shownDistance = 58f;
        private Vector3 shownTarget;

        public float Distance => shownDistance;
        public float Yaw => shownYaw;

        public OrbitCamera(Camera camera) => Camera = camera;

        public void Turn(Vector2 pixels)
        {
            yaw += pixels.x * .25f;
            pitch = Mathf.Clamp(pitch - pixels.y * .2f, 12f, 86f);
        }

        public void Zoom(float notches) => distance = Mathf.Clamp(distance * Mathf.Pow(.88f, notches), 16f, 260f);

        /// <summary>Slide over the land. <paramref name="by"/> is in screen directions.</summary>
        public void Pan(Vector2 by)
        {
            Target += Quaternion.Euler(0, yaw, 0) * new Vector3(by.x, 0, by.y) * (distance * .0015f);
            Target = Vector3.ClampMagnitude(new Vector3(Target.x, 0, Target.z), WorldData.WalkRadius);
        }

        /// <summary>Jump there at once (used to set up pictures).</summary>
        public void Place(float newYaw, float newPitch, float newDistance, Vector3 newTarget)
        {
            yaw = shownYaw = newYaw;
            pitch = shownPitch = newPitch;
            distance = shownDistance = newDistance;
            Target = shownTarget = newTarget;
        }

        public void Tick(float dt)
        {
            float ease = 1f - Mathf.Exp(-14f * dt);
            shownYaw = Mathf.Lerp(shownYaw, yaw, ease);
            shownPitch = Mathf.Lerp(shownPitch, pitch, ease);
            shownDistance = Mathf.Lerp(shownDistance, distance, ease);
            shownTarget = Vector3.Lerp(shownTarget, Target, ease);
        }

        public void Pose(out Vector3 position, out Quaternion look)
        {
            look = Quaternion.Euler(shownPitch, shownYaw, 0f);
            position = shownTarget - look * Vector3.forward * shownDistance;
        }
    }
}
