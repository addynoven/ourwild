using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Esc in an adventure: a small sheet with Go on, Play with friends, Sound, Soft fog, Mouse speed, Full screen, To the title, Leave.</summary>
    internal sealed class MenuPage : IStudioPage, ITouchTyping, IPaperPage
    {
        private const float Wide = 420f, High = 546f, Slowest = .4f, Fastest = 2.4f, Notch = .2f;
        private const string SpeedKey = "look.speed";
        private const int Friends = 1, Sound = 2, Soft = 3, SpeedRow = 4, Full = 5, Title = 6, Settings = 7;
#if UNITY_WEBGL && !UNITY_EDITOR
        private const int Leaving = 0; // a tab is left by closing it: Application.Quit would only freeze the page
#else
        private const int Leaving = 1;
#endif
        private static int Rows => (Together.Possible ? 8 : 7) + Leaving;
        /// <summary>What the row is: without playing together its row is left out.</summary>
        private static int What(int row)
        {
            int what = Together.Possible || row < Friends ? row : row + 1;
            // "Settings" stands after the mouse's row.
            return what == Full ? Settings : what > Full && what <= Settings ? what - 1 : what;
        }
        private SettingsSheet settings;
        /// <summary>The sheet "Play with friends", while it is open over the menu.</summary>
        private ValleyPage friends;
        /// <summary>That sheet is there at once: the adventure was set out to be a valley.</summary>
        private readonly bool shared;

        public MenuPage(bool shared = false) => this.shared = shared;

        private StudioScreen studio;
        private int at;
        private float opened;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join()
        {
            StudioScreen.LookSpeed = PlayerPrefs.GetFloat(SpeedKey, 1f);
            // Not while a line is out or a hand is busy: there Esc lets go of that.
            StudioScreen.EscapePage = () =>
            {
                AdventurePlay play = AdventurePlay.Current;
                return play == null || play.Walker == null || play.Walker.Rooted || (play.Get<IHands>()?.Busy ?? false) ? null : new MenuPage();
            };
        }

        public bool Typing => friends?.Typing ?? false;
        string ITouchTyping.Field => friends?.Field;
        string ITouchTyping.FieldValue => friends?.FieldValue ?? "";
        float ITouchTyping.FieldLine => friends?.FieldLine ?? 0f;
        void ITouchTyping.Typed(string words) => friends?.Typed(words);

        public void Open(StudioScreen screen)
        {
            studio = screen;
            opened = Time.unscaledTime;
            if (shared) friends = new ValleyPage(studio, StartPage.KitOf(studio), true, trying: true);
        }

        public void Close() => friends?.Close();

        /// <summary>Under a finger each row is at least 44 points, and the sheet grows with them.</summary>
        // Never more than the screen holds, 720 units high.
        private static float Pitch => StudioScreen.Touching
            ? Mathf.Min(Mathf.Max(66f, TouchMath.Finger / Paper.Unit + 14f), 66f + (710f - High - (Rows - 7) * 66f) / Rows) : 66f;
        private static float Tall => High + (Rows - 7) * 66f + (Pitch - 66f) * Rows;

        private static Rect Row(Rect sheet, int i)
        {
            float u = Paper.Unit, pitch = Pitch;
            return new Rect(sheet.x + 30f * u, sheet.y + (50f + i * pitch) * u, sheet.width - 60f * u, (pitch - 14f) * u);
        }

        private string Text(int row)
        {
            switch (What(row))
            {
                case 0: return "Go on";
                case Friends: return "Play with friends";
                case Sound: return "Sound: " + (studio.Muted ? "off" : "on");
                case Settings: return "Settings";
                case Soft: return "Soft fog: " + (Atmosphere.SoftFog ? "on" : "off");
                case SpeedRow: return "Mouse speed  <  " + Mathf.RoundToInt(StudioScreen.LookSpeed * 100f) + " %  >";
                case Full: return "Full screen: " + (Screen.fullScreen ? "on" : "off");
                case Title: return "To the title";
                default: return "Leave";
            }
        }

        private static void Speed(float by)
        {
            StudioScreen.LookSpeed = Mathf.Clamp(Mathf.Round((StudioScreen.LookSpeed + by) / Notch) * Notch, Slowest, Fastest);
            PlayerPrefs.SetFloat(SpeedKey, StudioScreen.LookSpeed);
            PlayerPrefs.Save();
        }

        /// <summary>False closes the page.</summary>
        private bool Take(int row, float side)
        {
            switch (What(row))
            {
                case 0: return false;
                case Friends: friends = new ValleyPage(studio, StartPage.KitOf(studio), true); break;
                case Sound: studio.ToggleMute(); break;
                case Settings: settings = new SettingsSheet(); break;
                case Soft: Atmosphere.SoftFog = !Atmosphere.SoftFog; break;
                case SpeedRow: Speed(side * Notch); break;
                case Full: Screen.fullScreen = !Screen.fullScreen; break;
                case Title:
                    if (Together.Possible && Valley.Phase != ValleyPhase.None && Valley.Phase != ValleyPhase.Over)
                    {
                        ValleyWatch.Leave(studio);
                        return false;
                    }
                    // Leaving the adventure saves it, and shuts this page.
                    StudioScreen screen = studio;
                    screen.EndAdventure();
                    TitleScreen.Open(screen);
                    break;
                default:
                    studio.PageHidden();
                    Application.Quit();
                    break;
            }
            return true;
        }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            if (friends != null)
            {
                // Its "Back" leads to the menu again.
                if (!friends.Tick(keys, mouse)) friends = null;
                return true;
            }
            if (settings != null)
            {
                if (!settings.Tick(keys, mouse)) settings = null;
                return true;
            }
            if (mouse != null)
            {
                Vector2 p = mouse.position.ReadValue();
                var point = new Vector2(p.x, Screen.height - p.y);
                Rect sheet = Paper.Middle(Wide, Tall);
                for (int i = 0; i < Rows; i++)
                {
                    if (!Row(sheet, i).Contains(point)) continue;
                    if (mouse.delta.ReadValue() != Vector2.zero) at = i;
                    // Mouse speed goes down on its left half and up on its right.
                    if (mouse.leftButton.wasPressedThisFrame) return Take(i, point.x < sheet.center.x ? -1f : 1f);
                }
            }
            if (keys == null) return true;
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) at = (at + 1) % Rows;
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) at = (at + Rows - 1) % Rows;
            if (What(at) == SpeedRow && (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame)) Speed(-Notch);
            if (What(at) == SpeedRow && (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame)) Speed(Notch);
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) return Take(at, 1f);
            return true;
        }

        public void Draw()
        {
            if (friends != null)
            {
                friends.Draw();
                return;
            }
            if (settings != null)
            {
                settings.Draw();
                return;
            }
            Ui.Alpha = Ui.Come(Time.unscaledTime - opened, .18f);
            Rect sheet = Paper.Middle(Wide, Tall);
            Paper.Lay(sheet);
            for (int i = 0; i < Rows; i++) Paper.Word(Row(sheet, i), Text(i), 30f, i == at);
            Ui.Alpha = 1f;
        }
    }
}
