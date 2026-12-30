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
                    else Tapped(n[0], n[1]);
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
                case "newworld":
                    if (busy || Walker != null || Visiting || StudioPages.Map == null) break;
                    OpenPage(StudioPages.Map, Key.M);
                    (page as IWorldChooser)?.ChooseWorld();
                    break;
                case "sound": sounds?.ToggleMute(); break;
            }
        }

        private void SetTouching(bool on, float ratio, bool phone)
        {
            Touching = on;
            OnPhone |= phone;
            if (ratio > 0f) TouchRatio = ratio;
            finger = new Controls();
            strokes.Clear();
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
            return new TouchState
            {
                mode = PageOpen ? "page" : Moving || sleeping >= 0f ? "wait" : sky ? "sky" : Walker != null ? "walk" : "paint",
                use = Walker != null && use != null ? Deed() : "",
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
                tools = Shelf().ConvertAll(s => s.told).ToArray()
            };
        }

        /// <summary>The hint's words without its key: what the use button says.</summary>
        private string Deed()
        {
            if (Walker.Rowing > 0) return "Get out";
            string words = use.StartsWith("E  ") ? use.Substring(3) : use;
            return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words.Substring(1);
        }
    }
}
