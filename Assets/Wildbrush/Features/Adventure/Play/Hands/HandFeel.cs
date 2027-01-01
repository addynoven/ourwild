using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// How what is held moves with the walker: it sways with the step, lags behind a turn and settles, gives
    /// with a landing and a stair, goes lower and pumps when one runs, draws back from a wall, and a lantern swings. Only numbers in, only numbers out.
    /// </summary>
    public sealed class HandFeel
    {
        private const float Sideways = .012f, Lift = .012f, Lag = .02f, MostLag = 6f, Longest = 1f / 30f;
        private const float Gravity = 45f, Calms = 2.6f, MostSwing = 32f;

        /// <summary>Springs are moved in parts no longer than this, so that they swing alike at any frame rate.</summary>
        private const float Part = 1f / 120f;

        private float walk, run, wall, turnRight, turnDown, fall, breath;
        private float turningRight, turningDown, climb, dip, dipping;
        private Vector2 swing, swinging;
        private float lastYaw, lastPitch, lastSpeed;
        private bool known;

        /// <summary>Metres right, up and ahead.</summary>
        public Vector3 Offset { get; private set; }
        /// <summary>Degrees down, right and roll.</summary>
        public Vector3 Turn { get; private set; }
        /// <summary>What hangs: degrees out of the plumb, forward and sideways.</summary>
        public Vector2 Swing => swing;

        /// <param name="speed">Metres a second over the ground.</param>
        /// <param name="stride">The walker's step: one step for every pi.</param>
        /// <param name="rise">Metres a second up or down.</param>
        /// <param name="free">Metres to the next wall ahead.</param>
        /// <param name="still">0 as always to 1: a deed is done, the hand keeps to its thing.</param>
        /// <param name="hung">What is held hangs from the hand.</param>
        /// <param name="grounded">On one's feet: a rise is a stair or a landing then, not a fall.</param>
        public void Tick(float step, float speed, float stride, float yaw, float pitch, float rise, float free, float still,
            bool grounded = false, bool hung = false)
        {
            if (step <= 0f) return;
            if (!known)
            {
                lastYaw = yaw;
                lastPitch = pitch;
                lastSpeed = speed;
                known = true;
            }
            float Ease(float now, float wanted, float rate) => Mathf.Lerp(now, wanted, 1f - Mathf.Exp(-rate * step));
            float right = Mathf.Repeat(yaw - lastYaw + 180f, 360f) - 180f, down = pitch - lastPitch;
            // Set down somewhere else, looking another way: nothing to lag behind.
            if (Mathf.Abs(right) > 60f) right = 0f;
            lastYaw = yaw;
            lastPitch = pitch;

            walk = Ease(walk, Mathf.Clamp01(speed / 2.8f), 8f);
            run = Ease(run, Mathf.Clamp01((speed - 3.4f) / 1.8f), 6f);
            wall = Ease(wall, Mathf.Clamp01(1f - free / .55f), 7f);
            float wantRight = Mathf.Clamp(-right / step * Lag, -MostLag, MostLag), wantDown = Mathf.Clamp(-down / step * Lag, -MostLag, MostLag);
            fall = Ease(fall, grounded ? 0f : Mathf.Clamp(rise * -.012f, -.05f, .05f), 8f);
            // The hands have weight: a sudden change of the way up or down (a landing, a stair) leaves them behind.
            float was = climb;
            climb = Ease(climb, Mathf.Clamp(rise, -9f, 9f), 25f);
            dipping -= Mathf.Clamp((climb - was) * .09f, -.9f, .9f);
            for (float left = Mathf.Min(step, .25f); left > 0f; left -= Part)
            {
                float part = Mathf.Min(left, Part);
                // Behind a turn, then a little past it and back.
                turningRight += ((wantRight - turnRight) * 130f - turningRight * 16f) * part;
                turnRight += turningRight * part;
                turningDown += ((wantDown - turnDown) * 130f - turningDown * 16f) * part;
                turnDown += turningDown * part;
                dipping += (-dip * 140f - dipping * 15f) * part;
                dip += dipping * part;
            }
            dip = Mathf.Clamp(dip, -.06f, .04f);
            breath += step;

            float side = Mathf.Sin(stride), up = side * side, loose = 1f - .8f * still, lively = 1f + .7f * run;
            Offset = new Vector3(
                side * Sideways * walk * lively + turnRight * .0025f - .02f * run,
                -up * Lift * walk * lively + Mathf.Sin(breath * 1.4f) * .0035f + fall + dip - .085f * run - .05f * wall,
                -.05f * run + side * .03f * run - .17f * wall) * loose;
            Turn = new Vector3(
                turnDown + up * 1.2f * walk + Mathf.Sin(breath * 1.4f - .6f) * .25f * (1f - walk) + 13f * run - dip * 90f - 8f * wall,
                turnRight + side * .9f * walk - 7f * wall,
                -turnRight * .5f - side * 1.1f * walk) * loose;
            if (hung)
            {
                // A lantern's arm is loose: it goes to and fro with the steps and trails well behind a turn.
                Offset += new Vector3(0f, -up * .008f, side * .03f) * (walk * lively * loose);
                Turn += new Vector3(side * 2.2f * walk * lively, turnRight * 1.3f, 0f) * loose;
            }

            Sways(step, speed, stride, right / step);
        }

        /// <summary>A pendulum, moved by setting off, stopping, turning and every step.</summary>
        private void Sways(float step, float speed, float stride, float turning)
        {
            float pushed = Mathf.Clamp((speed - lastSpeed) / step, -14f, 14f);
            lastSpeed = speed;
            float lively = walk * (1f + 2f * run);
            var push = new Vector2(
                pushed * 22f + Mathf.Sin(stride * 2f) * 1300f * lively,
                Mathf.Sin(stride) * 270f * lively - Mathf.Clamp(turning, -240f, 240f) * 1.6f);
            for (float left = step; left > 0f; left -= Longest)
            {
                float part = Mathf.Min(left, Longest);
                swinging += (push - swing * Gravity - swinging * Calms) * part;
                swing += swinging * part;
            }
            if (swing.magnitude <= MostSwing) return;
            swing = swing.normalized * MostSwing;
            swinging *= .5f;
        }

        /// <summary>A nod of the camera so many seconds after a hit: 0, quickly 1, softly 0 again.</summary>
        public static float Nod(float since)
        {
            const float top = .07f;
            return since <= 0f ? 0f : since / top * Mathf.Exp(1f - since / top);
        }

        /// <summary>
        /// Turn the arm so that the hand, which its action brings to <paramref name="meets"/>, comes towards
        /// <paramref name="thing"/>, both as the eye sees them.
        /// </summary>
        /// <param name="most">Degrees at most.</param>
        /// <returns>Degrees down, degrees right, metres to stretch.</returns>
        public static Vector3 Aim(Vector3 thing, Vector3 meets, float most)
        {
            if (most <= 0f || thing.sqrMagnitude < 1e-4f) return Vector3.zero;
            static float Right(Vector3 v) => Mathf.Atan2(v.x, Mathf.Max(.05f, v.z)) * Mathf.Rad2Deg;
            static float Down(Vector3 v) => -Mathf.Atan2(v.y, Mathf.Max(.05f, new Vector2(v.x, v.z).magnitude)) * Mathf.Rad2Deg;
            return new Vector3(
                Mathf.Clamp(Down(thing) - Down(meets), -most, most),
                Mathf.Clamp(Right(thing) - Right(meets), -most, most),
                Mathf.Clamp(thing.magnitude - meets.magnitude, -.1f, .18f));
        }
    }
}
