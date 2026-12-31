using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The sketchbook (L). First the day and the quiet goal of now, then a double page for every drawing: on
    /// the left the thing, on the right what is known of it. A and D, the arrows or a click turn the pages.
    /// </summary>
    internal sealed class BookPage : IStudioPage, IPaperPage
    {
        private const float Wide = 1040f, High = 640f;
        private static readonly string[] tabs = { "Today", "Plants", "Mushrooms", "Fish", "Animals", "Places", "Finds" };
        /// <summary>Where the book was left, to fall open there again.</summary>
        private static int at;

        private readonly AdventurePlay play;
        private List<Sketch> sketches;
        private StudioScreen studio;
        private readonly List<int> row = new List<int>();
        private Texture2D big;
        private readonly Dictionary<int, Texture2D> small = new Dictionary<int, Texture2D>();
        private float turned, opened;

        public BookPage(AdventurePlay play) => this.play = play;

        public bool Typing => false;

        public void Open(StudioScreen screen)
        {
            studio = screen;
            sketches = JournalRules.Pages(play.State, play.World);
            opened = Time.unscaledTime;
            Turn(Mathf.Clamp(at, 0, sketches.Count));
        }

        public void Close() { }

        /// <summary>Page 0 is today; page n shows drawing n - 1.</summary>
        private void Turn(int to)
        {
            at = Mathf.Clamp(to, 0, sketches.Count);
            turned = Time.unscaledTime;
            row.Clear();
            small.Clear();
            big = null;
            if (at == 0) return;
            Sketch here = sketches[at - 1];
            big = Paper.Drawing(here.Id, here.Found);
            for (int i = 0; i < sketches.Count; i++)
            {
                if (sketches[i].Chapter != here.Chapter) continue;
                row.Add(i + 1);
                small[i + 1] = Paper.Drawing(sketches[i].Id, sketches[i].Found);
            }
        }

        private static Rect Box(Rect sheet, float x, float y, float w, float h)
        {
            float u = Paper.Unit;
            return new Rect(sheet.x + x * u, sheet.y + y * u, w * u, h * u);
        }

        private static Rect Tab(Rect sheet, int i) => Box(sheet, 30f + i * 140f, 18f, 140f, 34f);
        private static Rect Back(Rect sheet) => Box(sheet, 8f, 270f, 46f, 80f);
        private static Rect On(Rect sheet) => Box(sheet, Wide - 54f, 270f, 46f, 80f);
        private static Rect Leave(Rect sheet) => Box(sheet, 600f, 560f, 340f, 36f);

        private Rect Thumb(Rect sheet, int i)
        {
            float step = Mathf.Min(44f, (Wide - 80f) / Mathf.Max(1, row.Count));
            return Box(sheet, Wide * .5f - row.Count * step * .5f + i * step, 566f, step, 44f);
        }

        private bool scrubbing;

        private static bool Reaches(Rect at, Vector2 point) => (StudioScreen.Touching ? TouchMath.Grow(at, TouchMath.Finger) : at).Contains(point);

        /// <summary>The whole row of small pictures.</summary>
        private Rect Strip(Rect sheet)
        {
            if (row.Count == 0) return default;
            Rect first = Thumb(sheet, 0), final = Thumb(sheet, row.Count - 1);
            return Rect.MinMaxRect(first.xMin, first.yMin, final.xMax, final.yMax);
        }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            if (keys != null)
            {
                if (keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame) Turn(at - 1);
                if (keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame) Turn(at + 1);
            }
            if (mouse == null) return true;
            bool finger = StudioScreen.Touching, pressed = mouse.leftButton.wasPressedThisFrame;
            if (!pressed && !(finger && mouse.leftButton.isPressed && scrubbing)) return true;
            Vector2 p = mouse.position.ReadValue();
            var point = new Vector2(p.x, Screen.height - p.y);
            Rect sheet = Paper.Middle(Wide, High);
            // Under a finger the small pictures are one strip to slide along: it turns to the one under it.
            if (pressed) scrubbing = finger && row.Count > 0 && TouchMath.Grow(Strip(sheet), TouchMath.Finger).Contains(point);
            if (scrubbing)
            {
                Rect strip = Strip(sheet);
                int under = Mathf.Clamp((int)((point.x - strip.x) / strip.width * row.Count), 0, row.Count - 1);
                if (row[under] != at) Turn(row[under]);
                return true;
            }
            for (int i = 0; i < tabs.Length; i++)
                if (Reaches(Tab(sheet, i), point))
                {
                    int first = sketches.FindIndex(s => (int)s.Chapter == i - 1);
                    Turn(first + 1);
                    return true;
                }
            for (int i = 0; i < row.Count; i++)
                if (!finger && Thumb(sheet, i).Contains(point))
                {
                    Turn(row[i]);
                    return true;
                }
            if (Reaches(Back(sheet), point)) Turn(at - 1);
            else if (Reaches(On(sheet), point)) Turn(at + 1);
            else if (at == 0 && Reaches(Leave(sheet), point))
            {
                // This shuts the book as well; the adventure is saved on the way.
                studio.EndAdventure();
                return false;
            }
            return true;
        }

        public void Draw()
        {
            Rect sheet = Paper.Middle(Wide, High);
            float u = Paper.Unit;
            Ui.Alpha = Ui.Come(Time.unscaledTime - opened, .2f);
            Paper.Lay(sheet);
            Ui.Fill(Box(sheet, Wide * .5f - 1f, 64f, 2f, 490f), Paper.Fold);
            int chapter = at == 0 ? 0 : (int)sketches[at - 1].Chapter + 1;
            for (int i = 0; i < tabs.Length; i++) Paper.Word(Tab(sheet, i), tabs[i], 22f, i == chapter);
            if (at > 0) Paper.Word(Back(sheet), "<", 40f, false);
            if (at < sketches.Count) Paper.Word(On(sheet), ">", 40f, false);
            // The ink of a fresh page comes up softly.
            Ui.Alpha *= Ui.Come(Time.unscaledTime - turned, .22f);
            if (at == 0) Today(sheet);
            else One(sheet, sketches[at - 1]);
            Ui.Alpha = 1f;
        }

        private void Today(Rect sheet)
        {
            AdventureState state = play.State;
            int drawings = 0;
            foreach (Sketch sketch in sketches)
                if (sketch.Found)
                    drawings++;
            Paper.Write(Box(sheet, 60f, 130f, 400f, 70f), "Day " + state.Day, 54f, Paper.Ink, TextAnchor.MiddleCenter, true);
            Paper.Write(Box(sheet, 60f, 215f, 400f, 36f), JournalRules.Hours(state.Played) + " in the valley", 24f, Paper.Pencil);
            Paper.Write(Box(sheet, 60f, 255f, 400f, 36f), drawings == 1 ? "one drawing so far" : drawings + " drawings so far", 24f, Paper.Pencil);
            Paper.Draw(Box(sheet, 180f, 330f, 160f, 160f), Paper.Drawing("Cabin", true), .85f);
            Paper.Write(Box(sheet, 60f, 500f, 400f, 34f), state.Code, 20f, Paper.Rust);

            Goal now = Goals.Now(state);
            Paper.Write(Box(sheet, 580f, 110f, 380f, 34f), "For now", 24f, Paper.Rust);
            Paper.Write(Box(sheet, 580f, 150f, 380f, 130f), now.Words, 34f, Paper.Ink);
            float y = 310f;
            foreach (Goal goal in Goals.Open(state))
            {
                if (goal == now) continue;
                if (y == 310f) Paper.Write(Box(sheet, 580f, y - 4f, 380f, 30f), "or, whenever you like", 20f, Paper.Rust);
                y += 40f;
                Paper.Write(Box(sheet, 560f, y - 8f, 420f, 40f), goal.Words, 20f, Paper.Pencil);
                if (y > 450f) break;
            }
            Paper.Word(Leave(sheet), "leave to my own world", 24f, false);
        }

        private void One(Rect sheet, in Sketch sketch)
        {
            Paper.Draw(Box(sheet, 100f, 130f, 340f, 340f), big);
            if (!sketch.Found)
            {
                Paper.Write(Box(sheet, 100f, 240f, 340f, 120f), "?", 96f, Paper.Pencil);
                Paper.Write(Box(sheet, 580f, 220f, 380f, 60f), "?", 48f, Paper.Pencil);
                Paper.Write(Box(sheet, 580f, 290f, 380f, 40f), "Not found yet.", 24f, Paper.Pencil);
            }
            else
            {
                Paper.Write(Box(sheet, 580f, 110f, 390f, 70f), sketch.Name, 40f, Paper.Ink, TextAnchor.MiddleCenter, true);
                Paper.Write(Box(sheet, 590f, 200f, 370f, 130f), sketch.Words, 28f, Paper.Ink);
                float y = 370f;
                void Line(string words)
                {
                    Paper.Write(Box(sheet, 580f, y, 390f, 32f), words, 22f, Paper.Pencil);
                    y += 34f;
                }
                if (sketch.Day > 0) Line("first found on day " + sketch.Day);
                if (sketch.Count > 0)
                    Line(sketch.Chapter == Chapter.Animals ? (sketch.Count == 1 ? "met on one day" : "met on " + sketch.Count + " days")
                        : sketch.Chapter == Chapter.Places ? "seen here: " + sketch.Count : "so far: " + sketch.Count);
                if (sketch.Best > 0) Line("heaviest: " + JournalRules.Weight(sketch.Best));
            }
            for (int i = 0; i < row.Count; i++)
            {
                Rect thumb = Thumb(sheet, i);
                Sketch other = sketches[row[i] - 1];
                if (row[i] == at) Ui.Panel(thumb, Paper.Fold, 8f * Paper.Unit);
                if (small.TryGetValue(row[i], out Texture2D picture))
                    Paper.Draw(new Rect(thumb.x + 2f, thumb.y + (thumb.height - thumb.width) * .5f + 2f, thumb.width - 4f, thumb.width - 4f), picture);
                if (!other.Found) Paper.Write(thumb, "?", 20f, Paper.Pencil);
            }
        }
    }
}
