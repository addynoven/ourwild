using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Paper and ink, as on the map: the sheet, the handwriting, and drawings in pencil and wash.</summary>
    internal static class Paper
    {
        public static readonly Color Sheet = new Color32(239, 228, 204, 255), Ink = new Color32(59, 51, 44, 255),
            Rust = new Color32(168, 67, 47, 255), Pencil = new Color32(124, 115, 106, 255), Fold = new Color32(150, 126, 92, 70);

        private const int Side = 128;
        private static readonly Dictionary<string, Texture2D> drawings = new Dictionary<string, Texture2D>();
        private static Font hand, serif;
        private static Texture2D grain;
        private static GUIStyle style;
        private static readonly GUIContent measured = new GUIContent();

        public static Rect Room
        {
            get
            {
                if (!StudioScreen.Touching) return new Rect(0f, 0f, Screen.width, Screen.height);
                Rect safe = Screen.safeArea;
                return safe.width > 0f && safe.height > 0f
                    ? new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height)
                    : new Rect(0f, 0f, Screen.width, Screen.height);
            }
        }

        /// <summary>A finger's height in pixels, 0 without fingers. A browser knows it from the page, not from the screen.</summary>
        public static float Finger => !StudioScreen.Touching ? 0f
            : WebPage.InBrowser ? Mathf.Max(TouchMath.Finger, TouchMath.Least * StudioScreen.TouchRatio) : TouchMath.Finger;

        /// <summary>The smallest words of the title under fingers, in pixels: no sheet of it has smaller ones.</summary>
        public static float Smallest => Mathf.Max(19f * Mathf.Max(.7f, Mathf.Min(Screen.height / 1080f, Screen.width / 1770f)), Finger * .36f);

        private static float own, least;

        /// <summary>Under fingers a sheet may take a unit of its own (a point, or less to fit) and words get no smaller than the title's.</summary>
        public static void Big(float wide, float high)
        {
            if (!StudioScreen.Touching) return;
            Rect room = Room;
            own = Mathf.Min(Finger / TouchMath.Least, room.width / wide, room.height / high);
            least = Smallest;
        }

        /// <summary>Back to the unit of every other page.</summary>
        public static void Plain() => own = least = 0f;

        /// <summary>One unit of the drawing: a pixel of a screen 720 high (the safe area on touch).</summary>
        public static float Unit
        {
            get
            {
                if (own > 0f) return own;
                Rect room = Room;
                return Mathf.Min(room.height / 720f, room.width / 1180f);
            }
        }

        /// <summary>A sheet in the middle of the screen (the safe area on touch), this large in units.</summary>
        public static Rect Middle(float wide, float high)
        {
            Rect room = Room;
            float u = Unit;
            return new Rect(room.center.x - wide * u * .5f, room.center.y - high * u * .5f, wide * u, high * u);
        }

        public static void Lay(Rect at)
        {
            float u = Unit;
            Ui.Panel(new Rect(at.x + 5f * u, at.y + 9f * u, at.width, at.height), new Color(0f, 0f, 0f, .3f), 10f * u);
            Ui.Panel(at, Sheet, 10f * u);
            Ui.Picture(at, Grain(), Color.white);
        }

        private static Texture2D Grain()
        {
            if (grain != null) return grain;
            grain = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Side * Side];
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float wash = Mathf.PerlinNoise(x * .05f, y * .05f), speck = Noise(x, y);
                pixels[y * Side + x] = new Color32(120, 92, 54, (byte)(wash * 22f + speck * speck * 16f));
            }
            grain.SetPixels32(pixels);
            grain.Apply(false);
            return grain;
        }

        private static float Noise(int x, int y)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263);
                n = (n ^ (n >> 13)) * 1274126177u;
                return ((n ^ (n >> 16)) & 1023u) / 1023f;
            }
        }

        /// <summary>Words on the paper, in handwriting; <paramref name="size"/> in units.</summary>
        public static void Write(Rect at, string what, float size, Color colour, TextAnchor align = TextAnchor.MiddleCenter, bool title = false)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(what)) return;
            Style(size, align, title);
            colour.a *= Ui.Alpha;
            style.normal.textColor = colour;
            GUI.color = Color.white;
            GUI.Label(at, what, style);
        }

        public static float Wide(string what, float size)
        {
            Style(size, TextAnchor.MiddleLeft, false);
            measured.text = what;
            return style.CalcSize(measured).x;
        }

        private static void Style(float size, TextAnchor align, bool title)
        {
            if (hand == null) hand = Resources.Load<Font>("Fonts/PatrickHand-Regular");
            if (serif == null) serif = Resources.Load<Font>("Fonts/Fraunces-Light");
            if (style == null) style = new GUIStyle { wordWrap = true, clipping = TextClipping.Overflow };
            style.font = title ? serif : hand;
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(Mathf.Max(least, size * Unit)));
            style.alignment = align;
        }

        /// <summary>A word to press: ink, rust under the pointer or when chosen, with a stroke under it.</summary>
        public static void Word(Rect at, string what, float size, bool chosen)
        {
            bool over = at.Contains(Event.current.mousePosition);
            Write(at, what, size, chosen || over ? Rust : Ink);
            if (!chosen) return;
            float wide = Wide(what, size);
            Ui.Fill(new Rect(at.center.x - wide * .5f, at.yMax - 2f * Unit, wide, 2f * Unit), Rust);
        }

        public static void Draw(Rect at, Texture2D drawing, float strength = 1f)
        {
            if (drawing != null) Ui.Picture(at, drawing, new Color(1f, 1f, 1f, strength));
        }

        /// <summary>
        /// The picture of a thing as a pencil drawing with a wash of its colour; what has no icon gets our pen
        /// lines. Not from OnGUI: it reads the icon back from the graphics card.
        /// </summary>
        public static Texture2D Drawing(string id, bool found)
        {
            string key = (found ? "1" : "0") + id;
            if (drawings.TryGetValue(key, out Texture2D had) && had != null) return had;
            Texture2D icon = string.IsNullOrEmpty(id) ? null
                : Resources.Load<Texture2D>("Models/" + Items.Of(Blueprints.Of(id) != null ? "blueprint" : JournalRules.ItemOf(id)).Icon);
            return drawings[key] = icon != null ? Sketched(icon, found) : Lines(id, found);
        }

        private static Texture2D Sketched(Texture2D icon, bool found)
        {
            RenderTexture target = RenderTexture.GetTemporary(Side, Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(icon, target);
            RenderTexture.active = target;
            var made = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            made.ReadPixels(new Rect(0, 0, Side, Side), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);

            Color32[] from = made.GetPixels32(), to = new Color32[from.Length];
            float Light(Color32 c) => (c.r * .3f + c.g * .59f + c.b * .11f) / 255f * (c.a / 255f);
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                Color32 c = from[y * Side + x], right = from[y * Side + Math.Min(Side - 1, x + 1)], up = from[Math.Min(Side - 1, y + 1) * Side + x];
                float solid = c.a / 255f;
                float edge = Mathf.Abs(c.a - right.a) / 255f + Mathf.Abs(c.a - up.a) / 255f +
                             (Mathf.Abs(Light(c) - Light(right)) + Mathf.Abs(Light(c) - Light(up))) * 1.6f;
                float line = Mathf.Clamp01(edge * 1.5f) * (.65f + .35f * Noise(x, y));
                // Shade is hatched, as a pencil does it.
                if (solid > .5f && Light(c) < .38f && (x + y) % 6 < 2) line = Mathf.Max(line, .32f);
                if (!found)
                {
                    to[y * Side + x] = new Color32(124, 115, 106, (byte)(line * 120f));
                    continue;
                }
                Color wash = Color.Lerp(c, Sheet, .3f);
                float under = solid * .72f * (.85f + .15f * Noise(x / 5, y / 5)), all = line + under * (1f - line);
                Color mixed = all <= 0f ? Color.clear : (Ink * line + wash * (under * (1f - line))) / all;
                mixed.a = all;
                to[y * Side + x] = mixed;
            }
            made.SetPixels32(to);
            made.Apply(false);
            return made;
        }

        private static Texture2D Lines(string id, bool found)
        {
            var cover = new float[Side * Side];
            float scale = Side / 100f;
            foreach (float[] line in Doodles.Of(id))
                for (int i = 0; i + 3 < line.Length; i += 2)
                {
                    float ax = line[i] * scale, ay = line[i + 1] * scale, bx = line[i + 2] * scale, by = line[i + 3] * scale;
                    float dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
                    for (int y = Math.Max(0, (int)Math.Min(ay, by) - 3); y <= Math.Min(Side - 1, (int)Math.Max(ay, by) + 3); y++)
                    for (int x = Math.Max(0, (int)Math.Min(ax, bx) - 3); x <= Math.Min(Side - 1, (int)Math.Max(ax, bx) + 3); x++)
                    {
                        float px = x - ax, py = y - ay, t = length > 0f ? Mathf.Clamp01((px * dx + py * dy) / length) : 0f;
                        // The hand is not quite steady.
                        float wobble = Mathf.Sin((x + y) * .21f) * .6f;
                        float far = Mathf.Sqrt((px - dx * t) * (px - dx * t) + (py - dy * t) * (py - dy * t)) + wobble;
                        cover[y * Side + x] = Mathf.Max(cover[y * Side + x], Mathf.Clamp01(2.1f - far));
                    }
                }
            var pixels = new Color32[Side * Side];
            Color32 ink = found ? (Color32)Ink : (Color32)Pencil;
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float a = cover[y * Side + x] * (.75f + .25f * Noise(x, y)) * (found ? 1f : .4f);
                // Textures go from the bottom up, the drawing from the top down.
                pixels[(Side - 1 - y) * Side + x] = new Color32(ink.r, ink.g, ink.b, (byte)(a * 255f));
            }
            var made = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            made.SetPixels32(pixels);
            made.Apply(false);
            return made;
        }
    }
}
