// The app's own buttons over the game, laid out like the web page's (touch.js). Sizes are
// density-independent points (160 to the inch); all stands inside the safe area.
#if !UNITY_WEBGL || UNITY_EDITOR
// The app only: in a browser the page does this.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Wildbrush.World;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Wildbrush.Studio
{
    /// <summary>Reads the fingers, tells the studio what they mean, and draws what may be pressed.</summary>
    public sealed partial class TouchOverlay : MonoBehaviour
    {
        /// <summary>A thing to press or hold, in points, y from the top of the screen.</summary>
        private sealed class Key
        {
            public Rect At;
            public string Words = "", Icon;
            public bool Round, Gold;
            /// <summary>Not to be seen or not yet: <see cref="Alpha"/> fades it; a Shut key lets the finger through.</summary>
            public bool Shut;
            public float Alpha = 1f;
            /// <summary>Held: down and up are told. Otherwise pressed when the finger lifts on it.</summary>
            public Action Down, Up, Tap;
        }

        private static readonly Color Ink = new Color32(246, 236, 214, 255), Night = new Color32(15, 24, 48, 175),
            GoldColor = new Color32(243, 205, 131, 255), Brown = new Color32(51, 40, 26, 255), Panel = new Color32(43, 26, 38, 242);

        private StudioScreen studio;
        private AppSharing sharing;
        private StudioScreen.TouchState state;
        private readonly List<Key> keys = new List<Key>();
        private readonly Dictionary<int, Key> held = new Dictionary<int, Key>();
        private readonly Dictionary<int, Vector2> looks = new Dictionary<int, Vector2>();
        private PaintGesture brush;
        private int thumb = -1, sizing = -1, pointing = -1;
        private bool menu, more, asking;
        private Vector2 knob;
        private float point, told;
        private Rect safe;
        private string mode = "";
        private GUIStyle words;
        private Texture2D disc, ring;
        private readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        private TouchScreenKeyboard typing;

        public static TouchOverlay Open(StudioScreen studio, AppSharing sharing)
        {
            var overlay = new GameObject("Touch").AddComponent<TouchOverlay>();
            overlay.studio = studio;
            overlay.sharing = sharing;
            sharing.Overlay = overlay;
            studio.Touch("on 1 " + (Screen.dpi > 0f ? Screen.dpi / 160f : 2f).ToString(System.Globalization.CultureInfo.InvariantCulture) + " 1");
            return overlay;
        }

        private void Awake()
        {
            disc = Disc(96, 0f);
            ring = Disc(96, .93f);
            brush = new PaintGesture
            {
                Pointer = (word, x, y) => Say(word, x / Screen.width, y / Screen.height),
                Pinch = (x, y, spread, turn) => Say("pinch", x / Screen.width, y / Screen.height, spread, turn)
            };
        }

        private void Say(string verb, params float[] numbers)
        {
            var line = new System.Text.StringBuilder(verb);
            foreach (float n in numbers) line.Append(' ').Append(n.ToString(System.Globalization.CultureInfo.InvariantCulture));
            studio.Touch(line.ToString());
        }

        private void Update()
        {
            point = Screen.dpi > 0f ? Screen.dpi / 160f : 2f;
            // A small screen still fits the whole layout, 640 by 340 points.
            point = Mathf.Min(point, Screen.safeArea.width / 640f, Screen.safeArea.height / 340f);
            safe = new Rect(Screen.safeArea.x / point, (Screen.height - Screen.safeArea.yMax) / point,
                Screen.safeArea.width / point, Screen.safeArea.height / point);
            brush.Slip = 9f * point;
            state = studio.Shown();
            if (state.mode != mode)
            {
                // What was held in one mode is let go in the next.
                if (thumb >= 0) Rest();
                held.Clear();
                looks.Clear();
                menu = more = asking = false;
                mode = state.mode;
            }
            if (typing != null) Typing();
            FadeWalk();
            Lay();
            Fingers();
            brush.Tick(Time.unscaledTime);
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Back();
        }

        /// <summary>Android's back: close what is open, then leave walking, then ask before quitting.</summary>
        private void Back()
        {
            if (sharing.Back()) return;
            if (menu || more) menu = more = false;
            else if (asking) asking = false;
            else if (state.mode == "page" || state.mode == "sky") studio.Touch("close");
            else if (state.mode == "walk" && !state.visiting) studio.Touch("paint");
            else if (state.mode != "wait") asking = true;
        }

        private void Rest()
        {
            thumb = -1;
            knob = Vector2.zero;
            studio.Touch("move 0 0 0");
        }

        private Rect SizeSlider => new Rect(safe.x + 14f, safe.y + 84f, 48f, safe.height - 182f);

        private void Fingers()
        {
            if (Touchscreen.current == null) return;
            foreach (TouchControl touch in Touchscreen.current.touches)
            {
                TouchPhase phase = touch.phase.ReadValue();
                if (phase == TouchPhase.None) continue;
                int id = touch.touchId.ReadValue();
                Vector2 raw = touch.position.ReadValue();
                var pixel = new Vector2(raw.x, Screen.height - raw.y);
                Vector2 at = pixel / point;
                if (touch.press.wasPressedThisFrame) Down(id, at, pixel);
                if (touch.press.isPressed) Moved(id, at, pixel);
                if (touch.press.wasReleasedThisFrame) Lifted(id, at, pixel, phase == TouchPhase.Canceled);
            }
        }

        private void Down(int id, Vector2 at, Vector2 pixel)
        {
            if (sharing.Open) return; // its own boxes take the taps
            // The last drawn lies on top.
            for (int i = keys.Count - 1; i >= 0; i--)
                if (!keys[i].Shut && keys[i].At.Contains(at))
                {
                    held[id] = keys[i];
                    keys[i].Down?.Invoke();
                    return;
                }
            if (menu || more || asking)
            {
                menu = more = asking = false;
                return;
            }
            // The Sky panel is the game's: it is told where the finger lifts.
            if (state.mode == "sky")
            {
                Touched(id, at, pixel);
                return;
            }
            if (state.mode == "walk")
            {
                Touched(id, at, pixel);
                if (thumb < 0 && ForStick(at))
                {
                    thumb = id;
                    stickAt = at;
                    Push(at);
                }
                else looks[id] = at;
            }
            else if (state.mode == "paint")
            {
                if (SizeSlider.Contains(at))
                {
                    sizing = id;
                    Resize(at);
                }
                else brush.Down(id, pixel.x, pixel.y, Time.unscaledTime);
            }
            else if (state.mode == "page" && pointing < 0)
            {
                pointing = id;
                Say("down", pixel.x / Screen.width, pixel.y / Screen.height);
            }
        }

        private void Moved(int id, Vector2 at, Vector2 pixel)
        {
            if (id == thumb) Push(at);
            else if (id == sizing) Resize(at);
            else if (id == pointing) Say("drag", pixel.x / Screen.width, pixel.y / Screen.height);
            else if (looks.TryGetValue(id, out Vector2 before))
            {
                if (before != at) Say("look", at.x - before.x, at.y - before.y);
                looks[id] = at;
            }
            else brush.Move(id, pixel.x, pixel.y, Time.unscaledTime);
        }

        private void Lifted(int id, Vector2 at, Vector2 pixel, bool cancelled)
        {
            if (held.TryGetValue(id, out Key key))
            {
                held.Remove(id);
                key.Up?.Invoke();
                // The list is built anew each frame: the same place is the same key.
                if (!cancelled && key.At.Contains(at)) key.Tap?.Invoke();
                return;
            }
            if (!cancelled) Tapping(id, at, pixel);
            if (id == thumb) Rest();
            else if (id == sizing) sizing = -1;
            else if (id == pointing)
            {
                pointing = -1;
                Say("up", pixel.x / Screen.width, pixel.y / Screen.height);
            }
            else if (!looks.Remove(id)) brush.Up(id, pixel.x, pixel.y, cancelled);
        }

        private void Push(Vector2 at)
        {
            var s = ThumbStick.Of(at.x - Stick.center.x, at.y - Stick.center.y, Stick.width / 2f);
            knob = new Vector2(s.knobX, s.knobY);
            Say("move", s.x, s.y, s.run ? 1f : 0f);
        }

        private void Resize(Vector2 at) => Say("size", Mathf.Clamp01((SizeSlider.yMax - at.y) / SizeSlider.height));

        private Key Add(Rect at, string what, Action tap, string icon = null, bool round = false, bool gold = false)
        {
            var key = new Key { At = at, Words = what, Tap = tap, Icon = icon, Round = round, Gold = gold };
            keys.Add(key);
            return key;
        }

        private void Lay()
        {
            keys.Clear();
            if (typing != null) return;
            float left = safe.x, right = safe.xMax, top = safe.y, bottom = safe.yMax;
            // While the question stands, only its two answers can be pressed.
            if (asking)
            {
                Add(new Rect(safe.center.x - 130f, safe.center.y, 120f, 52f), "Stay", () => asking = false, null, false, true);
                Add(new Rect(safe.center.x + 10f, safe.center.y, 120f, 52f), "Quit", Application.Quit);
                menu = more = false;
                return;
            }
            if (state.mode == "walk")
            {
                Key jump = Add(new Rect(right - 108f, bottom - 108f, 82f, 82f), "", null, "up", true);
                jump.Alpha = seen;
                jump.Down = () => studio.Touch("jump 1");
                jump.Up = () => studio.Touch("jump 0");
                if (state.use.Length > 0) Add(new Rect(right - 200f, bottom - 128f, 76f, 76f), state.use, () => studio.Touch("use"), null, true, true);
                if (state.fly)
                {
                    Key sink = Add(new Rect(right - 98f, bottom - 190f, 68f, 68f), "", null, "down", true);
                    sink.Alpha = seen;
                    sink.Down = () => studio.Touch("sink 1");
                    sink.Up = () => studio.Touch("sink 0");
                    Key land = Add(new Rect(right - 210f, bottom - 192f, 98f, 48f), "Land", () => studio.Touch("land"));
                    land.Alpha = seen;
                    land.Shut = !state.shown && !menu;
                }
            }
            else if (state.mode == "paint")
            {
                Add(new Rect(left + 80f, top + 10f, 56f, 56f), "", () => studio.Touch("undo"), "undo", true);
                Add(new Rect(right - 124f, bottom - 72f, 110f, 56f), "Explore", () => studio.Touch("explore"), null, false, true);
                var main = new List<int>();
                for (int i = 0; i < state.tools.Length; i++)
                    if (state.tools[i].main)
                        main.Add(i);
                float room = safe.width - 148f, wide = Mathf.Min(60f, room / (main.Count + 1) - 4f);
                float x = left + 10f + (room - (main.Count + 1) * (wide + 4f)) / 2f;
                bool inMore = state.tool < 0 || !state.tools[state.tool].main;
                foreach (int i in main)
                {
                    int chosen = i;
                    Add(new Rect(x, bottom - 76f, wide, 68f), state.tools[i].name, () => studio.Touch("tool " + chosen), state.tools[i].icon, true, i == state.tool);
                    x += wide + 4f;
                }
                Add(new Rect(x, bottom - 76f, wide, 68f), "More", () => { more = !more; menu = false; }, "more", true, inMore);
            }
            if (state.mode == "walk" || state.mode == "paint")
            {
                Key list = Add(new Rect(left + 14f, top + 10f, 56f, 56f), "", () => { menu = !menu; more = false; }, "menu", true);
                Key map = Add(new Rect(right - 70f, top + 10f, 56f, 56f), "", () => studio.Touch("map"), "map", true);
                if (state.mode == "walk")
                {
                    // Unseen, they do not open: the first tap only shows them.
                    list.Alpha = map.Alpha = seen;
                    list.Shut = map.Shut = !state.shown && !menu;
                }
            }
            if (state.mode == "walk" || state.mode == "paint")
            {
                // Beside undo while painting, beside the menu while walking.
                Key skies = Add(new Rect(left + (state.mode == "paint" ? 146f : 80f), top + 10f, 56f, 56f), "", () => { menu = more = false; studio.Touch("sky"); },
                    state.night ? "moon" : "sun", true);
                if (state.mode == "walk")
                {
                    skies.Alpha = seen;
                    skies.Shut = !state.shown && !menu;
                }
            }
            if (state.mode == "page")
            {
                Add(new Rect(right - 70f, top + 10f, 56f, 56f), "", () => studio.Touch("close"), "close", true);
                if (state.field.Length > 0)
                    Add(new Rect(safe.center.x - 120f, top + 10f, 240f, 48f),
                        state.field + (state.value.Length > 0 ? ": " + state.value : "…"), Write);
            }
            if (menu) Menu();
            if (more)
            {
                var rest = new List<(string, Action, bool)>();
                for (int i = 0; i < state.tools.Length; i++)
                {
                    int chosen = i;
                    if (!state.tools[i].main)
                        rest.Add((state.tools[i].name, () => { studio.Touch("tool " + chosen); more = false; }, i == state.tool));
                }
                Grid(rest, 5, 104f, true);
            }
        }

        private void Menu()
        {
            var list = new List<(string, Action, bool)>();
            void Entry(string what, Action run) => list.Add((what, () => { menu = false; run(); }, false));
            Entry(state.muted ? "Sound on" : "Sound off", () => studio.Touch("sound"));
            Entry("Photo", sharing.Photo);
            if (state.visiting) sharing.VisitEntries(Entry);
            else
            {
                Entry("Share", sharing.ShowShare);
                Entry("Open a link", sharing.ShowOpen);
                if (state.mode == "walk") Entry("Back to painting", () => studio.Touch("paint"));
                else Entry("Brush maker", () => studio.Touch("brushes"));
            }
            list.Add(("Always show controls", () => { menu = false; studio.Touch("always"); }, state.always));
            Grid(list, 2, 150f, false);
        }

        private void Grid(List<(string words, Action tap, bool gold)> list, int columns, float wide, bool low)
        {
            int rows = (list.Count + columns - 1) / columns;
            float x = low ? safe.xMax - columns * (wide + 6f) - 10f : safe.x + 14f;
            float y = low ? safe.yMax - 84f - rows * 54f : safe.y + 74f;
            for (int i = 0; i < list.Count; i++)
                Add(new Rect(x + i % columns * (wide + 6f), y + i / columns * 54f, wide, 48f), list[i].words, list[i].tap, null, false, list[i].gold);
        }

        private void Write()
        {
            typing = TouchScreenKeyboard.Open(state.value, TouchScreenKeyboardType.Default, true, false, false, false, state.field);
        }

        private void Typing()
        {
            if (typing.status == TouchScreenKeyboard.Status.Visible) return;
            if (typing.status == TouchScreenKeyboard.Status.Done) studio.Touch("text " + typing.text);
            typing = null;
        }

        // ---- drawing ----

        private void OnGUI()
        {
            if (state == null || studio.Shutter) return;
            GUI.depth = -10;
            GUI.matrix = Matrix4x4.Scale(new Vector3(point, point, 1f));
            if (words == null)
                words = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, wordWrap = true, clipping = TextClipping.Overflow,
                    font = Resources.Load<Font>("Fonts/Figtree-Medium"), padding = new RectOffset()
                };
            if (Event.current.type == EventType.Repaint) DrawKeys();
            // The sharing boxes are IMGUI's own buttons and fields: they need the taps, not only the drawing.
            sharing.Draw(point, safe, words);
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;
        }

        private void DrawKeys()
        {
            fade = 1f;
            if (state.mode == "walk") DrawStick();
            if (state.mode == "paint")
            {
                Rect s = SizeSlider;
                Fill(new Rect(s.center.x - 3f, s.y, 6f, s.height), Texture2D.whiteTexture, new Color(Ink.r, Ink.g, Ink.b, .5f));
                Fill(new Rect(s.center.x - 18f, s.yMax - Mathf.Clamp01(state.size) * s.height - 18f, 36f, 36f), disc, Ink);
            }
            if (asking || menu || more) Behind();
            foreach (Key key in keys) Draw(key);
            fade = 1f;
            if (state.mode == "walk" && !menu && !asking) DrawHints();
            if (asking) Line(new Rect(safe.center.x - 160f, safe.center.y - 60f, 320f, 40f), "Leave Wildbrush?", 22, Ink);
            if (state.say.Length > 0 && !menu && !more) Line(new Rect(safe.x + 150f, safe.y + 70f, safe.width - 300f, 30f), state.say, 16, Ink);
        }

        private void Behind()
        {
            float x = float.MaxValue, y = float.MaxValue, xx = 0f, yy = 0f;
            foreach (Key key in keys)
            {
                // The lists' own keys are the only plain ones 48 high and at least 100 wide.
                if (key.Round || key.At.height != 48f || key.At.width < 100f) continue;
                x = Mathf.Min(x, key.At.x);
                y = Mathf.Min(y, key.At.y);
                xx = Mathf.Max(xx, key.At.xMax);
                yy = Mathf.Max(yy, key.At.yMax);
            }
            if (xx > 0f) Fill(new Rect(x - 10f, y - 10f, xx - x + 20f, yy - y + 20f), Texture2D.whiteTexture, Panel);
            else if (asking) Fill(new Rect(safe.center.x - 170f, safe.center.y - 72f, 340f, 140f), Texture2D.whiteTexture, Panel);
        }

        /// <summary>How clearly what is being drawn shows.</summary>
        private float fade = 1f;

        private Color Faded(Color colour) => new Color(colour.r, colour.g, colour.b, colour.a * fade);

        private void Draw(Key key)
        {
            if (key.Alpha <= 0f) return;
            fade = key.Alpha;
            bool down = held.ContainsValue(key);
            if (key.Icon != null)
            {
                // A tool has its word under it.
                bool named = key.Words.Length > 0;
                float side = named ? 48f : key.At.width;
                var round = new Rect(key.At.center.x - side / 2f, key.At.y, side, side);
                Fill(round, disc, key.Gold ? GoldColor : Night);
                Fill(round, ring, new Color(Ink.r, Ink.g, Ink.b, down ? 1f : .4f));
                Fill(new Rect(round.x + side * .26f, round.y + side * .26f, side * .48f, side * .48f), Icon(key.Icon), key.Gold ? Brown : Ink);
                if (named) Line(new Rect(key.At.x - 6f, key.At.y + 50f, key.At.width + 12f, 18f), key.Words, 12, Ink);
                return;
            }
            if (key.Round) Fill(key.At, disc, key.Gold ? GoldColor : Night);
            else
            {
                GUI.color = Color.white;
                GUI.DrawTexture(key.At, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Faded(key.Gold ? GoldColor : Night), 0f, 14f);
            }
            Line(new Rect(key.At.x + 4f, key.At.y, key.At.width - 8f, key.At.height), key.Words, 14, key.Gold ? Brown : Ink);
        }

        private void Line(Rect at, string what, int size, Color colour)
        {
            words.fontSize = size;
            GUI.color = Color.white;
            words.normal.textColor = Faded(colour);
            GUI.Label(at, what, words);
        }

        private void Fill(Rect at, Texture2D picture, Color colour)
        {
            GUI.color = Faded(colour);
            GUI.DrawTexture(at, picture);
        }

        /// <summary>A white disc, or with <paramref name="hole"/> only its rim.</summary>
        private static Texture2D Disc(int side, float hole)
        {
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[side * side];
            float r = side / 2f;
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float far = Mathf.Sqrt((x + .5f - r) * (x + .5f - r) + (y + .5f - r) * (y + .5f - r));
                float a = Mathf.Clamp01(r - far);
                if (hole > 0f) a = Mathf.Min(a, Mathf.Clamp01(far - r * hole));
                pixels[y * side + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        /// <summary>The page's line drawings (touch.js), 24 by 24, drawn with a round pen.</summary>
        private Texture2D Icon(string name)
        {
            if (icons.TryGetValue(name, out Texture2D had)) return had;
            const int side = 96;
            var pixels = new Color32[side * side];
            foreach (float[] line in Lines(name))
                for (int i = 0; i + 3 < line.Length; i += 2)
                {
                    Vector2 a = new Vector2(line[i], line[i + 1]) * 4f, b = new Vector2(line[i + 2], line[i + 3]) * 4f;
                    for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                    {
                        var p = new Vector2(x + .5f, y + .5f);
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                        var alpha = (byte)(Mathf.Clamp01(5f - Vector2.Distance(p, a + ab * t)) * 255f);
                        int at = (side - 1 - y) * side + x;
                        if (alpha > pixels[at].a) pixels[at] = new Color32(255, 255, 255, alpha);
                    }
                }
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply();
            return icons[name] = texture;
        }

        private static float[][] Lines(string name)
        {
            float[] L(params float[] p) => p;
            switch (name)
            {
                case "hills": return new[] { L(3, 19, 9, 8, 13, 14, 16, 10, 21, 19, 3, 19) };
                case "water": return new[] { L(3, 8, 6, 6, 9, 8, 12, 10, 15, 8, 18, 6, 21, 8), L(3, 15, 6, 13, 9, 15, 12, 17, 15, 15, 18, 13, 21, 15) };
                case "tree": return new[] { L(12, 3, 18, 12, 15, 12, 19, 18, 5, 18, 9, 12, 6, 12, 12, 3), L(12, 18, 12, 21) };
                case "flower": return new[] { L(12, 12, 12, 21), L(12, 6, 15, 9, 12, 12, 9, 9, 12, 6), L(12, 18, 15, 17, 16, 15) };
                case "stones": return new[] { L(3, 18, 7, 10, 12, 12, 15, 8, 21, 18, 3, 18) };
                case "cabin": return new[] { L(4, 11, 12, 4, 20, 11, 20, 20, 4, 20, 4, 11), L(10, 20, 10, 14, 14, 14, 14, 20) };
                case "erase": return new[] { L(4, 15, 13, 6, 19, 12, 12, 19, 8, 19, 4, 15), L(9, 10, 15, 16) };
                case "menu": return new[] { L(4, 7, 20, 7), L(4, 12, 20, 12), L(4, 17, 20, 17) };
                case "map": return new[] { L(3, 6, 9, 4, 15, 6, 21, 4, 21, 18, 15, 20, 9, 18, 3, 20, 3, 6), L(9, 4, 9, 18), L(15, 6, 15, 20) };
                case "undo": return new[] { L(9, 7, 4, 12, 9, 17), L(4, 12, 15, 12, 19, 14, 20, 17, 19, 20, 15, 22, 13, 22) };
                case "up": return new[] { L(12, 20, 12, 5), L(5, 12, 12, 5, 19, 12) };
                case "down": return new[] { L(12, 4, 12, 19), L(5, 12, 12, 19, 19, 12) };
                case "sun": return new[] { L(12, 8, 15, 9, 16, 12, 15, 15, 12, 16, 9, 15, 8, 12, 9, 9, 12, 8), L(12, 2, 12, 4), L(12, 20, 12, 22), L(2, 12, 4, 12),
                    L(20, 12, 22, 12), L(5, 5, 6.5f, 6.5f), L(17.5f, 17.5f, 19, 19), L(5, 19, 6.5f, 17.5f), L(17.5f, 6.5f, 19, 5) };
                case "moon": return new[] { L(15, 4, 10, 5, 7, 9, 7, 15, 11, 19, 16, 20, 20, 17, 15, 17, 12, 14, 12, 8, 15, 4) };
                case "close": return new[] { L(6, 6, 18, 18), L(18, 6, 6, 18) };
                default: return new[] { L(6, 12, 6.1f, 12), L(12, 12, 12.1f, 12), L(18, 12, 18.1f, 12) };
            }
        }
    }
}
#endif
