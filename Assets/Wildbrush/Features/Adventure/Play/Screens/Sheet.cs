using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>
    /// A sheet of cream paper to draw on in its own units, 1560 by 880, and what on it can be pressed. The
    /// pointer and the arrow keys share one mark, which glides from spot to spot. Only while repainting.
    /// </summary>
    internal sealed class Sheet
    {
        public const float Wide = 1560f, Tall = 880f, Left = 72f, Right = Wide - 72f;
        private const float DeskWide = 1680f, DeskTall = 950f;

        public static readonly Color Ink = new Color32(48, 40, 34, 255), Soft = new Color32(92, 79, 67, 255),
            Paper = new Color32(244, 236, 220, 255), Rust = new Color32(148, 52, 36, 255), Thin = new Color32(48, 40, 34, 90),
            Gold = new Color32(247, 207, 139, 255);

        private struct Spot
        {
            public string Group, What;
            public Rect Seen;
        }

        private readonly List<Spot> spots = new List<Spot>();
        private readonly List<Box> boxes = new List<Box>();
        private float scale = 1f;
        private Vector2 origin, clip;
        private bool clipped;
        private Rect window, mark, markTo;
        private float markShown;
        private static Texture2D grain;

        public string Group { get; private set; }
        public string What { get; private set; }
        /// <summary>The mark was moved by keys, not by the pointer.</summary>
        public bool ByKeys { get; private set; }

        public float Scale => scale;

        public void Lay(float rise)
        {
            scale = Mathf.Min(Screen.height / DeskTall, Screen.width / DeskWide);
            origin = new Vector2((Screen.width - Wide * scale) / 2f, (Screen.height - Tall * scale) / 2f + rise * scale);
            spots.Clear();
            boxes.Clear();
            Rect paper = At(0f, 0f, Wide, Tall);
            for (int i = 3; i > 0; i--)
                Ui.Panel(new Rect(paper.x - i * 3f * scale, paper.y + i * 3f * scale, paper.width + i * 6f * scale, paper.height + i * 4f * scale),
                    new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, .12f), (10f + i * 4f) * scale);
            Ui.Panel(paper, Paper, 8f * scale);
            Ui.Picture(paper, Grain(), Color.white);
            Glide();
        }

        /// <summary>Paper is never one colour: soft clouds in it, a little darker to the edges.</summary>
        private static Texture2D Grain()
        {
            if (grain != null) return grain;
            const int w = 312, h = 176;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cloud = Mathf.PerlinNoise(x * .021f + 3f, y * .021f) * .6f + Mathf.PerlinNoise(x * .33f, y * .29f + 9f) * .4f;
                    float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)) / 26f;
                    float dark = Mathf.Max(0f, cloud - .45f) * .13f + .05f * Mathf.Pow(1f - Mathf.Clamp01(edge), 2f);
                    pixels[y * w + x] = new Color32(122, 92, 58, (byte)(255f * Mathf.Clamp01(dark)));
                }
            grain = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            grain.SetPixels32(pixels);
            grain.Apply(false);
            return grain;
        }

        public Rect At(float x, float y, float w, float h) =>
            new Rect(origin.x - clip.x + x * scale, origin.y - clip.y + y * scale, w * scale, h * scale);

        /// <summary>Until <see cref="Unclip"/> nothing is drawn or pressed outside of this.</summary>
        public void Clip(float x, float y, float w, float h)
        {
            window = At(x, y, w, h);
            GUI.BeginClip(window);
            clip = window.position;
            clipped = true;
        }

        public void Unclip()
        {
            GUI.EndClip();
            clip = Vector2.zero;
            clipped = false;
        }

        // ---- what can be pressed ----

        public void Press(string group, string what, float x, float y, float w, float h)
        {
            Rect at = At(x, y, w, h);
            at.position += clip;
            Rect seen = at;
            if (clipped)
            {
                seen = Rect.MinMaxRect(Mathf.Max(at.xMin, window.xMin), Mathf.Max(at.yMin, window.yMin), Mathf.Min(at.xMax, window.xMax), Mathf.Min(at.yMax, window.yMax));
                if (seen.width <= 0f || seen.height <= 0f) seen = new Rect(-9999f, -9999f, 0f, 0f);
            }
            spots.Add(new Spot { Group = group, What = what, Seen = seen });
            boxes.Add(new Box(x, y, w, h));
            if (On(group, what)) markTo = seen;
        }

        public bool On(string group, string what) => Group == group && What == what;

        private readonly List<Rect> reach = new List<Rect>();

        /// <summary>The spot under the pointer, or false. A finger reaches a little further than a pointer.</summary>
        public bool Under(Vector2 at, out string group, out string what)
        {
            int found = -1;
            if (StudioScreen.Touching)
            {
                reach.Clear();
                foreach (Spot spot in spots) reach.Add(spot.Seen);
                found = TouchMath.Pick(reach, at, TouchMath.Finger);
            }
            // The last drawn lies on top.
            else
                for (int i = spots.Count - 1; i >= 0 && found < 0; i--)
                    if (spots[i].Seen.Contains(at))
                        found = i;
            if (found >= 0)
            {
                group = spots[found].Group;
                what = spots[found].What;
                return true;
            }
            group = what = null;
            return false;
        }

        public void Mark(string group, string what, bool byKeys)
        {
            Group = group;
            What = what;
            ByKeys = byKeys;
        }

        public bool Has(string group, string what)
        {
            foreach (Spot spot in spots)
                if (spot.Group == group && spot.What == what)
                    return true;
            return false;
        }

        /// <summary>Where a spot is on the screen; a middle of the sheet when it is not there.</summary>
        public Rect Where(string group, string what, Rect otherwise)
        {
            foreach (Spot spot in spots)
                if (spot.Group == group && spot.What == what && spot.Seen.width > 0f)
                    return spot.Seen;
            return otherwise;
        }

        /// <summary>One step with the arrow keys. False when there is nothing that way.</summary>
        public bool Step(int right, int down)
        {
            int from = spots.FindIndex(s => s.Group == Group && s.What == What);
            int to;
            if (from < 0) to = spots.FindIndex(s => s.Group != "tab");
            else to = Arrows.Next(boxes, boxes[from], right, down);
            if (to < 0 || to >= spots.Count) return false;
            Mark(spots[to].Group, spots[to].What, true);
            return true;
        }

        /// <summary>The soft shade under the spot one is at. It glides, and is gone where there is none.</summary>
        private void Glide()
        {
            bool any = Group != null && markTo.width > 0f;
            float step = Time.unscaledDeltaTime;
            markShown = Ui.Still ? any ? 1f : 0f : Mathf.MoveTowards(markShown, any ? 1f : 0f, step / .1f);
            if (any)
            {
                float near = Ui.Still || mark.width <= 0f || markShown < .05f ? 1f : 1f - Mathf.Exp(-step * 28f);
                mark = new Rect(Vector2.Lerp(mark.position, markTo.position, near), Vector2.Lerp(mark.size, markTo.size, near));
            }
            if (markShown > 0f) Ui.Panel(mark, new Color(Ink.r, Ink.g, Ink.b, .1f * markShown), 8f * scale);
            markTo = default;
        }

        /// <summary>Over everything: a line of ink under the spot, while one goes by keys.</summary>
        public void Underline()
        {
            if (!ByKeys || markShown <= 0f) return;
            float thick = Mathf.Max(2f, 3f * scale), in_ = 8f * scale;
            Ui.Panel(new Rect(mark.x + in_, mark.yMax - thick, mark.width - in_ * 2f, thick), new Color(Ink.r, Ink.g, Ink.b, .85f * markShown), thick / 2f);
        }

        // ---- drawing ----

        public void Text(float x, float y, float w, float h, string words, float size, Color colour, TextAnchor align = TextAnchor.UpperLeft) =>
            Ui.Label(At(x, y, w, h), words, size * scale, colour, align, false);

        public void Name(float x, float y, string words, float size, Color colour, TextAnchor align = TextAnchor.UpperLeft, float w = 700f) =>
            Ui.Name(At(x, y, w, size * 1.35f), words, size * scale, colour, align, false);

        public float NameWide(string words, float size) => Ui.NameWide(words, size * scale) / scale;

        /// <summary>The name, smaller when it would not fit.</summary>
        public void NameFit(float x, float y, string words, float size, float most, Color colour, TextAnchor align = TextAnchor.UpperLeft)
        {
            float wide = NameWide(words, size);
            float fit = wide > most ? size * most / wide : size;
            Ui.Name(At(x, y + (size - fit) * .7f, most, fit * 1.35f), words, fit * scale, colour, align, false);
        }

        public void Fill(float x, float y, float w, float h, Color colour, float round = 0f)
        {
            if (round > 0f) Ui.Panel(At(x, y, w, h), colour, round * scale);
            else Ui.Fill(At(x, y, w, h), colour);
        }

        /// <summary>A thin line of ink, never thinner than a pixel. Straight across or down.</summary>
        public void Line(float x, float y, float x1, float y1, Color colour, float thick = 1.4f)
        {
            Rect at = At(x, y, x1 - x, y1 - y);
            float t = Mathf.Max(1f, thick * scale);
            if (x1 - x >= y1 - y) Ui.Fill(new Rect(at.x, at.y - t / 2f, at.width, t), colour);
            else Ui.Fill(new Rect(at.x - t / 2f, at.y, t, at.height), colour);
        }

        /// <summary>A box as one draws it with a ruler: the lines cross a little at the corners.</summary>
        public void Ruled(Box box, Color colour, float thick = 2f, float over = 5f, bool dashed = false)
        {
            Stroke(box.X - over, box.Y, box.X + box.W + over, box.Y, colour, thick, dashed);
            Stroke(box.X - over, box.Y + box.H, box.X + box.W + over, box.Y + box.H, colour, thick, dashed);
            Stroke(box.X, box.Y - over, box.X, box.Y + box.H + over, colour, thick, dashed);
            Stroke(box.X + box.W, box.Y - over, box.X + box.W, box.Y + box.H + over, colour, thick, dashed);
        }

        private void Stroke(float x, float y, float x1, float y1, Color colour, float thick, bool dashed)
        {
            if (!dashed)
            {
                Line(x, y, x1, y1, colour, thick);
                return;
            }
            bool across = x1 - x >= y1 - y;
            float length = across ? x1 - x : y1 - y;
            for (float at = 0f; at < length; at += 15f)
            {
                float to = Mathf.Min(length, at + 9f);
                if (across) Line(x + at, y, x + to, y, colour, thick);
                else Line(x, y + at, x, y + to, colour, thick);
            }
        }

        /// <summary>The picture of a thing; a soft round shape with its first letter while there is none.</summary>
        public void Icon(string item, float x, float y, float size, float strength = 1f) => Icon(item, At(x, y, size, size), strength);

        public static void Icon(string item, Rect at, float strength = 1f)
        {
            Texture2D picture = Icons.Of(item);
            if (picture != null)
            {
                Ui.Picture(at, picture, new Color(1f, 1f, 1f, strength));
                return;
            }
            ItemInfo info = Items.Of(item);
            Color shade = Icons.Shade(info.Kind);
            float in_ = at.width * .1f;
            Ui.Draw(new Rect(at.x + in_, at.y + in_, at.width - in_ * 2f, at.height - in_ * 2f), "knob", new Color(shade.r, shade.g, shade.b, strength));
            string letter = Icons.Letter(info.Name);
            Ui.Name(at, letter, at.height * .42f, new Color(Ink.r, Ink.g, Ink.b, strength), TextAnchor.MiddleCenter, false);
        }

        /// <summary>A word one can press. Chosen, it lies on the gold stroke. Returns its width.</summary>
        public float Word(string group, string what, float x, float y, string words, float size, bool chosen, float come = 1f)
        {
            float wide = NameWide(words, size), high = size * 1.35f;
            if (chosen) Ui.Stroke(At(x, y + 2f, wide, high - 4f), words.Length, come);
            Ui.Name(At(x, y, wide, high), words, size * scale, chosen ? Ui.Night : Ink, TextAnchor.MiddleCenter, false);
            Press(group, what, x - 14f, y - 8f, wide + 28f, high + 16f);
            return wide;
        }

        /// <summary>The one clear deed of a page: ink on gold; without gold while it cannot be done. A second,
        /// quieter one lies in a thin frame.</summary>
        public float Button(string group, string what, float x, float y, string words, bool can, bool quiet = false)
        {
            const float size = 27f, high = 58f;
            float wide = NameWide(words, size) + 56f;
            if (can && !quiet) Ui.Stroke(At(x + 24f, y + 11f, wide - 48f, 36f), words.Length);
            else Ruled(new Box(x, y, wide, high), can ? Soft : Thin, 1.4f, 0f, !can);
            Ui.Name(At(x, y, wide, high), words, size * scale, can ? Ink : Soft, TextAnchor.MiddleCenter, false);
            if (can) Press(group, what, x - 4f, y - 4f, wide + 8f, high + 8f);
            return wide;
        }

        /// <summary>A line of ink that fills from the left.</summary>
        public void Filling(float x, float y, float w, float share)
        {
            Fill(x, y - 3f, w, 6f, new Color(Ink.r, Ink.g, Ink.b, .16f), 3f);
            if (share > 0f) Fill(x, y - 3f, Mathf.Max(6f, w * share), 6f, Ink, 3f);
        }
    }

    /// <summary>A long list in a window: it follows the mark and the wheel, softly.</summary>
    internal sealed class Slide
    {
        public float Now { get; private set; }
        private float want;

        public void By(float units) => want += units;

        /// <summary>Bring this stretch of the list into the window.</summary>
        public void Show(float from, float to, float window)
        {
            if (from < want) want = from;
            else if (to > want + window) want = to - window;
        }

        public void Tick(float length, float window)
        {
            want = Mathf.Clamp(want, 0f, Mathf.Max(0f, length - window));
            Now = Ui.Still || Mathf.Abs(Now - want) < .3f ? want : Mathf.Lerp(Now, want, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f));
        }
    }

    /// <summary>The pictures of things: Resources/Models, 128 pixels.</summary>
    internal static class Icons
    {
        private static readonly Dictionary<string, Texture2D> had = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> letters = new Dictionary<string, string>(StringComparer.Ordinal);

        public static Texture2D Of(string item)
        {
            item ??= "";
            if (!had.TryGetValue(item, out Texture2D picture)) had[item] = picture = Resources.Load<Texture2D>("Models/" + Items.Of(item).Icon);
            return picture;
        }

        public static string Letter(string name)
        {
            name ??= "";
            if (!letters.TryGetValue(name, out string letter)) letters[name] = letter = name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "?";
            return letter;
        }

        public static Color Shade(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Material: return new Color32(203, 178, 143, 255);
                case ItemKind.Food: return new Color32(214, 158, 150, 255);
                case ItemKind.Plant: return new Color32(168, 188, 150, 255);
                case ItemKind.Mushroom: return new Color32(208, 172, 140, 255);
                case ItemKind.Fish: return new Color32(155, 183, 192, 255);
                case ItemKind.Seed: return new Color32(196, 190, 146, 255);
                case ItemKind.Meal: return new Color32(222, 180, 130, 255);
                case ItemKind.Tool: return new Color32(178, 176, 172, 255);
                default: return new Color32(190, 172, 196, 255);
            }
        }
    }
}
