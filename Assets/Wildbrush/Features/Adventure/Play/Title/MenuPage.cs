using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Esc in an adventure: a small sheet with Go on, Sound, Mouse speed, Full screen, To the title, Leave.</summary>
    internal sealed class MenuPage : IStudioPage
    {
        private const float Wide = 420f, High = 480f, Slowest = .4f, Fastest = 2.4f, Notch = .2f;
        private const string SpeedKey = "look.speed";
#if UNITY_WEBGL && !UNITY_EDITOR
        private const int Rows = 5; // a tab is left by closing it: Application.Quit would only freeze the page
#else
        private const int Rows = 6;
#endif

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

        public bool Typing => false;

        public void Open(StudioScreen screen)
        {
            studio = screen;
            opened = Time.unscaledTime;
        }

        public void Close() { }

        /// <summary>Under a finger each row is at least 44 points, and the sheet grows with them.</summary>
        private static float Pitch => StudioScreen.Touching ? Mathf.Max(66f, TouchMath.Finger / Paper.Unit + 14f) : 66f;
        private static float Tall => High + (Pitch - 66f) * Rows;

        private static Rect Row(Rect sheet, int i)
        {
            float u = Paper.Unit, pitch = Pitch;
            return new Rect(sheet.x + 30f * u, sheet.y + (50f + i * pitch) * u, sheet.width - 60f * u, (pitch - 14f) * u);
        }

        private string Text(int row)
        {
            switch (row)
            {
                case 0: return "Go on";
                case 1: return "Sound: " + (studio.Muted ? "off" : "on");
                case 2: return "Mouse speed  <  " + Mathf.RoundToInt(StudioScreen.LookSpeed * 100f) + " %  >";
                case 3: return "Full screen: " + (Screen.fullScreen ? "on" : "off");
                case 4: return "To the title";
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
            switch (row)
            {
                case 0: return false;
                case 1: studio.ToggleMute(); break;
                case 2: Speed(side * Notch); break;
                case 3: Screen.fullScreen = !Screen.fullScreen; break;
                case 4:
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
            if (at == 2 && (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame)) Speed(-Notch);
            if (at == 2 && (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame)) Speed(Notch);
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) return Take(at, 1f);
            return true;
        }

        public void Draw()
        {
            Ui.Alpha = Ui.Come(Time.unscaledTime - opened, .18f);
            Rect sheet = Paper.Middle(Wide, Tall);
            Paper.Lay(sheet);
            for (int i = 0; i < Rows; i++) Paper.Word(Row(sheet, i), Text(i), 30f, i == at);
            Ui.Alpha = 1f;
        }
    }
}
