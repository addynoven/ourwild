using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Wildbrush.Studio
{
    public sealed partial class StudioScreen
    {
        /// <summary>Milliseconds of each frame for building, so that the bar moves; and seconds after which the rest is built at once.</summary>
        private const double SettleSlice = 16;
        private const float SettleLongest = 60f, SettleStuck = 2f;
        /// <summary>Milliseconds of a frame after which no further step of entering a world is begun.</summary>
        private const double EnterSliceTime = 12;

        /// <summary>
        /// Set by who sets out by a word on the screen: the land is then built over several frames under a bar
        /// and not in one long one. Scripted runs have it all at once, as before.
        /// </summary>
        public bool Gently { get; set; }

        /// <summary>
        /// Set by the title while its world stands behind it: that world is entered without a bar, under the
        /// title's page, and built a patch a frame.
        /// </summary>
        public bool Backdrop { get; set; }

        /// <summary>A world is being entered, or the land round the walker built; nobody walks yet.</summary>
        public bool Settling { get; private set; }

        /// <summary>What is left of entering a world, a step at a time; null when in it.</summary>
        private IEnumerator<float> entering;
        /// <summary>The share of the bar that entering took.</summary>
        private float barFrom;
        private double slowest;

        private float sliceFrom, arrived, moved;
        private int sliceAll, lastLeft;

        /// <summary>A plan is worked out under the bar, and no world is entered by it. No page is pressed
        /// meanwhile; who asked looks here each frame for when it is done.</summary>
        public bool PlanningAhead { get; private set; }

        public void PlanAhead(IEnumerable<float> steps)
        {
            StopEntering();
            BeginEntering(steps);
            PlanningAhead = true;
        }

        /// <summary>The first step is taken at once: it takes the world before off the view.</summary>
        private void BeginEntering(IEnumerable<float> steps)
        {
            entering = steps.GetEnumerator();
            entering.MoveNext();
            Settling = true;
            arrived = 0f;
            slowest = 0;
        }

        private void StopEntering()
        {
            entering?.Dispose();
            entering = null;
            Settling = false;
            PlanningAhead = false;
        }

        private void EnterSlice()
        {
            // Looked at from where one will stand, under the bar: what comes into view is compiled by the way.
            if (Walker != null) view.transform.SetPositionAndRotation(Walker.Eye, Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0));
            var clock = Stopwatch.StartNew();
            do
            {
                double before = clock.Elapsed.TotalMilliseconds;
                bool more = entering.MoveNext();
                slowest = System.Math.Max(slowest, clock.Elapsed.TotalMilliseconds - before);
                if (!more)
                {
                    bool planned = PlanningAhead;
                    StopEntering();
                    if (planned) return;
                    Debug.Log($"START: world entered, its longest step {slowest:F0} ms");
                    if (Walker != null) BeginSettling();
                    return;
                }
                arrived = Mathf.Max(arrived, entering.Current * (Walker != null && !PlanningAhead ? .6f : 1f));
            } while (clock.Elapsed.TotalMilliseconds < EnterSliceTime);
        }

        private void BeginSettling()
        {
            Settling = true;
            sliceFrom = moved = Time.unscaledTime;
            lastLeft = -1;
            barFrom = arrived;
            sliceAll = 0;
        }

        private void BuildSlice()
        {
            bool stands = View.Settle(Walker.Position, view, SettleSlice);
            int left = View.Left;
            sliceAll = Mathf.Max(sliceAll, left);
            // Never backwards, also when more is found to do.
            if (sliceAll > 0) arrived = Mathf.Max(arrived, barFrom + (1f - barFrom) * (1f - (float)left / sliceAll));
            if (left != lastLeft)
            {
                lastLeft = left;
                moved = Time.unscaledTime;
            }
            // Something that never comes to rest is not waited for: the rest at once, as it used to be.
            if (!stands && Time.unscaledTime - sliceFrom < SettleLongest && (left == 0 || Time.unscaledTime - moved < SettleStuck)) return;
            if (!stands) View.Finish(Walker.Position, view, true);
            Settling = false;
            Debug.Log($"START: land round the walker built in {Time.unscaledTime - sliceFrom:F1} s{(stands ? "" : ", the rest at once")}");
        }

        private void DrawSettling()
        {
            GUI.depth = -200;
            GUI.color = new Color(.02f, .02f, .06f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            float wide = Screen.width * .3f, high = Mathf.Max(4f, Screen.height / 180f);
            var bar = new Rect((Screen.width - wide) / 2f, Screen.height * .62f, wide, high);
            GUI.color = new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, .2f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            bar.width *= arrived;
            GUI.color = Ui.Cream;
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.depth = 0;
        }
    }
}
