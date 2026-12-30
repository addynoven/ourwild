// The Sky button's panel: time of day and season in plain sight. It is drawn here and pressed here, so the
// computer, the phone's page and the app share it; they only draw the button and pass the taps on.
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    public sealed partial class StudioScreen
    {
        private static readonly string[] TimeNames = { "Dawn", "Day", "Evening", "Night" };
        private bool sky;
        private readonly Texture2D[] timeFaces = new Texture2D[4];

        public bool SkyOpen => sky;

        private void ToggleSky()
        {
            if (PageOpen || Moving || sleeping >= 0f) return;
            sky = !sky;
            if (sky) brush.End();
        }

        /// <summary>The computer's Sky button, where the season's face stood. True: the pointer is not the land's.</summary>
        private bool SkyTakes(Vector2 pointer, bool pressed)
        {
            if (brush.Stroking || Walker != null || Moving || Quiet || Shutter) return false;
            var at = new Vector2(pointer.x, Screen.height - pointer.y);
            bool button = SeasonAt().Contains(at);
            if (button && pressed) ToggleSky();
            else if (sky && pressed) SkyTap(at.x, at.y);
            return button || sky;
        }

        private void DrawSkyButton()
        {
            if (Walker != null || Moving || Quiet || Shutter) return;
            int now = SkyPanel.Part(World.Hour);
            if (timeFaces[now] == null) timeFaces[now] = TimeFace(now);
            Rect at = SeasonAt();
            GUI.color = new Color(.08f, .09f, .2f, .42f);
            GUI.DrawTexture(at, Texture2D.whiteTexture);
            GUI.color = Color.white;
            float pad = at.width * .08f;
            GUI.DrawTexture(new Rect(at.x + pad, at.y + pad, at.width - 2 * pad, at.height - 2 * pad), timeFaces[now]);
        }

        /// <summary>Pixels to a point of the panel.</summary>
        private static float SkyUnit => Touching ? TouchRatio : Mathf.Max(1f, Screen.height / 720f);

        private SkyPanel SkyLayout()
        {
            float u = SkyUnit;
            if (!Touching)
            {
                Rect face = SeasonAt();
                return new SkyPanel(Screen.width, Screen.height, u, face.xMin - 8f * u, face.y, !Visiting, true);
            }
            Rect safe = Screen.safeArea;
            return new SkyPanel(Screen.width, Screen.height, u, safe.x + 14f * u, Screen.height - safe.yMax + 74f * u, !Visiting, false);
        }

        /// <summary>A press at this point of the screen (pixels, y from the top) while the panel is open.</summary>
        private void SkyTap(float x, float y)
        {
            SkyPanel panel = SkyLayout();
            if (!panel.Panel.Has(x, y))
            {
                sky = false;
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                if (panel.Times[i].Has(x, y))
                {
                    clock.GoTo(World, DayClock.Parts[i]);
                    saveAt = Time.unscaledTime + SaveAfter + DayClock.GlideSeconds;
                }
                if (panel.Seasons != null && panel.Seasons[i].Has(x, y)) SetSeason((Season)i);
            }
            if (panel.Switch.Has(x, y))
            {
                World.Stopped = !World.Stopped;
                saveAt = Time.unscaledTime;
            }
        }

        private void DrawSky()
        {
            if (!sky || Quiet || Shutter || Event.current.type != EventType.Repaint) return;
            SkyPanel panel = SkyLayout();
            float u = panel.Unit;
            Ui.Panel(On(panel.Panel), Ui.Plum, 16f * u);
            int now = SkyPanel.Part(clock.Aim(World));
            for (int i = 0; i < 4; i++)
            {
                if (timeFaces[i] == null) timeFaces[i] = TimeFace(i);
                Card(On(panel.Times[i]), timeFaces[i], TimeNames[i], i == now, u);
                if (panel.Seasons == null) continue;
                if (seasonFaces[i] == null) seasonFaces[i] = Face((Season)i);
                Card(On(panel.Seasons[i]), seasonFaces[i], ((Season)i).ToString(), (int)World.Season == i, u);
            }
            Rect row = On(panel.Switch);
            Ui.Label(new Rect(row.x + 4f * u, row.y, row.width - 70f * u, row.height), "Time moves by itself", 13f * u, Ui.Ink, TextAnchor.MiddleLeft);
            var track = new Rect(row.xMax - 60f * u, row.center.y - 15f * u, 56f * u, 30f * u);
            Ui.Panel(track, World.Stopped ? Ui.Well : Ui.Gold, 15f * u);
            float knob = 24f * u;
            Ui.Panel(new Rect(World.Stopped ? track.x + 3f * u : track.xMax - knob - 3f * u, track.y + 3f * u, knob, knob),
                World.Stopped ? Ui.Ink : Ui.Plum, knob / 2f);
        }

        private static Rect On(PageRect r) => new Rect(r.X, r.Y, r.W, r.H);

        private void Card(Rect at, Texture2D picture, string name, bool chosen, float u)
        {
            var frame = new Rect(at.center.x - 29f * u, at.y, 58f * u, 58f * u);
            GUI.DrawTexture(new Rect(frame.x + 4f * u, frame.y + 4f * u, frame.width - 8f * u, frame.height - 8f * u), picture);
            if (chosen) Ui.Rim(frame, Ui.Gold, 3f * u, frame.width / 2f);
            Ui.Label(new Rect(at.x - 6f * u, at.y + 60f * u, at.width + 12f * u, 18f * u), name, 13f * u, chosen ? Ui.Gold : Ui.Ink);
        }

        /// <summary>A round little sky with its sun or moon over a dark hill.</summary>
        private static Texture2D TimeFace(int part)
        {
            const int side = 96;
            Color[] high = { new Color32(124, 120, 170, 255), new Color32(110, 164, 214, 255), new Color32(104, 90, 150, 255), new Color32(20, 30, 62, 255) };
            Color[] low = { new Color32(255, 196, 160, 255), new Color32(204, 232, 244, 255), new Color32(246, 160, 108, 255), new Color32(60, 74, 120, 255) };
            Color[] land = { new Color32(70, 66, 96, 255), new Color32(78, 122, 90, 255), new Color32(62, 42, 66, 255), new Color32(12, 18, 36, 255) };
            // Where the sun or moon stands, y from the top.
            Vector2[] orb = { new Vector2(34f, 58f), new Vector2(48f, 30f), new Vector2(64f, 56f), new Vector2(52f, 34f) };
            var pixels = new Color32[side * side];
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                var p = new Vector2(x + .5f, y + .5f);
                Color c = Color.Lerp(high[part], low[part], p.y / 70f);
                float sun = Mathf.Clamp01(15f - Vector2.Distance(p, orb[part]));
                if (part == 3) sun *= Mathf.Clamp01(Vector2.Distance(p, orb[part] + new Vector2(8f, -5f)) - 13f);
                c = Color.Lerp(c, part == 3 ? new Color(.94f, .93f, .85f) : new Color(1f, .93f, .66f), sun);
                float hill = 70f + Mathf.Sin(p.x / side * 5f + 1f) * 6f;
                c = Color.Lerp(c, land[part], Mathf.Clamp01(p.y - hill));
                c.a = Mathf.Clamp01(side / 2f - Vector2.Distance(p, new Vector2(side / 2f, side / 2f)));
                pixels[(side - 1 - y) * side + x] = c;
            }
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
