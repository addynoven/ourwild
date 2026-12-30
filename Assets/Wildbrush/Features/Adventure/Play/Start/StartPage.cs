using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The studio's Adventure page (J): go on with the last adventure, or begin a new one. While the land is
    /// made a line of ink draws itself across the sheet.
    /// </summary>
    internal sealed class StartPage : IStudioPage
    {
        private const float Wide = 1000f, High = 600f, Drawn = .55f;
        private static readonly Season[] seasons = { Season.Spring, Season.Summer, Season.Autumn, Season.Winter };

        private StudioScreen studio;
        private AdventureState last;
        private Texture2D picture;
        private string typed = "", said = "";
        private Season season = Season.Autumn;
        private bool typing, sure, close;
        private float opened;

        private IEnumerator<float> making;
        private WorldData made;
        private string code;
        private float share, inked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => StudioPages.Adventure = () => new StartPage();

        /// <summary>The one adventure that is kept, beside the studio's own world.</summary>
        public static string Kept => Path.Combine(Application.persistentDataPath, "adventure.wild");

        public bool Typing => typing;

        public void Open(StudioScreen screen)
        {
            studio = screen;
            opened = Time.unscaledTime;
            season = screen.World.Season;
            if (!File.Exists(Kept)) return;
            try
            {
                WorldData world = WorldStore.Load(Kept);
                if (world == null || !world.Blocks.TryGetValue(AdventureState.Block, out byte[] block)) return;
                last = AdventureState.Read(block);
                string file = Journal.PictureFile(last.Code);
                if (!File.Exists(file)) return;
                picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
                picture.LoadImage(File.ReadAllBytes(file));
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Debug.LogWarning("Could not read the adventure: " + e.Message);
                said = "The last adventure cannot be read. A new one keeps it aside.";
            }
        }

        public void Close()
        {
            making?.Dispose();
            making = null;
            if (picture != null) UnityEngine.Object.Destroy(picture);
            GUI.FocusControl(null);
        }

        private static Rect Box(Rect sheet, float x, float y, float w, float h)
        {
            float u = Paper.Unit;
            return new Rect(sheet.x + x * u, sheet.y + y * u, w * u, h * u);
        }

        private static Rect GoOn(Rect sheet) => Box(sheet, 90f, 420f, 300f, 60f);
        private static Rect CodeLine(Rect sheet) => Box(sheet, 590f, 160f, 300f, 40f);
        private static Rect SeasonWord(Rect sheet, int i) => Box(sheet, 560f + i * 92f, 360f, 92f, 34f);
        private static Rect Begin(Rect sheet) => Box(sheet, 590f, 440f, 300f, 60f);

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            if (making != null) return Make();
            if (close) return false;
            if (typing && keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
            {
                New();
                return true;
            }
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return true;
            Vector2 p = mouse.position.ReadValue();
            var at = new Vector2(p.x, Screen.height - p.y);
            Rect sheet = Paper.Middle(Wide, High);
            typing = CodeLine(sheet).Contains(at);
            for (int i = 0; i < seasons.Length; i++)
                if (SeasonWord(sheet, i).Contains(at))
                    season = seasons[i];
            if (last != null && GoOn(sheet).Contains(at))
            {
                try
                {
                    AdventurePlay.Continue(studio, KitOf(studio), Kept);
                    return false;
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning("Could not go on: " + e.Message);
                    said = "That adventure cannot be read.";
                }
            }
            else if (Begin(sheet).Contains(at)) New();
            return true;
        }

        private void New()
        {
            typing = false;
            if (!StartRules.Read(typed, UnityEngine.Random.Range(1, int.MaxValue), out int number, out code))
            {
                said = "That is not a map's code. Leave it empty for a surprise.";
                return;
            }
            // There is one adventure: a new one is only begun when it is meant.
            if (File.Exists(Kept) && !sure)
            {
                sure = true;
                said = "This takes the place of the last adventure. Press once more.";
                return;
            }
            said = "";
            made = new WorldData(number, WorldData.BigSize);
            making = AdventureMaker.Make(number, 1, made).GetEnumerator();
            share = inked = 0f;
        }

        /// <summary>One step of the land a frame, and the ink follows.</summary>
        private bool Make()
        {
            bool more = share < 1f && making.MoveNext();
            if (more) share = Mathf.Max(share, making.Current);
            else share = 1f;
            inked = Mathf.MoveTowards(inked, share, Time.unscaledDeltaTime * Drawn);
            if (share < 1f || inked < 1f) return true;
            making.Dispose();
            making = null;
            made.Season = season;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Kept));
                // The one before is kept aside, once.
                if (File.Exists(Kept)) File.Copy(Kept, Kept + ".old", true);
                AdventurePlay.New(studio, KitOf(studio), made, code, 1, Kept);
                // Written down soon, so that it is there to go on with.
                studio.KeepSoon();
                return false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not begin the adventure: " + e.Message);
                said = "The adventure could not be written down.";
                return true;
            }
        }

        /// <summary>The studio's painted kit: its land view holds it. Painting a second one takes a while.</summary>
        internal static Kit KitOf(StudioScreen studio) =>
            typeof(WorldView).GetField("kit", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(studio.View) as Kit ?? Kit.Make();

        public void Draw()
        {
            float came = Ui.Come(Time.unscaledTime - opened, .25f), u = Paper.Unit;
            Rect sheet = Paper.Middle(Wide, High);
            Ui.Alpha = came;
            Paper.Lay(sheet);
            if (making != null) Ink(sheet, u);
            else Choose(sheet, u);
            Paper.Write(Box(sheet, 100f, 540f, Wide - 200f, 34f), said, 22f, Paper.Rust);
            Ui.Alpha = 1f;
        }

        private void Choose(Rect sheet, float u)
        {
            Ui.Fill(Box(sheet, Wide * .5f - 1f, 50f, 2f, 470f), Paper.Fold);
            Paper.Write(Box(sheet, 40f, 40f, 420f, 60f), "Go on", 40f, Paper.Ink, TextAnchor.MiddleCenter, true);
            if (last == null)
            {
                Paper.Draw(Box(sheet, 160f, 170f, 180f, 180f), Paper.Drawing("Cabin", false));
                Paper.Write(Box(sheet, 40f, 370f, 420f, 40f), "No adventure yet.", 24f, Paper.Pencil);
            }
            else
            {
                Rect frame = Box(sheet, 100f, 120f, 280f, 180f);
                if (picture != null)
                {
                    Ui.Panel(new Rect(frame.x - 6f * u, frame.y - 6f * u, frame.width + 12f * u, frame.height + 12f * u), Color.white, 4f * u);
                    Ui.Picture(frame, picture, Color.white);
                }
                else Paper.Draw(Box(sheet, 150f, 120f, 180f, 180f), Paper.Drawing("Cabin", true));
                Paper.Write(Box(sheet, 40f, 315f, 420f, 34f), "Day " + last.Day + ", " + JournalRules.Hours(last.Played), 28f, Paper.Ink);
                Paper.Write(Box(sheet, 40f, 355f, 420f, 30f), last.Code, 20f, Paper.Pencil);
                Paper.Word(GoOn(sheet), "Go on", 34f, true);
            }

            Paper.Write(Box(sheet, 540f, 40f, 420f, 60f), "New adventure", 40f, Paper.Ink, TextAnchor.MiddleCenter, true);
            Paper.Write(Box(sheet, 560f, 120f, 360f, 30f), "map code, empty for a surprise", 20f, Paper.Pencil);
            Rect line = CodeLine(sheet);
            Ui.Fill(new Rect(line.x, line.yMax, line.width, 2f * u), typing ? Paper.Rust : Paper.Fold);
            Code(line, u);
            Paper.Write(Box(sheet, 560f, 230f, 360f, 34f), "1 player", 26f, Paper.Ink);
            Paper.Write(Box(sheet, 560f, 262f, 360f, 30f), "2 to 4: later, together over the net", 20f, Paper.Pencil);
            Paper.Write(Box(sheet, 560f, 325f, 360f, 30f), "season", 20f, Paper.Pencil);
            for (int i = 0; i < seasons.Length; i++)
                Paper.Word(SeasonWord(sheet, i), seasons[i].ToString().ToLowerInvariant(), 24f, seasons[i] == season);
            Paper.Word(Begin(sheet), "Set out", 34f, sure);
        }

        /// <summary>The line the code is written on.</summary>
        private void Code(Rect line, float u)
        {
            if (!typing)
            {
                Paper.Write(line, typed, 28f, Paper.Ink);
                return;
            }
            var field = new GUIStyle
            {
                font = Resources.Load<Font>("Fonts/PatrickHand-Regular"), fontSize = Mathf.RoundToInt(28f * u),
                alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip
            };
            field.normal.textColor = field.focused.textColor = field.hover.textColor = field.active.textColor = Paper.Ink;
            Color caret = GUI.skin.settings.cursorColor;
            GUI.skin.settings.cursorColor = Paper.Ink;
            GUI.SetNextControlName("adventure-code");
            string next = GUI.TextField(line, typed, 40, field);
            GUI.FocusControl("adventure-code");
            GUI.skin.settings.cursorColor = caret;
            if (next == typed) return;
            typed = next;
            sure = false;
            said = "";
        }

        /// <summary>The line of ink, drawn as far as the land is made.</summary>
        private void Ink(Rect sheet, float u)
        {
            Paper.Write(Box(sheet, 100f, 170f, Wide - 200f, 60f), StartRules.Making(inked), 34f, Paper.Ink);
            const int dabs = 420;
            for (int i = 0; i <= dabs * inked; i++)
            {
                float t = i / (float)dabs;
                float x = 140f + t * (Wide - 280f);
                float y = 330f + Mathf.Sin(t * 17f) * 16f * Mathf.Sin(t * 5f + 1f) + Mathf.Sin(t * 61f) * 2f;
                float thick = 3.5f + Mathf.Sin(t * 43f) * 1f;
                Ui.Panel(Box(sheet, x, y, thick, thick), Paper.Ink, thick * u * .5f);
            }
            Paper.Write(Box(sheet, 100f, 420f, Wide - 200f, 34f), code, 24f, Paper.Pencil);
        }
    }
}
