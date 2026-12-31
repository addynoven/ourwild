using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The sheet "Play together": on the title to join a friend, in the menu to open a room. The page that
    /// holds it (title or menu) runs and draws it; <see cref="Tick"/> is false when one goes back.
    /// </summary>
    internal sealed class TogetherPage
    {
        private enum Kind { Title, Code, Words, Small, CodeLine, NameLine, ServerLine, Button }

        private struct Item
        {
            public Kind Kind;
            public Rect At;
            public string Text;
            public TogetherButton Button;
        }

        private const float Wide = 460f, Inner = 400f;

        private readonly StudioScreen studio;
        private readonly Kit kit;
        private readonly bool inAdventure;
        private readonly List<Item> items = new List<Item>();
        private string code = Together.LastCode, name = Together.PlayerName, server = Together.Server, said = "";
        private Kind? writing;
        private bool copied;

        public TogetherPage(StudioScreen studio, Kit kit, bool inAdventure)
        {
            this.studio = studio;
            this.kit = kit;
            this.inAdventure = inAdventure;
            // With a name already known the room opens at once.
            if (inAdventure && Together.Session == null && Together.Possible && TogetherPageRules.Name(name).Length > 0) Host();
        }

        public bool Typing => writing.HasValue;

        /// <summary>End the friend's valley, or whatever stands, and show the start page with a word why.</summary>
        public static void ToStart(StudioScreen studio, string why)
        {
            Together.Leave();
            // Quiet: the friend's valley leaves no picture beside one's own adventures.
            bool quiet = studio.Quiet;
            studio.Quiet = true;
            studio.EndAdventure();
            studio.Quiet = quiet;
            TitleScreen.Open(studio).Say(why);
        }

        private static TogetherView View(bool inAdventure)
        {
            TogetherSession session = Together.Session;
            return TogetherPageRules.View(session?.Phase, session?.IsHost ?? false, Together.Offline, inAdventure);
        }

        // ---- the sheet, laid out anew for every look at it ----

        private Rect Lay()
        {
            TogetherView view = View(inAdventure);
            TogetherSession session = Together.Session;
            float u = Paper.Unit;
            float finger = StudioScreen.Touching ? Mathf.Max(52f, TouchMath.Finger / u + 2f) : 52f;
            float y = 16f;
            items.Clear();

            void Add(Kind kind, float high, string text = "", TogetherButton button = default, float x = (Wide - Inner) / 2f, float wide = Inner, bool down = true)
            {
                items.Add(new Item { Kind = kind, At = new Rect(x, y, wide, high), Text = text, Button = button });
                if (down) y += high + 4f;
            }

            Add(Kind.Title, 52f, inAdventure || session != null ? "Play together" : "Join a friend");
            string why = session != null && session.Phase == TogetherPhase.Over ? TogetherPageRules.Why(session.Why) : said;
            if (view == TogetherView.Start || view == TogetherView.Form)
            {
                if (view == TogetherView.Form)
                {
                    Add(Kind.Small, 22f, "the five letters");
                    Add(Kind.CodeLine, Mathf.Max(finger, 58f));
                }
                Add(Kind.Small, 22f, "your name");
                Add(Kind.NameLine, finger);
                if (why.Length > 0) Add(Kind.Words, 44f, why);
            }
            else
            {
                if (session != null && session.Code.Length > 0) Add(Kind.Code, 72f, session.Code);
                Add(Kind.Words, 30f, TogetherPageRules.Said(view, Together.Offline, Together.Share));
                if (view == TogetherView.Room || view == TogetherView.Visiting)
                {
                    Add(Kind.Words, 26f, name + " (you)");
                    foreach (Friend friend in Together.Friends) Add(Kind.Words, 26f, friend.Here ? friend.Name : friend.Name + " (away)");
                }
            }
            y += 6f;
            foreach (TogetherButton button in TogetherPageRules.Buttons(view))
                Add(Kind.Button, finger, button == TogetherButton.Copy && copied ? "Copied" : TogetherPageRules.Text(button), button);
            Add(Kind.Small, 18f, "Server");
            Add(Kind.ServerLine, StudioScreen.Touching ? finger : 30f);

            Rect sheet = Paper.Middle(Wide, y + 12f);
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                item.At = new Rect(sheet.x + item.At.x * u, sheet.y + item.At.y * u, item.At.width * u, item.At.height * u);
                items[i] = item;
            }
            return sheet;
        }

        // ---- what is done ----

        private void Host()
        {
            Together.PlayerName = name;
            Together.Server = server;
            said = "";
            copied = false;
            if (!Together.Host(Together.Server, Together.PlayerName)) said = "The room cannot be opened here.";
        }

        private void Join()
        {
            if (code.Length < TogetherPageRules.CodeLength) said = "The code has five letters.";
            else if (TogetherPageRules.Name(name).Length == 0) said = "Write your name first.";
            else if (!TogetherPageRules.Address(server)) said = "The server's address begins with ws:// or wss://";
            else
            {
                said = "";
                writing = null;
                Together.PlayerName = name;
                Together.LastCode = code;
                Together.Server = server;
                Together.Join(studio, kit, Together.Server, code, Together.PlayerName);
            }
        }

        /// <summary>False: back to where one came from.</summary>
        private bool Press(TogetherButton button)
        {
            writing = null;
            switch (button)
            {
                case TogetherButton.Open:
                    if (TogetherPageRules.Name(name).Length == 0) said = "Write your name first.";
                    else if (!TogetherPageRules.Address(server)) said = "The server's address begins with ws:// or wss://";
                    else Host();
                    break;
                case TogetherButton.Join: Join(); break;
                case TogetherButton.Cancel:
                case TogetherButton.Close:
                    Together.Leave();
                    break;
                case TogetherButton.Copy:
                    GUIUtility.systemCopyBuffer = Together.Session?.Code ?? "";
                    copied = true;
                    break;
                case TogetherButton.Leave:
                    ToStart(studio, "You left the room.");
                    break;
                default:
                    Back();
                    return false;
            }
            return true;
        }

        /// <summary>Leaving the sheet: a room not yet joined is given up, an open one stays.</summary>
        public void Back()
        {
            writing = null;
            Together.Server = server;
            TogetherSession session = Together.Session;
            if (session != null && (session.Phase == TogetherPhase.Over || !session.IsHost && session.Phase != TogetherPhase.Playing)) Together.Leave();
            GUI.FocusControl(null);
        }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            Lay();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 p = mouse.position.ReadValue();
                var point = new Vector2(p.x, Screen.height - p.y);
                writing = null;
                foreach (Item item in items)
                {
                    if (!item.At.Contains(point)) continue;
                    if (item.Kind == Kind.Button) return Press(item.Button);
                    if (item.Kind == Kind.CodeLine || item.Kind == Kind.NameLine || item.Kind == Kind.ServerLine) writing = item.Kind;
                }
                if (!writing.HasValue) GUI.FocusControl(null);
            }
            if (keys == null) return true;
            TogetherView view = View(inAdventure);
            if (view == TogetherView.Form && keys.tabKey.wasPressedThisFrame) writing = writing == Kind.CodeLine ? Kind.NameLine : Kind.CodeLine;
            if ((view == TogetherView.Form || view == TogetherView.Start) && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
                return Press(TogetherPageRules.Buttons(view)[0]);
            return true;
        }

        public void Draw()
        {
            Rect sheet = Lay();
            Paper.Lay(sheet);
            float u = Paper.Unit;
            foreach (Item item in items)
                switch (item.Kind)
                {
                    case Kind.Title: Paper.Write(item.At, item.Text, 36f, Paper.Ink, TextAnchor.MiddleCenter, true); break;
                    case Kind.Code: Paper.Write(item.At, Spaced(item.Text), 58f, Paper.Ink, TextAnchor.MiddleCenter, true); break;
                    case Kind.Words: Paper.Write(item.At, item.Text, 22f, Paper.Ink); break;
                    case Kind.Small: Paper.Write(item.At, item.Text, 17f, Paper.Pencil); break;
                    case Kind.Button: Paper.Word(item.At, item.Text, 30f, false); break;
                    case Kind.CodeLine: code = Line(item, code, 40f, TogetherPageRules.Code, u); break;
                    case Kind.NameLine: name = Line(item, name, 28f, TogetherPageRules.Typed, u); break;
                    default: server = Line(item, server, 17f, s => s, u); break;
                }
        }

        private static string Spaced(string letters) => string.Join(" ", letters.ToCharArray());

        /// <summary>A line to write on, in ink.</summary>
        private string Line(in Item item, string text, float size, System.Func<string, string> keep, float u)
        {
            bool mine = writing == item.Kind;
            Ui.Fill(new Rect(item.At.x, item.At.yMax - 2f * u, item.At.width, 2f * u), mine ? Paper.Rust : Paper.Fold);
            if (!mine)
            {
                Paper.Write(item.At, text, size, Paper.Ink);
                return text;
            }
            var style = new GUIStyle
            {
                font = Resources.Load<Font>("Fonts/PatrickHand-Regular"), fontSize = Mathf.RoundToInt(size * u),
                alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip,
            };
            style.normal.textColor = style.focused.textColor = style.hover.textColor = style.active.textColor = Paper.Ink;
            Color caret = GUI.skin.settings.cursorColor;
            GUI.skin.settings.cursorColor = Paper.Ink;
            string control = "together-" + item.Kind;
            GUI.SetNextControlName(control);
            // Longer than any may be: a pasted code with spaces is still whole before it is sifted.
            string next = GUI.TextField(item.At, text, 120, style);
            GUI.FocusControl(control);
            GUI.skin.settings.cursorColor = caret;
            if (next == text) return text;
            said = "";
            return keep(next);
        }

        // ---- the phone's own box for writing ----

        public string Field => writing == Kind.CodeLine ? "The five letters" : writing == Kind.NameLine ? "Your name" : writing == Kind.ServerLine ? "Server" : null;

        public string FieldValue => writing == Kind.CodeLine ? code : writing == Kind.NameLine ? name : server;

        public float FieldLine
        {
            get
            {
                foreach (Item item in items)
                    if (item.Kind == writing)
                        return item.At.center.y / Screen.height;
                return 0f;
            }
        }

        public void Typed(string words)
        {
            said = "";
            if (writing == Kind.CodeLine) code = TogetherPageRules.Code(words);
            else if (writing == Kind.NameLine) name = TogetherPageRules.Typed(words);
            else if (writing == Kind.ServerLine) server = words.Trim();
        }
    }
}
