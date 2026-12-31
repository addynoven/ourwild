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
        private float skyOpened;

        public bool SkyOpen => sky;

        private void ToggleSky()
        {
            if (PageOpen || Moving || sleeping >= 0f || !May(Wildbrush.Explore.Power.Time)) return;
            sky = !sky;
            if (!sky) return;
            brush.End();
            skyOpened = Time.unscaledTime;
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
            if (Walker != null || Moving || Quiet || Shutter || sky) return;
            Ui.Icon(SeasonAt(), World.Hour >= 19.5f || World.Hour < 5.5f ? "moon" : "sky", Ui.Cream);
        }

        /// <summary>Pixels to a point of the panel.</summary>
        private static float SkyUnit => Touching ? TouchRatio : Mathf.Max(1f, Screen.height / 720f);

        private SkyPanel SkyLayout() => new SkyPanel(Screen.width, Screen.height, SkyUnit, !Visiting);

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

        /// <summary>Pictures to tap, low on the screen over the darkened world.</summary>
        private void DrawSky()
        {
            if (!sky || Quiet || Shutter || Event.current.type != EventType.Repaint) return;
            SkyPanel panel = SkyLayout();
            float u = panel.Unit, since = Time.unscaledTime - skyOpened;
            Ui.Alpha = Ui.Come(since, .2f);
            float from = panel.Panel.Y - 110f * u;
            Ui.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, .22f));
            Ui.Edge(new Rect(0f, from, Screen.width, Screen.height - from), false, 1f);
            Ui.Edge(new Rect(0f, from + 60f * u, Screen.width, Screen.height - from - 60f * u), false, .85f);
            int now = SkyPanel.Part(clock.Aim(World));
            float come = Ui.Come(since - .05f, .18f);
            for (int i = 0; i < 4; i++)
            {
                Card(On(panel.Times[i]), TimeNames[i], i == now, u, come);
                if (panel.Seasons != null) Card(On(panel.Seasons[i]), ((Season)i).ToString(), (int)World.Season == i, u, come);
            }
            Rect row = On(panel.Switch);
            Ui.Caps(row.x, row.center.y - 7f * u, "Time moves by itself", 11f * u, Ui.Cream, false);
            Ui.Switch(new Rect(row.xMax - 52f * u, row.center.y - 13f * u, 52f * u, 26f * u), !World.Stopped);
            Ui.Alpha = 1f;
        }

        private static Rect On(PageRect r) => new Rect(r.X, r.Y, r.W, r.H);

        private static void Card(Rect at, string name, bool chosen, float u, float come)
        {
            var frame = new Rect(at.x, at.y, at.width, at.width / 2.35f);
            Ui.Draw(frame, "sky-" + name.ToLowerInvariant(), new Color(1f, 1f, 1f, chosen ? 1f : .85f));
            if (chosen)
            {
                float off = 4f * u, thick = Mathf.Max(1.5f, 2f * u);
                var rim = new Rect(frame.x - off, frame.y - off, frame.width + 2f * off, frame.height + 2f * off);
                Ui.Fill(new Rect(rim.x, rim.y, rim.width, thick), Ui.Gold);
                Ui.Fill(new Rect(rim.x, rim.yMax - thick, rim.width, thick), Ui.Gold);
                Ui.Fill(new Rect(rim.x, rim.y, thick, rim.height), Ui.Gold);
                Ui.Fill(new Rect(rim.xMax - thick, rim.y, thick, rim.height), Ui.Gold);
            }
            Ui.Word(new Rect(at.x, frame.yMax + 3f * u, at.width, 24f * u), name, 16f * u, chosen, TextAnchor.MiddleCenter, come);
        }
    }
}
