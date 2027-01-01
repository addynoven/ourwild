using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The sheet "Play with friends": on the title to go into a valley or start one, in the menu for the valley one
    /// is in. The page that holds it (title or menu) runs and draws it; <see cref="Tick"/> is false when one goes back.
    /// </summary>
    internal sealed class ValleyPage
    {
        private const float AskEvery = 5f;

        private readonly StudioScreen studio;
        private readonly Kit kit;
        private readonly bool inAdventure;
        /// <summary>On the title: into the dark, and then what is given is done.</summary>
        private readonly Action<Action> setOut;
        private readonly NewChoice choice = new NewChoice { ForValley = true };
        private readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>(StringComparer.Ordinal);
        private readonly List<ValleyRow> rows = new List<ValleyRow>();
        private readonly List<Rect> boxes = new List<Rect>();

        private ValleyView chosen = ValleyView.List, view;
        private ValleyRowKind? writing;
        private string code = "", name = Together.PlayerName, said = "";
        private LandMaking making;
        private bool fromMine;
        private bool trying, needsName, needsPerson;
        /// <summary>The code that is in the clipboard, and the one on its way there.</summary>
        private string copied, copying;
        private int page, at;
        private float tried, asked = float.NegativeInfinity, askedList = float.NegativeInfinity, finger = 52f;
        private Rect sheet;

        public ValleyPage(StudioScreen studio, Kit kit, bool inAdventure, Action<Action> setOut = null, bool trying = false)
        {
            this.studio = studio;
            this.kit = kit;
            this.inAdventure = inAdventure;
            this.setOut = setOut;
            this.trying = trying;
            tried = Time.unscaledTime;
            needsName = TogetherPageRules.Name(name).Length == 0;
            needsPerson = Together.PlayerPerson < 0;
        }

        /// <summary>For pictures and tests by script: the sheet looked at last, and where on it a word or the line for the code or name is.</summary>
        internal static ValleyPage Latest;

        internal Vector2? PictureAt(string words)
        {
            int face = Array.IndexOf(ValleyPageRules.People, words);
            for (int i = 0; face >= 0 && i < rows.Count && i < boxes.Count; i++)
                if (rows[i].Kind == ValleyRowKind.People)
                    return new Vector2(Face(boxes[i], face).center.x, Screen.height - boxes[i].center.y);
            for (int i = 0; i < rows.Count && i < boxes.Count; i++)
                if (rows[i].Text == words || words == "code" && rows[i].Kind == ValleyRowKind.CodeLine || words == "name" && rows[i].Kind == ValleyRowKind.NameLine)
                    return new Vector2(boxes[i].center.x, Screen.height - boxes[i].center.y);
            return null;
        }

        public bool Typing => writing.HasValue || view == ValleyView.Land && choice.Typing;

        /// <summary>"Go on" on the title, when a valley was played last.</summary>
        public void GoIn(string valley)
        {
            code = valley;
            said = "";
            writing = null;
            if (needsName || needsPerson)
            {
                chosen = ValleyView.Code;
                return;
            }
            Try();
        }

        private void Try()
        {
            trying = true;
            tried = Time.unscaledTime;
            writing = null;
            said = "";
            try { Valley.Enter(studio, kit, code, Together.PlayerName); }
            catch (Exception e)
            {
                Debug.LogWarning("could not go into the valley: " + e.Message);
                trying = false;
                said = ValleyPageRules.Why("");
            }
        }

        private bool Named()
        {
            if (TogetherPageRules.Name(name).Length == 0)
            {
                said = "Write your name first.";
                return false;
            }
            Together.PlayerName = name;
            if (Together.PlayerPerson >= 0) return true;
            said = ValleyPageRules.PickOne;
            return false;
        }

        private void Pick(int person)
        {
            Together.PlayerPerson = person;
            said = "";
        }

        private static Rect Face(Rect row, int person) => new Rect(row.x + row.width / 4f * person, row.y, row.width / 4f, row.height);

        // ---- the sheet, laid out anew for every look at it ----

        private ValleyView Now()
        {
            ValleyPhase phase = Valley.Phase;
            // A moment to begin with, before "not reached" is said.
            if (trying && phase == ValleyPhase.None && Time.unscaledTime - tried < 1f) phase = ValleyPhase.Entering;
            return ValleyPageRules.View(chosen, phase, trying, inAdventure, !string.IsNullOrEmpty(Valley.Code));
        }

        /// <summary>Under fingers: two columns, or for a new land the whole width, with words as big as the title's.</summary>
        private const float TwoWide = 2f * ValleyPageRules.Inner + 60f, LandWide = NewChoice.CompactWide + 40f;

        private void Lay()
        {
            bool fingers = StudioScreen.Touching;
            // What the width allows first; less below if the columns are too tall.
            Paper.Big(view == ValleyView.Land ? LandWide : TwoWide, 1f * (view == ValleyView.Land ? 420f : 340f));
            float u = Paper.Unit;
            finger = StudioScreen.Touching ? Mathf.Max(52f, TouchMath.Finger / u + 2f) : 52f;
            ValleyView now = Now();
            if (now != view)
            {
                view = now;
                at = 0;
                writing = null;
            }
            seen.TryGetValue(Valley.Code ?? "", out Seen mine);
            var data = new ValleySheet
            {
                Count = inAdventure ? 0 : Valley.All.Count, Page = page, NeedsName = needsName, NeedsPerson = needsPerson,
                Person = Together.PlayerPerson, InAdventure = inAdventure, Lines = Direct.Lines,
                HasOwn = File.Exists(StartPage.Kept), Copied = copied != null && copied == Valley.Code, Code = Valley.Code, Phase = Valley.Phase, Part = Valley.Part,
                Why = view == ValleyView.Unreachable ? Valley.Why : said, Who = view == ValleyView.Inside ? ValleyPageRules.Who(mine) : null,
            };
            rows.Clear();
            rows.AddRange(ValleyPageRules.Rows(view, data, finger));
            // On a phone the sheet is set in the safe area, out of the notch and the rounded corners, as the buttons are.
            if (fingers)
            {
                LayBig();
                return;
            }
            var room = new Rect(0f, 0f, Screen.width, Screen.height);
            float wide = ValleyPageRules.Wide * u, high = ValleyPageRules.Tall(rows) * u;
            sheet = new Rect(room.center.x - wide / 2f, room.center.y - high / 2f, wide, high);
            // On the title beside its words, where there is room for both.
            if (!inAdventure && room.width > room.height * 1.2f) sheet.x = room.xMax - room.width * .045f - wide;
            boxes.Clear();
            float y = 16f;
            foreach (ValleyRow row in rows)
            {
                boxes.Add(new Rect(sheet.x + (ValleyPageRules.Wide - ValleyPageRules.Inner) / 2f * u, sheet.y + y * u,
                    ValleyPageRules.Inner * u, row.High * u));
                y += row.High + ValleyPageRules.Gap;
            }
        }

        private void LayBig()
        {
            bool land = view == ValleyView.Land;
            float u = Paper.Unit, line = Paper.Smallest * 1.3f / u;
            // The new land's sheet has a heading of its own.
            if (land) rows.RemoveAll(r => r.Kind == ValleyRowKind.Title);
            for (int i = 0; i < rows.Count; i++)
            {
                ValleyRow row = rows[i];
                row.High = row.Kind == ValleyRowKind.Land ? NewChoice.CompactHigh
                    : Mathf.Max(row.High, row.Kind == ValleyRowKind.Entry ? line * 3f : line);
                rows[i] = row;
            }
            int split = land ? rows.Count : ValleyPageRules.Split(rows);
            float first = 16f, second = 16f;
            for (int i = 0; i < rows.Count; i++)
                if (i < split) first += rows[i].High + ValleyPageRules.Gap;
                else second += rows[i].High + ValleyPageRules.Gap;
            float tall = Mathf.Max(first, second) + 8f;
            float width = land ? LandWide : split < rows.Count ? TwoWide : ValleyPageRules.Wide;
            Paper.Big(width, tall);
            u = Paper.Unit;
            sheet = Paper.Middle(width, tall);
            float inner = land ? NewChoice.CompactWide : ValleyPageRules.Inner;
            boxes.Clear();
            float y = 16f, x = (width - (split < rows.Count ? 2f * inner + 20f : inner)) / 2f;
            for (int i = 0; i < rows.Count; i++)
            {
                if (i == split)
                {
                    y = 16f;
                    x += inner + 20f;
                }
                boxes.Add(new Rect(sheet.x + x * u, sheet.y + y * u, inner * u, rows[i].High * u));
                y += rows[i].High + ValleyPageRules.Gap;
            }
        }

        private Rect Land()
        {
            float wide = (choice.Compact ? NewChoice.CompactWide : NewChoice.Wide) * Paper.Unit;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Kind == ValleyRowKind.Land)
                    return new Rect(boxes[i].center.x - wide / 2f, boxes[i].y, wide, boxes[i].height);
            return default;
        }

        /// <summary>Who is in, asked now and then while the sheet is open.</summary>
        private void Ask()
        {
            float now = Time.unscaledTime;
            if (view == ValleyView.List && now - askedList > AskEvery * 6f)
            {
                askedList = now;
                IReadOnlyList<Known> all = Valley.All;
                for (int i = 0; i < all.Count; i++) Ask(all[i].Code);
            }
            if (view == ValleyView.Inside && now - asked > AskEvery)
            {
                asked = now;
                Ask(Valley.Code);
            }
        }

        private void Ask(string valley)
        {
            if (string.IsNullOrEmpty(valley)) return;
            Valley.Ask(valley, answer =>
            {
                if (answer != null) seen[valley] = answer;
            });
        }

        // ---- what is done ----

        /// <summary>False: back to where one came from.</summary>
        private bool Press(ValleyButton button)
        {
            writing = null;
            switch (button)
            {
                case ValleyButton.HaveCode:
                    chosen = ValleyView.Code;
                    said = "";
                    // Under a finger the phone's box would be up before the sheet is seen.
                    writing = StudioScreen.Touching ? (ValleyRowKind?)null : ValleyRowKind.CodeLine;
                    // Lay() would forget the line when the view changes.
                    view = ValleyView.Code;
                    break;
                case ValleyButton.Start:
                    chosen = ValleyView.Start;
                    said = "";
                    break;
                case ValleyButton.More: page = ValleyPageRules.NextPage(page, Valley.All.Count, finger, Together.PlayerPerson >= 0); break;
                case ValleyButton.Who:
                    chosen = ValleyView.Who;
                    said = "";
                    break;
                case ValleyButton.GoIn:
                    if (code.Length < ValleyPageRules.CodeLength) said = "The code has eight letters.";
                    else if (Named()) Try();
                    break;
                case ValleyButton.Again:
                    Valley.Leave();
                    if (inAdventure) Make();
                    else Try();
                    break;
                case ValleyButton.FromMine:
                    if (!Named()) break;
                    // A 4 km land is planned first, under the bar, and set out for when that is done.
                    if (WorldStore.PlanSeed(StartPage.Kept) is int seed && !BigMaker.Planned(seed))
                    {
                        studio.PlanAhead(BigMaker.Planning(seed));
                        fromMine = true;
                    }
                    else setOut(FromMine);
                    break;
                case ValleyButton.NewOne:
                    if (!Named()) break;
                    chosen = ValleyView.Land;
                    choice.Season = studio.World.Season;
                    choice.Compact = StudioScreen.Touching;
                    break;
                case ValleyButton.Make:
                    if (Named()) Make();
                    break;
                case ValleyButton.Copy:
                    copying = Valley.Code;
                    copied = null;
                    Clip.Copy(ValleyPageRules.Invitation(copying));
                    // On a phone the share sheet is offered as well, so the code goes to any app at once.
#if !UNITY_WEBGL || UNITY_EDITOR
                    if (StudioScreen.Touching) Phone.Share(ValleyPageRules.Sharing(Valley.Code));
#endif
                    break;
                case ValleyButton.Paste:
                    said = "";
                    Clip.Paste();
                    break;
                case ValleyButton.Leave:
                    ValleyWatch.Leave(studio);
                    return false;
                default:
                    return Back();
            }
            return true;
        }

        /// <summary>One step back. False: the sheet is closed.</summary>
        public bool Back()
        {
            writing = null;
            said = "";
            GUI.FocusControl(null);
            if (view == ValleyView.Coming || view == ValleyView.Unreachable)
            {
                // The way back: what was on its way is given up. In one's own adventure that is the sharing.
                Valley.Leave();
                trying = false;
                return !inAdventure;
            }
            ValleyView? before = ValleyPageRules.Before(view, inAdventure);
            if (before == null) return false;
            chosen = before.Value;
            making?.Stop();
            making = null;
            return true;
        }

        public void Close()
        {
            Clip.Wants(false);
            making?.Stop();
            making = null;
            writing = null;
            GUI.FocusControl(null);
        }

        /// <summary>The adventure now being played becomes a valley.</summary>
        private void Make()
        {
            trying = true;
            tried = Time.unscaledTime;
            Share(Together.PlayerName);
        }

        private static void Share(string name) => Valley.Share(name, ValleyPageRules.TitleOf(name));

        private void FromMine()
        {
            AdventurePlay.Continue(studio, kit, StartPage.Kept);
            SharedFromTitle(studio, Together.PlayerName);
        }

        /// <summary>Set out from the title, and the menu's sheet stands there to show the code.</summary>
        private static void SharedFromTitle(StudioScreen studio, string name)
        {
            Valley.ShareOnceIn(studio, name, ValleyPageRules.TitleOf(name));
            studio.Show(() => new MenuPage(true));
        }

        private void NewLand()
        {
            LandMaking land = making;
            making = null;
            Season season = choice.Season;
            string look = choice.Look;
            land.Stop();
            StudioScreen screen = studio;
            string named = Together.PlayerName;
            setOut(() =>
            {
                StartPage.Begin(screen, land, season, look, ValleyWatch.NewLand);
                SharedFromTitle(screen, named);
            });
        }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            try { return Run(keys, mouse); }
            finally { Paper.Plain(); }
        }

        private bool Run(Keyboard keys, Mouse mouse)
        {
            Lay();
            Ask();
            Clipboard(keys);
            if (fromMine && !studio.PlanningAhead)
            {
                fromMine = false;
                setOut(FromMine);
                return true;
            }
            if (view == ValleyView.Land && making != null && making.Step(Time.unscaledDeltaTime))
            {
                NewLand();
                return true;
            }
            var pressable = new List<int>();
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Kind == ValleyRowKind.Button || rows[i].Kind == ValleyRowKind.Entry)
                    pressable.Add(i);
            if (at >= pressable.Count) at = 0;

            if (mouse != null)
            {
                Vector2 p = mouse.position.ReadValue();
                var point = new Vector2(p.x, Screen.height - p.y);
                bool clicked = mouse.leftButton.wasPressedThisFrame, moved = mouse.delta.ReadValue() != Vector2.zero;
                if (moved || clicked)
                    for (int i = 0; i < pressable.Count; i++)
                        if (boxes[pressable[i]].Contains(point))
                            at = i;
                if (clicked)
                {
                    writing = null;
                    if (view == ValleyView.Land && choice.Click(Land(), point)) SetOutNew();
                    for (int i = 0; i < rows.Count; i++)
                    {
                        if (!boxes[i].Contains(point)) continue;
                        if (rows[i].Kind == ValleyRowKind.Button) return Press(rows[i].Button);
                        if (rows[i].Kind == ValleyRowKind.CodeLine && PasteBy(boxes[i]).Contains(point)) return Press(ValleyButton.Paste);
                        if (rows[i].Kind == ValleyRowKind.People)
                            for (int who = 0; who < ValleyPageRules.People.Length; who++)
                                if (Face(boxes[i], who).Contains(point))
                                    Pick(who);
                        if (rows[i].Kind == ValleyRowKind.Entry && rows[i].Index < Valley.All.Count) GoIn(Valley.All[rows[i].Index].Code);
                        if (rows[i].Kind == ValleyRowKind.CodeLine || rows[i].Kind == ValleyRowKind.NameLine) writing = rows[i].Kind;
                    }
                    if (!writing.HasValue && !choice.Typing) GUI.FocusControl(null);
                }
            }
            if (keys == null) return true;
            bool enter = keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame;
            if (view == ValleyView.Land)
            {
                if (enter) SetOutNew();
                return true;
            }
            // Left and right go along the four faces, where they stand and nothing is being written.
            if (!writing.HasValue && rows.Exists(r => r.Kind == ValleyRowKind.People))
            {
                int step = keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame ? 1
                    : keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame ? -1 : 0;
                int who = Together.PlayerPerson;
                if (step != 0) Pick(who < 0 ? step > 0 ? 0 : 3 : (who + step + 4) % 4);
            }
            if (view == ValleyView.Code)
            {
                // From line to line, and past the last to the faces.
                var stops = new List<ValleyRowKind?> { ValleyRowKind.CodeLine };
                if (needsName) stops.Add(ValleyRowKind.NameLine);
                if (needsPerson) stops.Add(null);
                int by = keys.tabKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame ? 1 : keys.upArrowKey.wasPressedThisFrame ? stops.Count - 1 : 0;
                if (by != 0 && stops.Count > 1)
                {
                    writing = stops[(Math.Max(0, stops.IndexOf(writing)) + by) % stops.Count];
                    if (!writing.HasValue) GUI.FocusControl(null);
                }
                return !enter || Press(ValleyButton.GoIn);
            }
            if (!writing.HasValue && pressable.Count > 0)
            {
                if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) at = (at + 1) % pressable.Count;
                if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) at = (at + pressable.Count - 1) % pressable.Count;
            }
            if (!enter || pressable.Count == 0) return true;
            ValleyRow row = rows[pressable[at]];
            if (row.Kind == ValleyRowKind.Button) return Press(row.Button);
            if (row.Index < Valley.All.Count) GoIn(Valley.All[row.Index].Code);
            return true;
        }

        /// <summary>What the clipboard answers, which in a browser comes later.</summary>
        private void Clipboard(Keyboard keys)
        {
            if (Clip.Copied() && copying != null) copied = copying;
            bool forCode = view == ValleyView.Code && writing != ValleyRowKind.NameLine;
            Clip.Wants(forCode);
            // While the line is written in, the field itself pastes (but in a browser, where the page does).
            if (forCode && !WebPage.InBrowser && !writing.HasValue && keys != null && keys.vKey.wasPressedThisFrame &&
                (keys.ctrlKey.isPressed || keys.leftCommandKey.isPressed || keys.rightCommandKey.isPressed)) Clip.Paste();
            string pasted = Clip.Pasted();
            if (pasted == null || view != ValleyView.Code) return;
            said = "";
            code = ValleyPageRules.Code(pasted);
            writing = null;
            GUI.FocusControl(null);
        }

        private void SetOutNew()
        {
            // Nothing is written over, so it is not asked twice.
            if (making == null && choice.Ready(false, out int number, out string map)) making = new LandMaking(number, map, choice.Huge);
        }

        public void Draw()
        {
            try { Paint(); }
            finally { Paper.Plain(); }
        }

        private void Paint()
        {
            Latest = this;
            Lay();
            Paper.Lay(sheet);
            float u = Paper.Unit;
            int press = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                ValleyRow row = rows[i];
                Rect box = boxes[i];
                switch (row.Kind)
                {
                    case ValleyRowKind.Title: Paper.Write(box, row.Text, 36f, Paper.Ink, TextAnchor.MiddleCenter, true); break;
                    case ValleyRowKind.Words: Paper.Write(box, row.Text, 22f, Paper.Ink); break;
                    case ValleyRowKind.Small: Paper.Write(box, row.Text, 17f, Paper.Pencil); break;
                    case ValleyRowKind.BigCode: Paper.Write(box, row.Text, 58f, Paper.Ink, TextAnchor.MiddleCenter, true); break;
                    case ValleyRowKind.Button: Paper.Word(box, row.Text, 30f, press++ == at && view != ValleyView.Land); break;
                    case ValleyRowKind.Entry: Entry(box, row.Index, press++ == at, u); break;
                    case ValleyRowKind.CodeLine: CodeLine(box, u); break;
                    case ValleyRowKind.NameLine:
                        if (name.Length == 0 && writing != row.Kind) Paper.Write(box, ValleyPageRules.NameLabel, 22f, Paper.Pencil);
                        name = Line(box, row.Kind, name, 28f, u, TogetherPageRules.Typed);
                        break;
                    case ValleyRowKind.People: Faces(box, u); break;
                    case ValleyRowKind.Land:
                        if (making != null) making.Draw(Land());
                        else
                        {
                            choice.Draw(Land());
                            if (!choice.Compact) Paper.Write(new Rect(box.x, box.yMax - 10f * u, box.width, 20f * u), choice.Said, 17f, Paper.Rust);
                        }
                        break;
                }
            }
        }

        private void Entry(Rect box, int index, bool mine, float u)
        {
            if (index >= Valley.All.Count) return;
            Known valley = Valley.All[index];
            seen.TryGetValue(valley.Code, out Seen now);
            bool over = mine || box.Contains(Event.current.mousePosition);
            Ui.Fill(new Rect(box.x, box.yMax, box.width, 2f * u), over ? Paper.Rust : Paper.Fold);
            // The three lines share the row as it is high.
            float each = box.height / 81f;
            Rect Part(float y, float high) => new Rect(box.x, box.y + y * each, box.width, high * each);
            Paper.Write(Part(0f, 31f), ValleyPageRules.Short(now?.Title ?? valley.Title), 28f, over ? Paper.Rust : Paper.Ink);
            Paper.Write(Part(31f, 29f), ValleyPageRules.Names(now?.Names ?? valley.Names), 16f, Paper.Ink);
            Paper.Write(Part(60f, 21f), ValleyPageRules.When(now, valley.Played, DateTime.Now), 17f, Paper.Pencil);
        }

        /// <summary>The four to choose from, the chosen one marked; a face without a picture is its name alone.</summary>
        private void Faces(Rect row, float u)
        {
            for (int who = 0; who < ValleyPageRules.People.Length; who++)
            {
                Rect face = Face(row, who);
                bool mine = who == Together.PlayerPerson, over = face.Contains(Event.current.mousePosition);
                if (mine) Ui.Fill(face, Paper.Fold);
                if (mine || over) Ui.Fill(new Rect(face.x, face.yMax - 3f * u, face.width, 3f * u), Paper.Rust);
                var name = new Rect(face.x, face.yMax - 27f * u, face.width, 22f * u);
                Texture2D picture = Resources.Load<Texture2D>("People/Portrait" + who);
                if (picture == null) name.y = face.center.y - name.height / 2f;
                else GUI.DrawTexture(new Rect(face.x, face.y + 2f * u, face.width, face.height - 30f * u), picture, ScaleMode.ScaleToFit, true);
                Paper.Write(name, ValleyPageRules.People[who], 17f, mine ? Paper.Rust : Paper.Ink);
            }
        }

        /// <summary>"Paste" stands at the right end of the line for the code.</summary>
        private static Rect PasteBy(Rect line) => new Rect(line.xMax - line.width * .24f, line.y, line.width * .24f, line.height);

        private void CodeLine(Rect box, float u)
        {
            Rect paste = PasteBy(box);
            Paper.Word(paste, "Paste", 26f, false);
            box.width -= paste.width + 8f * u;
            string shown = ValleyPageRules.Shown(code);
            if (shown.Length == 0 && writing != ValleyRowKind.CodeLine) Paper.Write(box, ValleyPageRules.CodeLabel, 22f, Paper.Pencil);
            string next = Line(box, ValleyRowKind.CodeLine, shown, 40f, u, s => ValleyPageRules.Shown(ValleyPageRules.Code(s)));
            if (next != shown) code = ValleyPageRules.Code(next);
        }

        /// <summary>A line to write on, in ink.</summary>
        private string Line(Rect box, ValleyRowKind kind, string text, float size, float u, Func<string, string> keep)
        {
            bool mine = writing == kind;
            Ui.Fill(new Rect(box.x, box.yMax - 2f * u, box.width, 2f * u), mine ? Paper.Rust : Paper.Fold);
            if (!mine)
            {
                Paper.Write(box, text, size, Paper.Ink);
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
            string control = "valley-" + kind;
            GUI.SetNextControlName(control);
            // Long enough for a whole invitation to be pasted: the code is found in it.
            string next = GUI.TextField(box, text, 400, style);
            GUI.FocusControl(control);
            GUI.skin.settings.cursorColor = caret;
            if (next == text) return text;
            said = "";
            return keep(next);
        }

        // ---- the phone's own box for writing ----

        public string Field => writing == ValleyRowKind.CodeLine ? "The code" : writing == ValleyRowKind.NameLine ? "Your name" : null;

        public string FieldValue => writing == ValleyRowKind.CodeLine ? ValleyPageRules.Shown(code) : name;

        public float FieldLine
        {
            get
            {
                for (int i = 0; i < rows.Count; i++)
                    if (rows[i].Kind == writing)
                        return boxes[i].center.y / Screen.height;
                return 0f;
            }
        }

        public void Typed(string words)
        {
            said = "";
            if (writing == ValleyRowKind.CodeLine) code = ValleyPageRules.Code(words);
            else if (writing == ValleyRowKind.NameLine) name = TogetherPageRules.Typed(words);
        }
    }
}
