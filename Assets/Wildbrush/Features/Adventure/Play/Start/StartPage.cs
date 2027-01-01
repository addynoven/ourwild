using System;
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
        private const float Wide = 1000f, High = 600f;

        private StudioScreen studio;
        private AdventureState last;
        private Texture2D picture;
        private readonly NewChoice choice = new NewChoice();
        private string said = "";
        private float opened;
        private LandMaking making;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => StudioPages.Adventure = () => new StartPage();

        /// <summary>The one adventure that is kept, beside the studio's own world.</summary>
        public static string Kept => KeptElsewhere ?? Path.Combine(Application.persistentDataPath, "adventure.wild");
        /// <summary>A run by itself keeps its adventure in its own folder, never the player's.</summary>
        public static string KeptElsewhere;

        public bool Typing => choice.Typing;

        public void Open(StudioScreen screen)
        {
            studio = screen;
            opened = Time.unscaledTime;
            choice.Season = screen.World.Season;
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
            making?.Stop();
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
        private static Rect New_(Rect sheet) => Box(sheet, 540f, 40f, NewChoice.Wide, NewChoice.High);
        private static float Tall => High + NewChoice.High - NewChoice.Plain;

        /// <summary>Under fingers the page is the title's New adventure sheet, as large and with words as readable.
        /// Call <see cref="Paper.Plain"/> after.</summary>
        private Rect Lay()
        {
            choice.Compact = StudioScreen.Touching;
            if (!choice.Compact) return Paper.Middle(Wide, Tall);
            Paper.Big(NewChoice.CompactWide + 20f, NewChoice.CompactHigh + 20f);
            return Paper.Middle(NewChoice.CompactWide + 20f, NewChoice.CompactHigh + 20f);
        }

        /// <summary>Where the choosing stands on the sheet; on a phone it is the whole of it.</summary>
        private Rect Choosing(Rect sheet) =>
            choice.Compact ? Box(sheet, 10f, 10f, NewChoice.CompactWide, NewChoice.CompactHigh) : New_(sheet);

        /// <summary>On a phone "Go on" has the place the title gives to "Back".</summary>
        private Rect GoOnAt(Rect sheet) => choice.Compact ? NewChoice.Back(Choosing(sheet)) : GoOn(sheet);

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            try { return Take(keys, mouse); }
            finally { Paper.Plain(); }
        }

        private bool Take(Keyboard keys, Mouse mouse)
        {
            if (making != null) return Make();
            if (choice.Typing && keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
            {
                New();
                return true;
            }
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return true;
            Vector2 p = mouse.position.ReadValue();
            var at = new Vector2(p.x, Screen.height - p.y);
            Rect sheet = Lay();
            bool setOut = choice.Click(Choosing(sheet), at);
            if (last != null && GoOnAt(sheet).Contains(at))
            {
                // A 4 km land is planned first, under the line a new one is drawn with.
                making = LandMaking.GoingOn(Kept);
                return making != null || GoOnNow();
            }
            if (setOut) New();
            return true;
        }

        /// <summary>False when the page is done with.</summary>
        private bool GoOnNow()
        {
            try
            {
                studio.Gently = true;
                try { AdventurePlay.Continue(studio, KitOf(studio), Kept); }
                finally { studio.Gently = false; }
                return false;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not go on: " + e.Message);
                said = "That adventure cannot be read.";
                return true;
            }
        }

        private void New()
        {
            said = "";
            if (choice.Ready(File.Exists(Kept), out int number, out string code)) making = new LandMaking(number, code, choice.Huge);
        }

        /// <summary>One step of the land a frame, and the ink follows.</summary>
        private bool Make()
        {
            if (!making.Step(Time.unscaledDeltaTime)) return true;
            LandMaking done = making;
            done.Stop();
            making = null;
            if (done.World == null) return GoOnNow();
            try
            {
                studio.Gently = true;
                try { Begin(studio, done, choice.Season, choice.Look); }
                finally { studio.Gently = false; }
                return false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not begin the adventure: " + e.Message);
                said = "The adventure could not be written down.";
                return true;
            }
        }

        /// <summary>Set out in a land just made. The adventure before it is kept aside, once.</summary>
        public static void Begin(StudioScreen studio, LandMaking land, Season season, string look, string path = null)
        {
            path ??= Kept;
            land.World.Season = season;
            land.World.Look = look;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Keeping.KeepAside(path);
            AdventurePlay.New(studio, KitOf(studio), land.World, land.Code, 1, path);
            // Written down soon, so that it is there to go on with.
            studio.KeepSoon();
        }

        /// <summary>The studio's painted kit: its land view holds it. Painting a second one takes a while.</summary>
        public static Kit KitOf(StudioScreen studio) =>
            typeof(WorldView).GetField("kit", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(studio.View) as Kit ?? Kit.Make();

        public void Draw()
        {
            float came = Ui.Come(Time.unscaledTime - opened, .25f);
            Rect sheet = Lay();
            float u = Paper.Unit;
            Ui.Alpha = came;
            Paper.Lay(sheet);
            if (choice.Compact) DrawCompact(sheet);
            else
            {
                if (making != null) making.Draw(Box(sheet, 100f, 100f, Wide - 200f, 400f));
                else Choose(sheet, u);
                Paper.Write(Box(sheet, 100f, Tall - 60f, Wide - 200f, 34f), said.Length > 0 ? said : choice.Said, 22f, Paper.Rust);
            }
            Ui.Alpha = 1f;
            Paper.Plain();
        }

        private void DrawCompact(Rect sheet)
        {
            if (making != null)
            {
                making.Draw(Choosing(sheet));
                return;
            }
            choice.Draw(Choosing(sheet));
            if (last != null) Paper.Word(GoOnAt(sheet), "Go on, day " + last.Day, 24f, true);
            // The choosing writes its own words on this line; the page's come when it has none.
            if (choice.Said.Length == 0) Paper.Write(Box(Choosing(sheet), 0f, 276f, NewChoice.CompactWide, 34f), said, 16f, Paper.Rust);
        }

        private void Choose(Rect sheet, float u)
        {
            Ui.Fill(Box(sheet, Wide * .5f - 1f, 50f, 2f, Tall - 130f), Paper.Fold);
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

            choice.Draw(New_(sheet));
        }
    }
}
