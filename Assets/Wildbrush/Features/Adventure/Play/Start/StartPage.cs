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
        private readonly PersonRow people = new PersonRow();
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

        private static Rect GoOn(Rect sheet) => Box(sheet, 90f, 326f, 300f, 52f);
        private static Rect People(Rect sheet) => Box(sheet, 40f, 416f, 420f, 114f);
        private static Rect New_(Rect sheet) => Box(sheet, 540f, 40f, NewChoice.Wide, NewChoice.High);

        public bool Tick(Keyboard keys, Mouse mouse)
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
            Rect sheet = Paper.Middle(Wide, High);
            bool setOut = choice.Click(New_(sheet), at);
            if (people.Click(People(sheet), at)) return true;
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
            else if (setOut) New();
            return true;
        }

        private void New()
        {
            said = "";
            if (choice.Ready(File.Exists(Kept), out int number, out string code)) making = new LandMaking(number, code);
        }

        /// <summary>One step of the land a frame, and the ink follows.</summary>
        private bool Make()
        {
            if (!making.Step(Time.unscaledDeltaTime)) return true;
            LandMaking done = making;
            done.Stop();
            making = null;
            try
            {
                studio.Gently = true;
                try { Begin(studio, done, choice.Season); }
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
        public static void Begin(StudioScreen studio, LandMaking land, Season season, string path = null)
        {
            path ??= Kept;
            land.World.Season = season;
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
            float came = Ui.Come(Time.unscaledTime - opened, .25f), u = Paper.Unit;
            Rect sheet = Paper.Middle(Wide, High);
            Ui.Alpha = came;
            Paper.Lay(sheet);
            if (making != null) making.Draw(Box(sheet, 100f, 100f, Wide - 200f, 400f));
            else Choose(sheet, u);
            Paper.Write(Box(sheet, 100f, 540f, Wide - 200f, 34f), said.Length > 0 ? said : choice.Said, 22f, Paper.Rust);
            Ui.Alpha = 1f;
        }

        private void Choose(Rect sheet, float u)
        {
            Ui.Fill(Box(sheet, Wide * .5f - 1f, 50f, 2f, 470f), Paper.Fold);
            Paper.Write(Box(sheet, 40f, 26f, 420f, 50f), "Go on", 40f, Paper.Ink, TextAnchor.MiddleCenter, true);
            if (last == null)
            {
                Paper.Draw(Box(sheet, 160f, 106f, 180f, 180f), Paper.Drawing("Cabin", false));
                Paper.Write(Box(sheet, 40f, 296f, 420f, 34f), "No adventure yet.", 24f, Paper.Pencil);
            }
            else
            {
                Rect frame = Box(sheet, 118f, 92f, 244f, 156f);
                if (picture != null)
                {
                    Ui.Panel(new Rect(frame.x - 6f * u, frame.y - 6f * u, frame.width + 12f * u, frame.height + 12f * u), Color.white, 4f * u);
                    Ui.Picture(frame, picture, Color.white);
                }
                else Paper.Draw(Box(sheet, 162f, 92f, 156f, 156f), Paper.Drawing("Cabin", true));
                Paper.Write(Box(sheet, 40f, 260f, 420f, 32f), "Day " + last.Day + ", " + JournalRules.Hours(last.Played), 28f, Paper.Ink);
                Paper.Write(Box(sheet, 40f, 292f, 420f, 26f), last.Code, 20f, Paper.Pencil);
                Paper.Word(GoOn(sheet), "Go on", 34f, true);
            }
            Paper.Write(Box(sheet, 40f, 388f, 420f, 26f), "who you are", 22f, Paper.Pencil);
            people.Draw(People(sheet));

            choice.Draw(New_(sheet));
        }
    }
}
