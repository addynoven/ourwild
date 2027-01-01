using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The looks side by side, a picture and a name each; the chosen one has a rim.</summary>
    internal static class LookCards
    {
        private const float Gap = 14f;

        private static Rect Card(Rect at, int i)
        {
            float gap = Gap * Paper.Unit, wide = (at.width - gap * (WorldLooks.All.Length - 1)) / WorldLooks.All.Length;
            return new Rect(at.x + i * (wide + gap), at.y, wide, at.height);
        }

        /// <summary>The look clicked, or null.</summary>
        public static string Click(Rect at, Vector2 point)
        {
            for (int i = 0; i < WorldLooks.All.Length; i++)
                if (Card(at, i).Contains(point))
                    return WorldLooks.All[i].Id;
            return null;
        }

        public static void Draw(Rect at, string chosen)
        {
            float u = Paper.Unit;
            for (int i = 0; i < WorldLooks.All.Length; i++)
            {
                WorldLook look = WorldLooks.All[i];
                Rect card = Card(at, i);
                bool mine = look.Id == chosen;
                var picture = new Rect(card.x + 4f * u, card.y + 4f * u, card.width - 8f * u, (card.width - 8f * u) * 9f / 16f);
                Ui.Panel(new Rect(card.x, card.y, card.width, picture.height + 8f * u), mine ? Paper.Rust : Paper.Fold, 6f * u);
                Texture2D drawn = Resources.Load<Texture2D>("Looks/" + look.Card);
                if (drawn != null) Ui.Picture(picture, drawn, Color.white);
                Paper.Write(new Rect(card.x, picture.yMax + 6f * u, card.width, 28f * u), look.Name, 22f, mine ? Paper.Rust : Paper.Ink);
            }
        }
    }
}
