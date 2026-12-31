// The app's own buttons over the game, laid out like the web page's (touch.js). Sizes are
// density-independent points (160 to the inch); all stands inside the safe area.
#if !UNITY_WEBGL || UNITY_EDITOR
// The app only: in a browser the page does this.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using InputKey = UnityEngine.InputSystem.Key;
using Wildbrush.Scenery;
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
            /// <summary>Under an icon these are the small label; without one the word itself.</summary>
            public string Words = "", Icon;
            /// <summary>The icon's side, or the word's size.</summary>
            public float Size = 28f;
            /// <summary>Chosen: the ring round an icon, the gold stroke under a word.</summary>
            public bool Gold;
            /// <summary>A lone icon over the bare world gets a pool of dark; a list's word starts at the left.</summary>
            public bool Pool, Left;
            /// <summary>A switch at the right end of a word, on or off.</summary>
            public bool? Switch;
            /// <summary>Not to be seen or not yet: <see cref="Alpha"/> fades it; a Shut key lets the finger through.</summary>
            public bool Shut;
            public float Alpha = 1f;
            /// <summary>The adventure's buttons: a ring (or words in a box) on a pool, maybe with a picture.</summary>
            public bool Round, Box;
            public Texture2D Picture;
            /// <summary>Held: down and up are told. Otherwise pressed when the finger lifts on it.</summary>
            public Action Down, Up, Tap;
        }

        private StudioScreen studio;
        private AppSharing sharing;
        private StudioScreen.TouchState state;
        private readonly List<Key> keys = new List<Key>();
        private readonly Dictionary<int, Key> held = new Dictionary<int, Key>();
        private readonly Dictionary<int, Vector2> looks = new Dictionary<int, Vector2>();
        private PaintGesture brush;
        private int thumb = -1, sizing = -1, pointing = -1;
        private bool menu, more, asking, settings, about, uses;
        /// <summary>Set in a test build: the settings page then has "Speed test".</summary>
        public static Action SpeedTest;
        /// <summary>The speed test draws one stretch without the interface.</summary>
        public static bool Hidden;
        /// <summary>The world behind a menu or a question, softened, and the picture of it beside the menu.</summary>
        private RenderTexture soft, still;
        private float opened;
        private Vector2 knob;
        private float point, told;
        private Rect safe;
        private string mode = "";
        private TouchScreenKeyboard typing;
        /// <summary>The last frame in which a sharing screen was up.</summary>
        private int sharedAt = -9;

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
            point = TouchMath.Point(Screen.dpi, Screen.safeArea.width, Screen.safeArea.height);
            safe = new Rect(Screen.safeArea.x / point, (Screen.height - Screen.safeArea.yMax) / point,
                Screen.safeArea.width / point, Screen.safeArea.height / point);
            brush.Slip = 9f * point;
            state = studio.Shown();
            if (state.mode != mode)
            {
                // What was held in one mode is let go in the next.
                if (thumb >= 0) Rest();
                // A key that was held down does not stay down behind a page or a night.
                foreach (Key key in held.Values) key.Up?.Invoke();
                held.Clear();
                looks.Clear();
                menu = more = asking = settings = about = uses = false;
                Shut();
                mode = state.mode;
            }
            if (typing != null) Typing();
            FadeWalk();
            if (sharing.Open) sharedAt = Time.frameCount;
            Lay();
            Fingers();
            Backdrop();
            brush.Tick(Time.unscaledTime);
            // Our own buttons type on a keyboard of their own: that Esc is not Android's back.
            Keyboard real = Keyboard.current;
            if (real != null && !studio.IsThumbs(real) && real.escapeKey.wasPressedThisFrame) Back();
        }

        /// <summary>Android's back: close what is open, then leave walking, then ask before quitting.</summary>
        private void Back()
        {
            if (sharing.Back()) return;
            if (menu && uses) uses = false;
            else if (menu && about) about = false;
            else if (menu && settings) settings = false;
            else if (menu || more) menu = more = false;
            else if (asking) asking = false;
            else if (state.mode == "page" && !state.standing || state.mode == "sky") studio.Touch("close");
            else if (state.mode == "walk" && state.adventure) studio.KeyTap(InputKey.Escape);
            else if (state.mode == "walk" && !state.visiting) studio.Touch("paint");
            else if (state.mode != "wait") asking = true;
        }

        private void Rest()
        {
            thumb = -1;
            knob = Vector2.zero;
            studio.Touch("move 0 0 0");
        }

        private Rect SizeSlider => new Rect(safe.xMax - 62f, safe.y + 90f, 48f, safe.height - 190f);

        /// <summary>A still of the world is taken when a full screen opens, and let go when it closes.</summary>
        private void Backdrop()
        {
            bool full = menu || asking || sharing.Open;
            if (full && soft == null)
            {
                still = studio.Shot(1280);
                soft = Ui.Soften(still);
                opened = Time.unscaledTime;
            }
            else if (!full && soft != null)
            {
                if (soft != still) Destroy(soft);
                Destroy(still);
                soft = still = null;
            }
        }

        /// <summary>The fingers that are down, and those already seen to lift (their last state lingers).</summary>
        private readonly HashSet<int> gone = new HashSet<int>();
        /// <summary>The fingers that are down, and where each was last seen, in pixels from the top.</summary>
        private readonly Dictionary<int, Vector2> live = new Dictionary<int, Vector2>();
        private readonly HashSet<int> heard = new HashSet<int>();
        private readonly List<int> lost = new List<int>();

        private void Fingers()
        {
            if (Touchscreen.current == null) return;
            heard.Clear();
            foreach (TouchControl touch in Touchscreen.current.touches)
            {
                TouchPhase phase = touch.phase.ReadValue();
                if (phase == TouchPhase.None) continue;
                int id = touch.touchId.ReadValue();
                heard.Add(id);
            }
            // A finger lifted in the moment another came down leaves no last word: its place is the other's already.
            // Without this the thumb went on walking for good.
            lost.Clear();
            foreach (int id in live.Keys)
                if (!heard.Contains(id)) lost.Add(id);
            foreach (int id in lost) LetGo(id);
            foreach (TouchControl touch in Touchscreen.current.touches)
            {
                TouchPhase phase = touch.phase.ReadValue();
                if (phase == TouchPhase.None) continue;
                int id = touch.touchId.ReadValue();
                if (gone.Contains(id)) continue;
                Vector2 raw = touch.position.ReadValue();
                var pixel = new Vector2(raw.x, Screen.height - raw.y);
                Vector2 at = pixel / point;
                // A quick tap comes and goes between two frames: it is still a press and then a lift.
                bool fresh = !live.ContainsKey(id);
                live[id] = pixel;
                if (fresh) Down(id, at, pixel);
                if (phase != TouchPhase.Ended && phase != TouchPhase.Canceled) Moved(id, at, pixel);
                else
                {
                    Lifted(id, at, pixel, phase == TouchPhase.Canceled);
                    live.Remove(id);
                    gone.Add(id);
                }
            }
        }

        /// <summary>A finger that is no longer there: as if it had been taken away, not tapped.</summary>
        private void LetGo(int id)
        {
            Vector2 pixel = live[id];
            live.Remove(id);
            gone.Add(id);
            Lifted(id, pixel / point, pixel, true);
        }

        /// <summary>A call or another app takes the screen: no finger is held over it.</summary>
        private void OnApplicationFocus(bool front)
        {
            if (front || point <= 0f) return;
            lost.Clear();
            lost.AddRange(live.Keys);
            foreach (int id in lost) LetGo(id);
            if (thumb >= 0) Rest();
        }

        private void Down(int id, Vector2 at, Vector2 pixel)
        {
            // The sharing screens' own boxes take the taps. They hear of a finger before it is seen here,
            // so the tap that closed one must not go on to what lies under it.
            if (sharing.Open || Time.frameCount - sharedAt <= 2) return;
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
                // A screen of words is not left by a tap beside them.
                if (!menu) more = asking = false;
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
                // A new thumb on the circle always takes it, whatever became of the last.
                if (ForStick(at) && (thumb < 0 || Vector2.Distance(at, Stick.center) < Stick.width * .75f))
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

        private Key Add(Rect at, string what, Action tap, string icon = null, bool gold = false)
        {
            var key = new Key { At = at, Words = what, Tap = tap, Icon = icon, Gold = gold };
            keys.Add(key);
            return key;
        }

        /// <summary>A word of its own, in the list's hand.</summary>
        private Key Words(Rect at, string what, Action tap, float size, bool gold = false, bool left = false)
        {
            Key key = Add(at, what, tap, null, gold);
            key.Size = size;
            key.Left = left;
            return key;
        }

        private void Lay()
        {
            keys.Clear();
            // The sharing screens have the whole picture to themselves.
            if (typing != null || sharing.Open) return;
            float left = safe.x, right = safe.xMax, top = safe.y, bottom = safe.yMax;
            // While the question stands, only its two answers can be pressed.
            if (asking)
            {
                Words(new Rect(safe.center.x - 140f, safe.center.y + 20f, 120f, 56f), "Stay", () => asking = false, 24f, true);
                Words(new Rect(safe.center.x + 20f, safe.center.y + 20f, 120f, 56f), "Leave", Application.Quit, 24f);
                menu = more = false;
                return;
            }
            if (menu)
            {
                Menu();
                return;
            }
            bool walk = state.mode == "walk";
            if (walk)
            {
                Key jump = Add(new Rect(right - 96f, bottom - 96f, 72f, 72f), "", null, "jump");
                jump.Size = 34f;
                jump.Pool = true;
                jump.Alpha = seen;
                jump.Down = () => studio.Touch("jump 1");
                jump.Up = () => studio.Touch("jump 0");
                // What is in reach: its name, and a tap on it does it.
                if (state.adventure) Thumbs();
                if (state.use.Length > 0 && !state.adventure) Words(new Rect(safe.center.x - 120f, top + safe.height * .6f, 240f, 64f), state.use, () => studio.Touch("use"), 24f);
                if (state.fly)
                {
                    Key sink = Add(new Rect(right - 88f, bottom - 168f, 56f, 56f), "", null, "jump");
                    sink.Pool = true;
                    sink.Alpha = seen;
                    sink.Down = () => studio.Touch("sink 1");
                    sink.Up = () => studio.Touch("sink 0");
                    sink.Size = -34f; // the jump arrow, turned down
                    Key land = Words(new Rect(right - 200f, bottom - 82f, 90f, 48f), "Land", () => studio.Touch("land"), 20f);
                    land.Alpha = seen;
                    land.Shut = !state.shown;
                }
            }
            else if (state.mode == "paint")
            {
                Add(new Rect(left + 74f, top + 8f, 56f, 56f), "", () => studio.Touch("undo"), "undo");
                Words(new Rect(right - 160f, bottom - 72f, 146f, 56f), "Step inside", () => studio.Touch("explore"), 22f, true);
                var main = new List<int>();
                for (int i = 0; i < state.tools.Length; i++)
                    if (state.tools[i].main)
                        main.Add(i);
                float wide = Mathf.Min(64f, (safe.width - 188f) / (main.Count + 1));
                float x = left + 12f;
                bool inMore = state.tool < 0 || !state.tools[state.tool].main;
                foreach (int i in main)
                {
                    int chosen = i;
                    Add(new Rect(x, bottom - 68f, wide, 64f), state.tools[i].name, () => studio.Touch("tool " + chosen), state.tools[i].icon, i == state.tool);
                    x += wide;
                }
                Add(new Rect(x, bottom - 68f, wide, 64f), "More", () => { more = !more; menu = false; }, "more", inMore);
            }
            if (walk || state.mode == "paint")
            {
                Key list = Add(new Rect(left + 14f, top + 8f, 56f, 56f), "", () => { menu = true; settings = about = uses = more = false; }, "menu");
                // The time and the season are not one's to set in an adventure.
                Key skies = state.adventure ? null : Add(new Rect(right - 134f, top + 8f, 56f, 56f), "", () => { more = false; studio.Touch("sky"); }, state.night ? "moon" : "sky");
                // In an adventure the map is in the list with the bag and the book.
                Key map = walk && state.adventure ? null : Add(new Rect(right - 70f, top + 8f, 56f, 56f), "", () => studio.Touch("map"), "map");
                foreach (Key key in new[] { list, skies, map })
                {
                    if (key == null) continue;
                    key.Pool = walk;
                    if (!walk) continue;
                    // Unseen, they do not open: the first tap only shows them.
                    key.Alpha = seen;
                    key.Shut = !state.shown;
                }
            }
            if (state.mode == "page")
            {
                if (!state.standing) Add(new Rect(right - 70f, top + 8f, 56f, 56f), "", () => studio.Touch("close"), "close").Pool = true;
                if (state.field.Length > 0 && state.line > 0f)
                {
                    // On the page's own line, which shows the words once there are some.
                    float middle = Screen.width / 2f / point;
                    Words(new Rect(middle - 200f, state.line * Screen.height / point - 24f, 400f, 48f),
                        state.value.Length > 0 ? "" : state.field + "…", Write, 20f);
                }
                else if (state.field.Length > 0)
                    Words(new Rect(safe.center.x - 130f, top + 10f, 260f, 48f),
                        state.field + (state.value.Length > 0 ? ": " + state.value : "…"), Write, 20f);
            }
            if (more)
            {
                var rest = new List<int>();
                for (int i = 0; i < state.tools.Length; i++)
                    if (!state.tools[i].main)
                        rest.Add(i);
                int columns = Mathf.Min(8, Mathf.FloorToInt((safe.width - 24f) / 76f)), rows = (rest.Count + columns - 1) / columns;
                float high = Mathf.Min(68f, (safe.height - 100f) / rows);
                for (int k = 0; k < rest.Count; k++)
                {
                    int chosen = rest[k];
                    Add(new Rect(safe.center.x - columns * 38f + k % columns * 76f, bottom - 84f - rows * high + k / columns * high, 76f, high),
                        state.tools[chosen].name, () => { studio.Touch("tool " + chosen); more = false; }, state.tools[chosen].icon, chosen == state.tool);
                }
            }
        }

        private void Menu()
        {
            var list = new List<(string words, Action run, bool? on)>();
            void Entry(string what, Action run) => list.Add((what, () => { menu = false; run(); }, null));
            if (uses)
            {
                string[] said = PictureChoice.Uses();
                for (int i = 0; i < said.Length; i++)
                    Words(new Rect(safe.center.x - 260f, safe.center.y - 160f + i * 40f, 520f, 38f), said[i], () => { }, 20f, true);
                Words(new Rect(safe.center.x - 60f, safe.yMax - 66f, 120f, 52f), "Back", () => uses = false, 22f, true);
                return;
            }
            if (about)
            {
                Words(new Rect(safe.center.x - 60f, safe.yMax - 66f, 120f, 52f), "Back", () => about = false, 22f, true);
                return;
            }
            if (settings)
            {
                list.Add(("Sound", () => studio.Touch("sound"), !state.muted));
                list.Add(("Soft fog", () => Atmosphere.SoftFog = !Atmosphere.SoftFog, Atmosphere.SoftFog));
                list.Add(("Always show controls", () => studio.Touch("always"), state.always));
                list.Add((PictureChoice.Graphics, PictureChoice.NextPicture, null));
                list.Add(("Frames: " + PictureChoice.Frames, PictureChoice.NextFrames, null));
                list.Add(("What the game uses", () => uses = true, null));
                list.Add(("About and privacy", () => about = true, null));
                if (SpeedTest != null) list.Add(("Speed test", () => { menu = settings = false; SpeedTest(); }, null));
                list.Add(("Back", () => settings = false, null));
            }
            else
            {
                Entry("Continue", () => { });
                if (state.adventure) Entry("Adventure menu", () => studio.KeyTap(InputKey.Escape));
                else if (state.visiting) sharing.VisitEntries(Entry);
                else
                {
                    Entry("Share this world", sharing.ShowShare);
                    Entry("Visit a world", sharing.ShowOpen);
                    if (state.mode == "walk") Entry("Back to painting", () => studio.Touch("paint"));
                    else
                    {
                        Entry("New world", () => studio.Touch("newworld"));
                        Entry("Brush maker", () => studio.Touch("brushes"));
                        if (state.mayAdventure) Entry("Adventure", () => studio.Touch("adventure"));
                    }
                }
                list.Add(("Settings", () => settings = true, null));
                Key photo = Add(new Rect(safe.x + safe.width * .56f, BesideTop + safe.width * .18f + 70f, 120f, 48f), "Photo", () => { menu = false; sharing.Photo(); }, "photo");
                photo.Left = true;
            }
            float high = Mathf.Min(52f, (safe.height - 24f) / list.Count);
            float y = safe.center.y - list.Count * high / 2f;
            for (int i = 0; i < list.Count; i++)
            {
                Key key = Words(new Rect(safe.x + safe.width * .08f, y + i * high, safe.width * .42f, high), list[i].words, list[i].run, 26f, i == 0 && !settings, true);
                key.Switch = list[i].on;
                if (list[i].on.HasValue) key.Size = 22f;
            }
        }

        private void Write()
        {
            typing = TouchScreenKeyboard.Open(state.value, TouchScreenKeyboardType.Default, false, false, false, false, state.field); // names and codes: nothing corrects them
        }

        private void Typing()
        {
            if (typing.status == TouchScreenKeyboard.Status.Visible) return;
            // However it was closed, also by Android's back or a tap beside it: what was typed stays.
            studio.Touch("text " + typing.text);
            typing = null;
        }

        // ---- drawing ----

        private void OnGUI()
        {
            if (state == null || studio.Shutter || Hidden) return;
            GUI.depth = -10;
            GUI.matrix = Matrix4x4.Scale(new Vector3(point, point, 1f));
            if (Event.current.type == EventType.Repaint) DrawKeys();
            // The sharing boxes are IMGUI's own buttons and fields: they need the taps, not only the drawing.
            sharing.Draw(safe);
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;
        }

        private void DrawKeys()
        {
            var screen = new Rect(0f, 0f, Screen.width / point, Screen.height / point);
            Ui.Alpha = 1f;
            if (soft != null)
            {
                Ui.Alpha = Ui.Come(Time.unscaledTime - opened, .2f);
                Ui.Picture(screen, soft, Color.white);
                Ui.Fill(screen, new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, sharing.Open ? .8f : asking ? .72f : .66f));
                if (asking)
                {
                    Ui.Name(new Rect(0f, safe.center.y - 72f, screen.width, 52f), "Leave Wildbrush?", 40f, Ui.Cream);
                    Ui.Caps(screen.width / 2f, safe.center.y - 12f, "Your world is saved", 11f, Ui.Cream);
                }
                else if (menu && about) About();
                else if (menu) Beside();
                float come = Ui.Come(Time.unscaledTime - opened - .05f, .18f);
                foreach (Key key in keys) Draw(key, come);
                Ui.Alpha = 1f;
                return;
            }
            // The soft dark that icons at an edge of the screen stand on.
            if (state.mode == "paint")
            {
                Ui.Edge(new Rect(0f, screen.height - 128f, screen.width, 128f), false, .85f);
                Ui.Edge(new Rect(0f, 0f, screen.width, 92f), true, .6f);
                DrawSize();
            }
            if (state.mode == "walk") DrawStick();
            if (more) Ui.Fill(screen, new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, .82f));
            foreach (Key key in keys) Draw(key, 1f);
            if (state.mode == "walk") DrawHints();
            if (state.say.Length > 0 && !more) Ui.Name(new Rect(safe.x + 140f, safe.y + 68f, safe.width - 280f, 30f), state.say, 18f, Ui.Cream);
        }

        /// <summary>Beside the list: the world as it is, and what it is.</summary>
        private float BesideTop => safe.center.y - (safe.width * .18f + 118f) / 2f;

        private void Beside()
        {
            float wide = safe.width * .36f, x = safe.x + safe.width * .56f, high = wide * .5f, y = BesideTop;
            Ui.Picture(new Rect(x, y, wide, high), still, Color.white);
            Ui.Name(new Rect(x, y + high + 8f, wide, 34f), state.visiting ? "A friend's world" : "Your world", 26f, Ui.Cream, TextAnchor.MiddleLeft);
            string hour = new[] { "Dawn", "Day", "Evening", "Night" }[SkyPanel.Part(studio.Hour)];
            Ui.Caps(x, y + high + 46f, state.season + "  ·  " + hour + (state.visiting ? "" : "  ·  Saved"), 11f, Ui.Cream, false);
        }

        private void About()
        {
            float wide = Mathf.Min(520f, safe.width - 48f), x = safe.center.x - wide / 2f, top = safe.y + Mathf.Max(8f, (safe.height - 340f) / 2f);
            Ui.Name(new Rect(safe.x, top, safe.width, 44f), "Wildbrush", 30f, Ui.Cream);
            Ui.Caps(safe.center.x, top + 48f, "Version " + Application.version, 11f, Ui.Cream);
            Ui.Label(new Rect(x, top + 74f, wide, 190f),
                "Paint a world, then walk in it.\n\nNo ads and no tracking. Your world stays on this phone. It leaves it only when you " +
                "share it or save it as a file. A shared world or brush, with the names you give it, is kept on the sharing server " +
                "until you delete it.\n\nFraunces and Figtree are used under the SIL Open Font License.", 14f, Ui.Cream);
        }

        private void DrawSize()
        {
            Rect s = SizeSlider;
            float x = s.center.x;
            Ui.Icon(new Rect(x - 5f, s.y - 16f, 10f, 10f), "ring", Ui.Cream);
            Ui.Fill(new Rect(x - .6f, s.y, 1.2f, s.height), new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, .7f));
            Ui.Icon(new Rect(x - 11f, s.yMax + 6f, 22f, 22f), "ring", Ui.Cream);
            Ui.Icon(new Rect(x - 9f, s.yMax - Mathf.Clamp01(state.size) * s.height - 9f, 18f, 18f), "knob", Ui.Gold);
        }

        private void Draw(Key key, float come)
        {
            if (key.Alpha <= 0f) return;
            float page = Ui.Alpha;
            Ui.Alpha *= key.Alpha;
            // A pressed thing dips a little.
            bool pressedNow = false;
            // The list is built anew each frame: the same place is the same key.
            foreach (Key one in held.Values) pressedNow |= one.At == key.At;
            float dip = pressedNow && !Ui.Still ? 2f : 0f;
            Color colour = key.Gold ? Ui.Gold : Ui.Cream;
            if (key.Round) DrawRound(key, dip);
            else if (key.Icon != null && key.Left)
            {
                Ui.Icon(new Rect(key.At.x, key.At.center.y - 12f + dip, 24f, 24f), key.Icon, colour);
                Ui.Caps(key.At.x + 34f, key.At.center.y - 7f + dip, key.Words, 11f, colour, false);
            }
            else if (key.Icon != null)
            {
                bool named = key.Words.Length > 0;
                var middle = new Vector2(key.At.center.x, (named ? key.At.y + 22f : key.At.center.y) + dip);
                float side = Mathf.Abs(key.Size), pool = key.At.width * 1.3f;
                if (key.Pool) Ui.Pool(new Rect(middle.x - pool / 2f, middle.y - pool / 2f, pool, pool), .6f);
                var at = new Rect(middle.x - side / 2f, middle.y - side / 2f, side, side);
                if (key.Size < 0f)
                {
                    Matrix4x4 upright = GUI.matrix;
                    GUIUtility.RotateAroundPivot(180f, GUIUtility.GUIToScreenPoint(middle) / point);
                    Ui.Icon(at, key.Icon, colour);
                    GUI.matrix = upright;
                }
                else Ui.Icon(at, key.Icon, colour);
                if (key.Gold) Ui.Icon(new Rect(middle.x - 23f, middle.y - 23f, 46f, 46f), "ring", Ui.Gold);
                if (named) Ui.Caps(key.At.center.x, key.At.y + 46f, key.Words, 11f, colour);
            }
            else
            {
                var at = new Rect(key.At.x, key.At.y + dip, key.At.width, key.At.height);
                if (state.mode == "walk" && !menu && key.Words == state.use)
                {
                    Ui.Name(new Rect(at.x, at.y, at.width, 36f), key.Words, key.Size, Ui.Cream);
                    Ui.Caps(at.center.x, at.y + 40f, "Tap to use", 11f, Ui.Cream);
                }
                else Ui.Word(at, key.Words, key.Size, key.Gold, key.Left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, come);
                if (key.Switch.HasValue) Ui.Switch(new Rect(at.xMax - 52f, at.center.y - 13f, 52f, 26f), key.Switch.Value);
            }
            Ui.Alpha = page;
        }
    }
}
#endif
