using UnityEngine;

namespace Wildbrush.Explore
{
    /// <summary>
    /// No joint ever jumps. Whatever the actions ask for from one frame to the next (another action, a clip begun
    /// again, a thing taken out), a step no arm could make is kept back as a difference from the pose the arm was
    /// really in, and that difference dies away softly: a critically damped spring, the same at any frame rate.
    /// A quick but honest motion, a strike, passes through untouched. No scene: poses in, poses out.
    /// </summary>
    public sealed class JointBlend
    {
        /// <summary>Degrees and metres a second a joint may move by itself, and what it may move on top in a frame.</summary>
        public const float Turns = 1400f, Slack = 4f, Slides = 4f, Give = .01f;
        /// <summary>How quickly a difference dies away: most of it in a quarter of a second.</summary>
        private const float Settle = 18f;

        private Quaternion[] asked, shown;
        private Vector3[] places, turn, turning, shift, shifting;
        private bool known;

        /// <summary>The arm was out of sight: what comes next is taken as it is.</summary>
        public void Reset() => known = false;

        /// <summary>Changes what is asked for, in place, into what to show. Both arrays by joint.</summary>
        public void Apply(float dt, Quaternion[] rotations, Vector3[] positions)
        {
            int count = rotations.Length;
            if (asked == null || asked.Length != count)
            {
                asked = new Quaternion[count];
                shown = new Quaternion[count];
                places = new Vector3[count];
                turn = new Vector3[count];
                turning = new Vector3[count];
                shift = new Vector3[count];
                shifting = new Vector3[count];
                known = false;
            }
            float dies = Mathf.Exp(-Settle * dt);
            for (int i = 0; i < count; i++)
            {
                Quaternion wanted = rotations[i];
                Vector3 place = positions[i];
                if (!known)
                {
                    turn[i] = turning[i] = shift[i] = shifting[i] = Vector3.zero;
                }
                else
                {
                    Fade(ref turn[i], ref turning[i], dt, dies);
                    Fade(ref shift[i], ref shifting[i], dt, dies);
                    if (Angle(asked[i], wanted) > Turns * dt + Slack)
                    {
                        turn[i] = Log(shown[i] * Back(wanted));
                        turning[i] = Vector3.zero;
                    }
                    if ((place - places[i]).magnitude > Slides * dt + Give)
                    {
                        // Where it was shown last, seen from where it is asked to be now.
                        shift[i] += places[i] - place;
                        shifting[i] = Vector3.zero;
                    }
                }
                asked[i] = wanted;
                places[i] = place;
                shown[i] = rotations[i] = Exp(turn[i]) * wanted;
                positions[i] = place + shift[i];
            }
            known = true;
        }

        private static void Fade(ref Vector3 x, ref Vector3 v, float dt, float dies)
        {
            Vector3 pull = (v + x * Settle) * dt;
            v = (v - pull * Settle) * dies;
            x = (x + pull) * dies;
        }

        /// <summary>Degrees between two turns.</summary>
        public static float Angle(Quaternion a, Quaternion b) =>
            2f * Mathf.Acos(Mathf.Min(1f, Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w))) * Mathf.Rad2Deg;

        private static Quaternion Back(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        /// <summary>A turn as its axis times its angle, the short way round.</summary>
        private static Vector3 Log(Quaternion q)
        {
            var axis = new Vector3(q.x, q.y, q.z);
            float w = q.w;
            if (w < 0f)
            {
                axis = -axis;
                w = -w;
            }
            float sine = axis.magnitude;
            return sine < 1e-6f ? Vector3.zero : axis * (2f * Mathf.Atan2(sine, w) / sine);
        }

        private static Quaternion Exp(Vector3 turn)
        {
            float angle = turn.magnitude;
            if (angle < 1e-6f) return new Quaternion(0f, 0f, 0f, 1f);
            Vector3 axis = turn * (Mathf.Sin(angle * .5f) / angle);
            return new Quaternion(axis.x, axis.y, axis.z, Mathf.Cos(angle * .5f));
        }
    }
}
