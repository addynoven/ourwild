using UnityEngine;

namespace Wildbrush.Studio
{
    public sealed partial class StudioScreen
    {
        /// <summary>Milliseconds of each frame for building, so that the bar moves; and seconds after which the rest is built at once.</summary>
        private const double SettleSlice = 40;
        private const float SettleLongest = 20f, SettleStuck = 2f;

        /// <summary>
        /// Set by who sets out by a word on the screen: the land is then built over several frames under a bar
        /// and not in one long one. Scripted runs have it all at once, as before.
        /// </summary>
        public bool Gently { get; set; }

        /// <summary>The land round the walker is being built; nobody walks yet.</summary>
        public bool Settling { get; private set; }

        private float sliceFrom, arrived, moved;
        private int sliceAll, lastLeft;

        private void BeginSettling()
        {
            Settling = true;
            sliceFrom = moved = Time.unscaledTime;
            lastLeft = -1;
            arrived = 0f;
            sliceAll = 0;
        }

        private void BuildSlice()
        {
            bool stands = View.Settle(Walker.Position, view, SettleSlice);
            int left = View.Left;
            sliceAll = Mathf.Max(sliceAll, left);
            // Never backwards, also when more is found to do.
            if (sliceAll > 0) arrived = Mathf.Max(arrived, 1f - (float)left / sliceAll);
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
