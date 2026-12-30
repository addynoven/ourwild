// The one place the newer controls are drawn (the app's buttons and menu, the sharing boxes, the Sky panel):
// panel, button, label, field and list. A new look replaces this file. Nothing here uses Unity's grey skin.
using UnityEngine;

namespace Wildbrush.Studio
{
    internal static class Ui
    {
        public static readonly Color Ink = new Color32(246, 236, 214, 255), Night = new Color32(15, 24, 48, 175),
            Gold = new Color32(243, 205, 131, 255), Brown = new Color32(51, 40, 26, 255), Plum = new Color32(43, 26, 38, 246),
            Well = new Color32(20, 11, 18, 255), Shade = new Color(.08f, .05f, .12f, 1f);

        private static GUIStyle words, typing;
        private static Font face;

        public static void Panel(Rect at, Color colour, float radius = 14f) => Draw(at, colour, 0f, radius);

        /// <summary>A rim round something: the one now chosen, or the box of a field.</summary>
        public static void Rim(Rect at, Color colour, float thick, float radius) => Draw(at, colour, thick, radius);

        private static void Draw(Rect at, Color colour, float border, float radius)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.color = Color.white;
            GUI.DrawTexture(at, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, border, radius);
        }

        public static void Label(Rect at, string what, float size, Color colour, TextAnchor align = TextAnchor.MiddleCenter)
        {
            if (words == null)
            {
                face = Resources.Load<Font>("Fonts/Figtree-Medium");
                words = new GUIStyle { wordWrap = true, clipping = TextClipping.Overflow };
            }
            words.font = face != null ? face : GUI.skin.font;
            words.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            words.alignment = align;
            words.normal.textColor = colour;
            GUI.color = Color.white;
            GUI.Label(at, what, words);
        }

        /// <summary>A button of IMGUI's own events. True when pressed.</summary>
        public static bool Button(Rect at, string what, float size = 15f, bool gold = false)
        {
            Panel(at, gold ? Gold : Night);
            Label(at, what, size, gold ? Brown : Ink);
            return GUI.Button(at, GUIContent.none, GUIStyle.none);
        }

        /// <summary>A line to write on; touching it brings the phone's keyboard.</summary>
        public static string Field(Rect at, string text, int most, float size = 17f)
        {
            Panel(at, Well, 10f);
            if (typing == null)
                typing = new GUIStyle { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(10, 10, 0, 0) };
            typing.font = face != null ? face : GUI.skin.font;
            typing.fontSize = Mathf.RoundToInt(size);
            typing.normal.textColor = typing.focused.textColor = typing.hover.textColor = typing.active.textColor = Ink;
            return GUI.TextField(at, text, most, typing);
        }

        /// <summary>The place of the i-th of a list's entries, in this many columns from (x, y).</summary>
        public static Rect List(int i, int columns, float x, float y, float wide, float high = 48f, float gap = 6f) =>
            new Rect(x + i % columns * (wide + gap), y + i / columns * (high + gap), wide, high);
    }
}
