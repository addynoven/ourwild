using UnityEngine;

namespace Wildbrush.Explore
{
    /// <summary>
    /// How a fishing rod bends: after its line, softly, the tip most and the handle not at all. Let go, it
    /// springs a little. Only numbers; Model.shader does the same sum for every point of the rod.
    /// </summary>
    public sealed class RodBow
    {
        /// <summary>Metres from the fist to where it begins to bend; BOW_START in Model.shader.</summary>
        public const float Handle = .16f;
        /// <summary>The tip goes aside by at most this share of what bends; a quick turn moves it by less.</summary>
        private const float Most = .42f, Whip = .09f;
        private const float Stiff = 190f, Springs = 5f, Holds = 15f, Longest = 1f / 60f;

        private Vector3 moving, lastWay;
        private bool known;

        /// <summary>Metres of the rod that bend.</summary>
        public float Free { get; }
        /// <summary>How far the tip is aside of a straight rod.</summary>
        public Vector3 By { get; private set; }
        /// <summary>And how far back: a bent rod is no longer than a straight one.</summary>
        public float Shorter => Mathf.Min(.3f * Free, By.sqrMagnitude * .667f / Free);

        /// <param name="reach">Metres from the fist to the tip.</param>
        public RodBow(float reach) => Free = Mathf.Max(.1f, reach - Handle);

        /// <summary>Straight and at rest: it was put away.</summary>
        public void Still()
        {
            By = moving = Vector3.zero;
            known = false;
        }

        /// <summary>Where the line wants the tip: aside, towards the point. A rod that points at the fish stays straight.</summary>
        public Vector3 Wanted(Vector3 way, Vector3 tip, Vector3 towards, float bend)
        {
            if (bend <= 0f) return Vector3.zero;
            Vector3 aside = Vector3.ProjectOnPlane((towards - tip).normalized, way);
            return aside * (Mathf.Clamp01(bend) * Most * Free * 1.25f / (aside.magnitude + .25f));
        }

        /// <param name="way">Where the straight rod points, a unit long.</param>
        /// <param name="tip">Where its tip would be.</param>
        /// <param name="bend">0 to 1.</param>
        public void Tick(float step, Vector3 way, Vector3 tip, Vector3 towards, float bend)
        {
            if (step <= 0f) return;
            Vector3 turned = known ? (way - lastWay) / step : Vector3.zero;
            lastWay = way;
            known = true;
            // The tip stays behind when the rod is swung.
            Vector3 wanted = Wanted(way, tip, towards, bend) - Vector3.ClampMagnitude(turned * (.03f * Free), Whip * Free);
            // A pulling line holds it steady; without one it springs.
            float calm = Mathf.Lerp(Springs, Holds, bend * 3f);
            for (float left = Mathf.Min(step, .25f); left > 1e-5f; left -= Longest)
            {
                float part = Mathf.Min(left, Longest);
                moving += ((wanted - By) * Stiff - moving * calm) * part;
                By += moving * part;
            }
            By = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(By, way), Most * 1.2f * Free);
        }

        /// <summary>The bent tip, from that of the straight rod.</summary>
        public Vector3 Tip(Vector3 straight, Vector3 way) => straight + By - way * Shorter;
    }
}
