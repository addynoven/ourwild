using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A letter or a plan, held up to read. A click, E, Enter or Esc puts it away.</summary>
    internal sealed class LetterPage : IStudioPage, IPaperPage
    {
        private const float Wide = 540f, High = 640f;

        private readonly string id;
        private readonly string title, words;
        private Texture2D drawing;
        private float opened;

        public LetterPage(AdventurePlay play, string id)
        {
            this.id = id;
            (title, words) = LetterWords.Of(id);
        }

        public bool Typing => false;

        public void Open(StudioScreen studio)
        {
            opened = Time.unscaledTime;
            drawing = Blueprints.Of(id) != null ? Paper.Drawing(id, true) : null;
        }

        public void Close() { }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            // Not at once: the click or key that picked it up must not put it away again.
            if (Time.unscaledTime - opened < .4f) return true;
            return !(mouse != null && mouse.leftButton.wasPressedThisFrame || keys != null && (keys.enterKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame));
        }

        public void Draw()
        {
            float came = Ui.Come(Time.unscaledTime - opened, .3f);
            Rect sheet = Paper.Middle(Wide, High);
            float u = Paper.Unit;
            // It rises a little into the hands.
            sheet.y += (1f - came) * (1f - came) * 40f * u;
            Ui.Alpha = came;
            Paper.Lay(sheet);
            Paper.Write(new Rect(sheet.x + 50f * u, sheet.y + 40f * u, sheet.width - 100f * u, 80f * u), title, 34f, Paper.Ink);
            Paper.Write(new Rect(sheet.x + 60f * u, sheet.y + 140f * u, sheet.width - 120f * u, 330f * u), words, 28f, Paper.Ink, TextAnchor.UpperLeft);
            if (drawing != null) Paper.Draw(new Rect(sheet.center.x - 65f * u, sheet.yMax - 190f * u, 130f * u, 130f * u), drawing);
            Paper.Write(new Rect(sheet.x, sheet.yMax - 50f * u, sheet.width, 30f * u), StudioScreen.Touching ? "tap to put it away" : "click or E to put it away", 18f, Paper.Pencil);
            Ui.Alpha = 1f;
        }
    }
}
