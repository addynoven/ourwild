using UnityEngine;

namespace WorldCreator.Studio
{
    /// <summary>Circles a point; turning and zooming ease towards where you asked to be.</summary>
    public sealed class OrbitCamera
    {
        public readonly Camera Camera;
        public Vector3 Target;
        private float yaw = -24f, pitch = 14f, distance = 46f;
        private float shownYaw = -24f, shownPitch = 14f, shownDistance = 46f;
        private Vector3 shownTarget;

        public OrbitCamera(Camera camera)
        {
            Camera = camera;
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 600f;
            Apply();
        }

        public void Turn(Vector2 pixels)
        {
            yaw += pixels.x * 0.25f;
            pitch = Mathf.Clamp(pitch - pixels.y * 0.2f, -25f, 85f);
        }

        public void Zoom(float notches) => distance = Mathf.Clamp(distance * Mathf.Pow(0.88f, notches), 7f, 130f);

        public void Pan(Vector2 pixels)
        {
            float perPixel = distance * 0.0012f;
            Target -= Camera.transform.right * (pixels.x * perPixel) + Camera.transform.up * (pixels.y * perPixel);
        }

        /// <summary>Jump there at once (used to set up pictures).</summary>
        public void Place(float newYaw, float newPitch, float newDistance, Vector3 newTarget)
        {
            yaw = shownYaw = newYaw;
            pitch = shownPitch = newPitch;
            distance = shownDistance = newDistance;
            Target = shownTarget = newTarget;
            Apply();
        }

        public void Tick(float dt)
        {
            float ease = 1f - Mathf.Exp(-18f * dt);
            shownYaw = Mathf.Lerp(shownYaw, yaw, ease);
            shownPitch = Mathf.Lerp(shownPitch, pitch, ease);
            shownDistance = Mathf.Lerp(shownDistance, distance, ease);
            shownTarget = Vector3.Lerp(shownTarget, Target, ease);
            Apply();
        }

        private void Apply()
        {
            Quaternion look = Quaternion.Euler(shownPitch, shownYaw, 0f);
            Camera.transform.SetPositionAndRotation(shownTarget - look * Vector3.forward * shownDistance, look);
        }
    }
}
