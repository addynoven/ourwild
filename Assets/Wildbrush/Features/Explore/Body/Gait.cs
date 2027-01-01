using UnityEngine;

namespace Wildbrush.Explore
{
    /// <summary>How much of each of Idle, Walk, Run and Crouch the body shows.</summary>
    public struct Gait
    {
        public float Idle, Walk, Run, Crouch;

        /// <param name="speed">Metres a second over the ground.</param>
        /// <param name="ducking">0 upright to 1 ducked.</param>
        public static Gait Of(float speed, float ducking)
        {
            float crouch = Mathf.Clamp01(ducking);
            float moving = Mathf.Clamp01(speed / Motion.WalkSpeed);
            float running = Mathf.Clamp01((speed - Motion.WalkSpeed) / (Motion.RunSpeed - Motion.WalkSpeed));
            float up = 1f - crouch;
            return new Gait
            {
                Idle = (1f - moving) * up,
                Walk = moving * (1f - running) * up,
                Run = running * up,
                Crouch = crouch
            };
        }

        /// <summary>
        /// Creeping along: there is only one action for bent knees, and it stands still, so a little of the
        /// walk goes into it and the feet move.
        /// </summary>
        public Gait Creeping(float speed)
        {
            float steps = .2f * Crouch * Mathf.Clamp01(speed / (Motion.WalkSpeed * .5f));
            Gait to = this;
            to.Crouch -= steps;
            to.Walk += steps;
            return to;
        }

        public Gait Towards(in Gait wanted, float blend) => new Gait
        {
            Idle = Mathf.Lerp(Idle, wanted.Idle, blend),
            Walk = Mathf.Lerp(Walk, wanted.Walk, blend),
            Run = Mathf.Lerp(Run, wanted.Run, blend),
            Crouch = Mathf.Lerp(Crouch, wanted.Crouch, blend)
        };
    }
}
