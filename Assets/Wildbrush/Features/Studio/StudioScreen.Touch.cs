// Fingers. The page (touch.js) draws the buttons and reads the gestures; here they become what the keys
// and the mouse would have done. Nothing in this file acts until the page has said that a finger is used.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Wildbrush.Explore;
using Wildbrush.World;
using InputKey = UnityEngine.InputSystem.Key;

namespace Wildbrush.Studio
{
    /// <summary>A page with a line to write on: on a phone the web page's own box takes the words.</summary>
    internal interface ITouchTyping
    {
        /// <summary>What the line is for, or null while there is none.</summary>
        string Field { get; }
        string FieldValue { get; }
        /// <summary>Where the page draws the line, its middle as a share of the screen's height; 0 puts it up top.</summary>
        float FieldLine { get; }
        void Typed(string words);
    }

    /// <summary>What the adventure tells the buttons: filled by its touch part, read by the overlay.</summary>
    internal static class AdventureThumbs
    {
        /// <summary>The tools one has, each with the digit that takes it.</summary>
        public static readonly List<(InputKey key, Texture2D icon, string name, bool held)> Tools = new List<(InputKey, Texture2D, string, bool)>();
        /// <summary>What is in the hand, or null.</summary>
        public static Texture2D Held;
        /// <summary>The fishing line is out; the rod is in the hand.</summary>
        public static bool Line, Rod;
        /// <summary>Sitting in a boat: what the rod's button says, or null. There E gets out, so the rod has its own.</summary>
        public static string Boat;
        /// <summary>Sits in the old car: the view can be switched.</summary>
        public static bool Car;
        /// <summary>The key that button holds down. No computer key does anything with it.</summary>
        public const InputKey BoatKey = InputKey.F8;

        public static void Clear()
        {
            Tools.Clear();
            Held = null;
            Line = Rod = false;
            Boat = null;
            Car = false;
        }
    }

    public sealed partial class StudioScreen
    {
        /// <summary>True while the player uses fingers: no pointer lock, no words drawn over the world.</summary>
        public static bool Touching { get; private set; }
        /// <summary>Set once a phone has said so; the browser build then starts at a coarser picture.</summary>
        public static bool OnPhone { get; private set; }
        /// <summary>Canvas pixels to a pixel of the page.</summary>
        internal static float TouchRatio { get; private set; } = 1f;

        private const float LookPerPixel = 2.2f;
        private Controls finger;
        private Mouse pointer;
        private readonly Queue<(Vector2 at, bool down)> strokes = new Queue<(Vector2, bool)>();
        private string use, told;

        [Serializable]
        internal sealed class TouchTool
        {
            public string name, icon;
            public bool main;
        }

        [Serializable]
        internal sealed class TouchState
        {
            public string mode, use, say, page, field, value, season;
            /// <summary>Where the line to write on is, a share of the height from the top; 0 for up top.</summary>
            public float line;
            public bool fly, visiting, muted, stopped;
            /// <summary>Walking: which words are still to be seen, whether menu, map and jump are, and the switch.</summary>
            public bool moveHint, lookHint, jumpHint, shown, always;
            /// <summary>The Sky button wears the moon.</summary>
            public bool night;
            public int tool;
            public float size;
            public TouchTool[] tools;
            /// <summary>In an adventure: what the use button does now, empty for nothing.</summary>
            public string act;
            public bool adventure, mayAdventure, standing, seeds;
#if UNITY_WEBGL
            /// <summary>The browser draws the adventure's buttons itself; the app reads <see cref="AdventureThumbs"/>.</summary>
            public TouchThumb[] thumbs;
            public bool fishing, rod;
            public string boat;
#endif
        }

#if UNITY_WEBGL
        [Serializable]
        internal sealed class TouchThumb
        {
            public string key, name;
            public bool held;
        }

#endif
        private readonly KeyTaps<InputKey> taps = new KeyTaps<InputKey>();
        /// <summary>The keyboard the buttons type on: the adventure's parts read it like any other.</summary>
        private Keyboard thumbs;
        private bool scroll, scrolled;

        internal bool IsThumbs(Keyboard keys) => keys != null && keys == thumbs;

        internal void KeyDown(InputKey key) => taps.Press(key);
        internal void KeyUp(InputKey key) => taps.Release(key);
        internal void KeyTap(InputKey key) => taps.Tap(key);
        /// <summary>One notch of the wheel: the next seed.</summary>
        internal void WheelNotch() => scroll = true;

        private void FingerKeys()
        {
            if (taps.Step())
            {
                if (thumbs == null) thumbs = InputSystem.AddDevice<Keyboard>("WildThumb");
                var down = new List<InputKey>(taps.Down);
                InputSystem.QueueStateEvent(thumbs, new KeyboardState(down.ToArray()));
            }
            // The wheel turns for one frame and lies still again.
            if ((scroll || scrolled) && strokes.Count == 0)
            {
                if (pointer == null) pointer = InputSystem.AddDevice<Mouse>("WildFinger");
                InputSystem.QueueStateEvent(pointer, new MouseState { position = new Vector2(Screen.width, Screen.height) / 2f, scroll = new Vector2(0f, scroll ? -1f : 0f) });
                scrolled = scroll;
                scroll = false;
            }
        }

        private List<(Tool tool, TouchTool told)> shelf;

        /// <summary>The main row first, then what "More" holds.</summary>
        private List<(Tool tool, TouchTool told)> Shelf()
        {
            if (shelf != null) return shelf;
            shelf = new List<(Tool, TouchTool)>();
            void Add(Tool tool, string name, string icon, bool main = false)
            {
                foreach ((Tool had, TouchTool _) in shelf)
                    if (had == tool) return;
                shelf.Add((tool, new TouchTool { name = name, icon = icon.Length > 0 ? icon : Toolbar.IconName(tool), main = main }));
            }
            Add(Tool.Hills, "Hills", "hills", true);
            Add(Tool.Water, "Water", "water", true);
            foreach (BrushRecipe recipe in BrushRecipe.Shelf)
                Add(Tool.Grow(recipe), recipe.Icon == "tree" ? "Trees" : recipe.Icon == "flower" ? "Flowers" : "Rocks", recipe.Icon, true);
            Add(Tool.Cabin, "Cabin", "cabin", true);
            Add(Tool.Erase, "Erase", "erase", true);
            foreach (Tool tool in Tool.Bar)
                if (tool.Kind != ToolKind.Grow) Add(tool, Plain(tool), "");
            foreach (ThingKind kind in Tool.Built) Add(Tool.Place(kind), Plain(Tool.Place(kind)), "");
            foreach ((string _, IReadOnlyList<Tool> tools) in Tool.Groups)
                foreach (Tool tool in tools)
                    Add(tool, Plain(tool), "");
            return shelf;
        }

        /// <summary>"SeaStack" as "Sea stack".</summary>
        internal static string Plain(Tool tool)
        {
            if (tool.Kind == ToolKind.Thing && tool.Thing == ThingKind.Tree) return "One tree";
            string name = tool.ToString();
            var words = new System.Text.StringBuilder().Append(name[0]);
            for (int i = 1; i < name.Length; i++)
                if (char.IsUpper(name[i])) words.Append(' ').Append(char.ToLowerInvariant(name[i]));
                else words.Append(name[i]);
            return words.ToString();
        }

        /// <summary>One message of the page: a word and its numbers.</summary>
        public void Touch(string message)
        {
            int space = message.IndexOf(' ');
            string verb = space < 0 ? message : message.Substring(0, space), rest = space < 0 ? "" : message.Substring(space + 1);
            if (verb == "text")
            {
                (page as ITouchTyping)?.Typed(rest);
                told = null;
                return;
            }
            var n = new float[4];
            string[] parts = rest.Split(' ');
            for (int i = 0; i < n.Length && i < parts.Length; i++)
                float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]);
            bool busy = PageOpen || Moving || sleeping >= 0f;
            switch (verb)
            {
                case "on": SetTouching(n[0] > 0f, n[1], n[2] > 0f); break;
                case "move":
                    finger.Stick = new Vector2(n[0], n[1]);
                    finger.Shift = n[2] > 0f;
                    // A line that is out listens for W to walk off; the walking itself is the stick's.
                    if (Adventure != null && finger.Stick.sqrMagnitude > .09f) KeyDown(InputKey.W);
                    else KeyUp(InputKey.W);
                    break;
                case "look": finger.Look += new Vector2(n[0], -n[1]) * LookPerPixel; break;
                case "jump":
                    finger.Space = n[0] > 0f;
                    finger.SpacePressed |= n[0] > 0f;
                    break;
                case "sink": finger.Sink = n[0] > 0f; break;
                case "land": finger.Fly = true; break;
                // Places come as shares of the picture, y from the top.
                case "down":
                case "drag":
                case "up":
                    strokes.Enqueue((new Vector2(n[0] * Screen.width, (1f - n[1]) * Screen.height), verb != "up"));
                    break;
                case "pinch":
                    if (busy || Walker != null) break;
                    Orbit.Pan(new Vector2(-n[0] * Screen.width, n[1] * Screen.height) / TouchRatio);
                    if (n[2] > 0f) Orbit.Zoom(Mathf.Log(n[2]) / -Mathf.Log(.88f));
                    Orbit.Turn(new Vector2(n[3] / .25f, 0f));
                    break;
                case "use": if (!busy) PressE(); break;
                case "tap":
                    if (sky) SkyTap(n[0] * Screen.width, n[1] * Screen.height);
                    else if (!AdventureTap(n[0], n[1])) Tapped(n[0], n[1]);
                    break;
                case "always":
                    Coach.Always = !Coach.Always;
                    KeepCoach();
                    break;
                case "tool":
                    int i2 = (int)n[0];
                    if (i2 >= 0 && i2 < Shelf().Count) Take(Shelf()[i2].tool);
                    break;
                case "size":
                    Settle();
                    Radius = Painting.MinRadius * Mathf.Pow(Painting.MaxRadius / Painting.MinRadius, Mathf.Clamp01(n[0]));
                    break;
                case "undo": if (!busy) Undo(); break;
                case "explore": if (!busy && Walker == null) StepIn(); break;
                case "paint": if (!busy && Walker != null && !Visiting) StepOut(); break;
                case "map": if (!busy && StudioPages.Map != null) OpenPage(StudioPages.Map, Key.M); break;
                case "brushes": if (!busy && Walker == null && !Visiting && StudioPages.BrushMaker != null) OpenPage(StudioPages.BrushMaker, Key.B); break;
                case "close":
                    if (sky) sky = false;
                    else ShutPage();
                    break;
                case "sky": ToggleSky(); break;
                case "adventure": if (!busy && Walker == null && !Visiting && StudioPages.Adventure != null) OpenPage(StudioPages.Adventure, Key.J); break;
                case "newworld":
                    if (busy || Walker != null || Visiting || StudioPages.Map == null) break;
                    OpenPage(StudioPages.Map, Key.M);
                    (page as IWorldChooser)?.ChooseWorld();
                    break;
                case "sound": sounds?.ToggleMute(); break;
#if UNITY_WEBGL
                // The adventure's buttons type the keys a computer has: "key E 1" holds, "press I" taps.
                case "key":
                    if (Enum.TryParse(rest.Split(' ')[0], out InputKey held))
                        if (rest.EndsWith(" 1")) KeyDown(held);
                        else KeyUp(held);
                    break;
                case "press": if (Enum.TryParse(rest, out InputKey pressed)) KeyTap(pressed); break;
                case "wheel": WheelNotch(); break;
#endif
            }
        }

        /// <summary>A tap on the thing that is offered, named or dotted, is E.</summary>
        private bool AdventureTap(float x, float y)
        {
            if (Adventure == null || busyNow || Walker == null || !offer.HasValue) return false;
            Vector3 at = view.WorldToScreenPoint(offer.Value);
            var tap = new Vector2(x * Screen.width, (1f - y) * Screen.height);
            if (at.z <= 0f || Vector2.Distance(tap, at) >= TouchMath.Least * TouchRatio) return false;
            KeyTap(InputKey.E);
            return true;
        }

        private bool busyNow => PageOpen || Moving || sleeping >= 0f;

        private void SetTouching(bool on, float ratio, bool phone)
        {
            Touching = on;
            OnPhone |= phone;
            if (ratio > 0f) TouchRatio = ratio;
            finger = new Controls();
            strokes.Clear();
            if (!on && thumbs != null)
            {
                InputSystem.RemoveDevice(thumbs);
                thumbs = null;
            }
            told = null;
            if (on)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            if (pointer == null) return;
            InputSystem.RemoveDevice(pointer);
            pointer = null;
            brush.End();
        }

        /// <summary>Held or free: the mouse is never taken from someone who uses fingers.</summary>
        private static void Hold(bool held)
        {
            if (Touching) return;
            Cursor.lockState = held ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !held;
        }

        /// <summary>One step of the finger's pointer a frame, so that a quick tap is still a press and a lift.</summary>
        private void FingerPointer()
        {
            FingerKeys();
            if (strokes.Count == 0) return;
            if (pointer == null) pointer = InputSystem.AddDevice<Mouse>("WildFinger");
            (Vector2 at, bool down) = strokes.Dequeue();
            // Only the newest of a run of moves.
            while (down && strokes.Count > 1 && strokes.Peek().down) (at, down) = strokes.Dequeue();
            InputSystem.QueueStateEvent(pointer, new MouseState { position = at }.WithButton(MouseButton.Left, down));
        }

        private void FingerWalk()
        {
            Walker.Step(finger, Time.deltaTime);
            finger.Look = Vector2.zero;
            finger.SpacePressed = finger.Fly = false;
        }

        /// <summary>Tell the page what to show, when it has changed.</summary>
        private void TellPage()
        {
            if (!Touching || Time.frameCount % 4 != 0) return;
            string json = JsonUtility.ToJson(Shown());
            if (json == told) return;
            told = json;
            WebPage.Touch(json);
        }

        internal float Hour => World.Hour;

        internal RenderTexture Shot(int wide) => Ui.Shot(view, wide);

        /// <summary>What the buttons should show now: for the page, or for the app's own overlay.</summary>
        internal TouchState Shown()
        {
            Settle();
            var typing = page as ITouchTyping;
            bool adventure = Adventure != null;
            // What is in reach, named or only dotted: the adventure's button always says it.
            string act = adventure && Walker != null && offer.HasValue && hint != null ? Words(hint) : "";
            return new TouchState
            {
                mode = PageOpen ? "page" : Moving || sleeping >= 0f ? "wait" : sky ? "sky" : Walker != null ? "walk" : "paint",
                use = Walker != null && use != null ? Words(use) : "",
                act = Plainly(act),
                seeds = act.Contains("(wheel"),
                adventure = adventure,
                mayAdventure = !adventure && !Visiting && Walker == null && StudioPages.Adventure != null,
                standing = page is IStandingPage,
                say = Time.unscaledTime < sayUntil ? said : "",
                page = !PageOpen ? "" : pageKey == Key.M ? "map" : "brush",
                field = typing?.Field ?? "",
                value = typing?.Field != null ? typing.FieldValue : "",
                line = typing?.Field != null ? typing.FieldLine : 0f,
                season = World.Season.ToString(),
                fly = Walker != null && Walker.Flying,
                moveHint = Walker != null && Coach.Hint(Lesson.Move),
                lookHint = Walker != null && Coach.Hint(Lesson.Look),
                jumpHint = Walker != null && Coach.Hint(Lesson.Jump),
                shown = Walker != null && Coach.Buttons,
                always = Coach.Always,
                night = World.Hour >= 19.5f || World.Hour < 5.5f,
                visiting = Visiting,
                muted = sounds != null && sounds.Muted,
                stopped = World.Stopped,
                tool = Shelf().FindIndex(s => s.tool == Tool),
                size = Mathf.Log(Radius / Painting.MinRadius) / Mathf.Log(Painting.MaxRadius / Painting.MinRadius),
                tools = Shelf().ConvertAll(s => s.told).ToArray(),
#if UNITY_WEBGL
                thumbs = AdventureThumbs.Tools.ConvertAll(t => new TouchThumb { key = t.key.ToString(), name = t.name, held = t.held }).ToArray(),
                fishing = AdventureThumbs.Line,
                rod = AdventureThumbs.Rod,
                boat = AdventureThumbs.Boat ?? ""
#endif
            };
        }

        /// <summary>The hint's words without its key: what the use button says.</summary>
        private string Words(string from)
        {
            if (Walker.Rowing > 0 && (Adventure?.Hint == null || from != Adventure.Hint)) return "Get out";
            string words = from.StartsWith("E  ") ? from.Substring(3) : from.StartsWith("hold E  ") ? from.Substring(8) : from;
            return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words.Substring(1);
        }

        /// <summary>Without what is said about keys or the wheel.</summary>
        private static string Plainly(string words)
        {
            int at = words.IndexOf(" (wheel", StringComparison.Ordinal);
            return at < 0 ? words : words.Substring(0, at);
        }
    }
}
