using System;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    // The outside camera's sums, and the eye for the picture of the car. Vectors only: tests run without Unity.
    public static class CarCamRules
    {
        /// <summary>The old car as it stands, mirrors and bumpers counted, metres.</summary>
        public const float Wide = 2f, High = 2.2f, Long = 4.65f;
        /// <summary>The point the camera goes round, over the car's place.</summary>
        public const float Over = 1.5f;
        /// <summary>How far behind it likes to be, how near it may come (still outside the car), how high it looks down.</summary>
        public const float Far = 6.8f, Nearest = 3.2f, Elevation = 15f, Lowest = 6f, Highest = 45f;
        private const float Along = .2f, From = 1.5f;
        /// <summary>Tried in turn when something is between: where it wants to be, then higher and higher.</summary>
        private static readonly float[] Higher = { 0f, 15f, 30f, 50f, 70f };

        /// <summary>The head's pitch (down is more) as the height of the camera: the pitch one gets in with is the usual view.</summary>
        public static float ElevationFor(float pitch) => Mathf.Clamp(Elevation + pitch - 4f, Lowest, Highest);

        /// <summary>Behind the pivot as one who looks along this yaw, so high up. Yaw 0 looks to +z.</summary>
        public static Vector3 Place(Vector3 pivot, float yaw, float elevation, float far)
        {
            float a = yaw * Mathf.Deg2Rad, e = elevation * Mathf.Deg2Rad;
            var back = new Vector3(-Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), -Mathf.Cos(a) * Mathf.Cos(e));
            return pivot + back * far;
        }

        /// <summary>How far out from the pivot the way is free, up to <paramref name="want"/>.</summary>
        public static float Clear(Vector3 pivot, float yaw, float elevation, float want, Func<Vector3, bool> blocked)
        {
            float free = Mathf.Min(From, want);
            while (free < want)
            {
                float next = Mathf.Min(want, free + Along);
                if (blocked(Place(pivot, yaw, elevation, next))) break;
                free = next;
            }
            return free;
        }

        /// <summary>
        /// Pulled in before what is between. Where that would be nearer than <see cref="Nearest"/> it goes up
        /// instead, and in the worst of places stands over the car.
        /// </summary>
        public static void Choose(Vector3 pivot, float yaw, float elevation, float want, Func<Vector3, bool> blocked, out float up, out float far)
        {
            foreach (float more in Higher)
            {
                up = Mathf.Min(80f, elevation + more);
                far = Clear(pivot, yaw, up, want, blocked);
                if (far >= Nearest) return;
            }
            up = 80f;
            far = Nearest;
        }

        /// <summary>How wide the car shows across the view, seen so many degrees round from its nose, metres.</summary>
        public static float Across(float round)
        {
            float a = round * Mathf.Deg2Rad;
            return Long * Mathf.Abs(Mathf.Sin(a)) + Wide * Mathf.Abs(Mathf.Cos(a));
        }

        /// <summary>
        /// The eye for a picture of the car standing at <paramref name="car"/>: <paramref name="round"/> degrees
        /// from its nose, so far off that it takes <paramref name="share"/> of the width of a wide picture, and
        /// aimed past it so that it stands to one side (<paramref name="side"/> -1 left, 1 right).
        /// </summary>
        public static void Picture(Vector3 car, float yaw, float round, float fov, float share, int side,
            out Vector3 eye, out Vector3 at)
        {
            const float wide = 16f / 9f, aside = .17f;
            float span = 2f * Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * wide;
            float far = Across(round) / (share * span) + Long * .25f;
            float a = (yaw + round) * Mathf.Deg2Rad;
            var out_ = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            eye = car + out_ * far + Vector3.up * (High * .5f + far * .14f);
            // As one looks from the eye to the car, its right.
            var right = new Vector3(-out_.z, 0f, out_.x);
            at = car + Vector3.up * (High * .55f) - right * (side * aside * span * far);
        }
    }
}
