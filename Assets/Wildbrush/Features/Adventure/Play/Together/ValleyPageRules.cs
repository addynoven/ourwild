using System;
using System.Collections.Generic;
using System.Text;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What the sheet "Play with friends" shows.</summary>
    public enum ValleyView
    {
        /// <summary>On the title: the valleys on this computer.</summary>
        List,
        /// <summary>A code, and a name the first time.</summary>
        Code,
        /// <summary>Start a valley: from my adventure, or a new one.</summary>
        Start,
        /// <summary>The land of a new valley.</summary>
        Land,
        /// <summary>In one's own adventure: make it a valley.</summary>
        Mine,
        Coming,
        Unreachable,
        /// <summary>In a valley: its code, who is in.</summary>
        Inside,
        /// <summary>Who you are, to be changed.</summary>
        Who,
    }

    public enum ValleyButton { HaveCode, Start, More, GoIn, FromMine, NewOne, Make, Copy, Leave, Again, Back, Who, Paste }

    public enum ValleyRowKind { Title, Words, Small, BigCode, CodeLine, NameLine, Entry, Button, Land, People }

    /// <summary>One line of the sheet, from the top; heights are in units of the paper.</summary>
    public struct ValleyRow
    {
        public ValleyRowKind Kind;
        public float High;
        public string Text;
        public ValleyButton Button;
        /// <summary>Which valley, for <see cref="ValleyRowKind.Entry"/>.</summary>
        public int Index;
    }

    /// <summary>Everything the sheet's lines depend on.</summary>
    public struct ValleySheet
    {
        /// <summary>Valleys on this computer, and which page of them is up.</summary>
        public int Count, Page;
        public bool NeedsName, NeedsPerson, HasOwn, InAdventure, Copied;
        /// <summary>Who one is, 0 to 3; -1 while never chosen.</summary>
        public int Person;
        /// <summary>Friends with a straight line.</summary>
        public int Lines;
        public string Why, Code;
        public ValleyPhase Phase;
        /// <summary>How much of the valley is here, 0 to 1.</summary>
        public float Part;
        /// <summary>Who belongs to the valley one is in, one line each.</summary>
        public IReadOnlyList<string> Who;
    }

    /// <summary>The states, words and sums of the pages of the shared valley, without a picture.</summary>
    public static class ValleyPageRules
    {
        public const int CodeLength = 8;
        /// <summary>The sheet's width and the height it may have at most, in units (the screen is 720 high).</summary>
        public const float Wide = 520f, Inner = 460f, Most = 710f;
        private const float Top = 16f, Bottom = 14f, Heading = 52f, EntryHigh = 81f, LandHigh = 470f, WhyHigh = 44f;
        /// <summary>The space between two lines. A thumb needs 8 units between two things it presses, so it is that.</summary>
        public const float Gap = 8f;
        private const int LongestTitle = 28, MostOnAPage = 4;
        /// <summary>The row of the four portraits with their names; lower where the sheet is full.</summary>
        private const float PeopleHigh = 136f, PeopleLow = 116f;

        public const string Stays = "Your own adventure stays as it is.";
        public const string CodeLabel = "the code", NameLabel = "your name", PersonLabel = "who you are", PickOne = "Pick who you are.";
        /// <summary>The four, in the order of <see cref="Together.PlayerPerson"/>: two men, two women.</summary>
        public static readonly string[] People = { "the hiker", "the fisherman", "the explorer", "the pilot" };

        public static string YouAre(int person) => person >= 0 && person < People.Length ? "You are " + People[person] : "Pick who you are";

        // ---- which sheet ----

        /// <param name="chosen">What was last chosen on the title's sheet.</param>
        /// <param name="trying">The page has asked to go in or to share, and waits for it.</param>
        public static ValleyView View(ValleyView chosen, ValleyPhase phase, bool trying, bool inAdventure, bool code)
        {
            bool coming = phase == ValleyPhase.Sharing || phase == ValleyPhase.Entering || phase == ValleyPhase.Loading;
            if (inAdventure)
            {
                if (chosen == ValleyView.Who && (phase == ValleyPhase.Playing || phase == ValleyPhase.Lost && code)) return ValleyView.Who;
                // Without a line one plays on: the valley stays in sight.
                if (phase == ValleyPhase.Playing || phase == ValleyPhase.Lost && code) return ValleyView.Inside;
                if (coming) return ValleyView.Coming;
                return trying ? ValleyView.Unreachable : ValleyView.Mine;
            }
            if (!trying) return chosen;
            return coming || phase == ValleyPhase.Playing ? ValleyView.Coming : ValleyView.Unreachable;
        }

        /// <summary>One step back from here; null: the sheet is closed.</summary>
        public static ValleyView? Before(ValleyView view, bool inAdventure)
        {
            if (inAdventure) return view == ValleyView.Who ? ValleyView.Inside : (ValleyView?)null;
            if (view == ValleyView.List) return null;
            return view == ValleyView.Land ? ValleyView.Start : ValleyView.List;
        }

        // ---- the lines ----

        public static string Text(ValleyButton button)
        {
            switch (button)
            {
                case ValleyButton.HaveCode: return "I have a code";
                case ValleyButton.Start: return "Start a valley";
                case ValleyButton.More: return "More valleys";
                case ValleyButton.GoIn: return "Go in";
                case ValleyButton.FromMine: return "From my adventure";
                case ValleyButton.NewOne: return "A new one";
                case ValleyButton.Make: return "Make it a valley";
                case ValleyButton.Copy: return "Copy invitation";
                case ValleyButton.Leave: return "Leave the valley";
                case ValleyButton.Again: return "Try again";
                case ValleyButton.Who: return "Who you are";
                default: return "Back";
            }
        }

        /// <summary>The height of the whole sheet.</summary>
        /// <summary>
        /// Under fingers the rows stand in two columns: the first row of the second one. A label stays with its line.
        /// </summary>
        public static int Split(IReadOnlyList<ValleyRow> rows)
        {
            int best = rows.Count;
            float least = float.MaxValue;
            for (int i = 1; i < rows.Count; i++)
            {
                if (rows[i - 1].Kind == ValleyRowKind.Small) continue;
                float first = 0f, second = 0f;
                for (int k = 0; k < rows.Count; k++)
                    if (k < i) first += rows[k].High + Gap;
                    else second += rows[k].High + Gap;
                float tall = Math.Max(first, second);
                if (tall >= least) continue;
                least = tall;
                best = i;
            }
            return best;
        }

        public static float Tall(IReadOnlyList<ValleyRow> rows)
        {
            float high = Top + Bottom;
            foreach (ValleyRow row in rows) high += row.High + Gap;
            return high;
        }

        /// <summary>How many valleys stand on one page: as many as fit, four at most.</summary>
        /// <param name="who">The row "You are ..." is there.</param>
        public static int PerPage(int count, float finger, bool who = false)
        {
            // Title, "I have a code", "Start a valley", "Back", and "You are ..." or else a word why. With both, the
            // word why is made room for when it comes (<see cref="Squeeze"/>).
            float fixedHigh = Top + Bottom + Heading + Gap + 3 * (finger + Gap) + (who ? finger : WhyHigh) + Gap;
            int fit = Fit(fixedHigh);
            if (count <= fit) return fit;
            return Fit(fixedHigh + finger + Gap);

            static int Fit(float taken) => Math.Max(1, Math.Min(MostOnAPage, (int)((Most - taken) / (EntryHigh + Gap))));
        }

        /// <summary>The page of valleys after this one; the first again after the last.</summary>
        public static int NextPage(int page, int count, float finger, bool who = false)
        {
            int per = PerPage(count, finger, who);
            return (page + 1) * per < count ? page + 1 : 0;
        }

        /// <param name="finger">How high a thing to press is.</param>
        public static List<ValleyRow> Rows(ValleyView view, in ValleySheet sheet, float finger)
        {
            var rows = new List<ValleyRow>();

            void Add(ValleyRowKind kind, float high, string text = "", ValleyButton button = default, int index = 0) =>
                rows.Add(new ValleyRow { Kind = kind, High = high, Text = text, Button = button, Index = index });
            void Press(ValleyButton button) => Add(ValleyRowKind.Button, finger, Text(button), button);
            void NameLine()
            {
                Add(ValleyRowKind.Small, 22f, NameLabel);
                Add(ValleyRowKind.NameLine, finger);
            }
            void Faces()
            {
                Add(ValleyRowKind.Small, 22f, PersonLabel);
                Add(ValleyRowKind.People, PeopleHigh);
            }
            bool needsName = sheet.NeedsName, needsPerson = sheet.NeedsPerson;
            void Asked()
            {
                if (needsName) NameLine();
                if (needsPerson) Faces();
            }
            void Me(int person) => Add(ValleyRowKind.Button, finger, YouAre(person), ValleyButton.Who);

            string why = sheet.Why ?? "";
            Add(ValleyRowKind.Title, Heading, "Play with friends");
            switch (view)
            {
                case ValleyView.List:
                {
                    int per = PerPage(sheet.Count, finger, sheet.Person >= 0);
                    int from = sheet.Page * per < sheet.Count ? sheet.Page * per : 0;
                    for (int i = from; i < Math.Min(sheet.Count, from + per); i++) Add(ValleyRowKind.Entry, EntryHigh, index: i);
                    if (sheet.Count == 0) Add(ValleyRowKind.Words, 52f, "No valley yet. Start one, or go into a friend's.");
                    if (why.Length > 0) Add(ValleyRowKind.Words, WhyHigh, why);
                    if (sheet.Count > per) Press(ValleyButton.More);
                    Press(ValleyButton.HaveCode);
                    Press(ValleyButton.Start);
                    if (sheet.Person >= 0) Me(sheet.Person);
                    Press(ValleyButton.Back);
                    break;
                }
                case ValleyView.Code:
                    Add(ValleyRowKind.Small, 22f, CodeLabel);
                    Add(ValleyRowKind.CodeLine, Math.Max(finger, 58f));
                    Asked();
                    if (why.Length > 0) Add(ValleyRowKind.Words, 52f, why);
                    Press(ValleyButton.GoIn);
                    Press(ValleyButton.Back);
                    break;
                case ValleyView.Start:
                    if (sheet.HasOwn) Add(ValleyRowKind.Words, 30f, Stays);
                    Asked();
                    if (why.Length > 0) Add(ValleyRowKind.Words, 52f, why);
                    if (sheet.HasOwn) Press(ValleyButton.FromMine);
                    Press(ValleyButton.NewOne);
                    Press(ValleyButton.Back);
                    break;
                case ValleyView.Land:
                    Add(ValleyRowKind.Land, LandHigh);
                    Press(ValleyButton.Back);
                    break;
                case ValleyView.Mine:
                    Add(ValleyRowKind.Words, 52f, "Make a valley of this adventure, and friends can come.");
                    Add(ValleyRowKind.Words, 30f, Stays);
                    Asked();
                    if (why.Length > 0) Add(ValleyRowKind.Words, 52f, why);
                    Press(ValleyButton.Make);
                    Press(ValleyButton.Back);
                    break;
                case ValleyView.Coming:
                    Add(ValleyRowKind.Words, 52f, Coming(sheet.Phase, sheet.Part));
                    Press(ValleyButton.Back);
                    break;
                case ValleyView.Unreachable:
                    Add(ValleyRowKind.Words, 78f, Why(why));
                    Press(ValleyButton.Again);
                    Press(ValleyButton.Back);
                    break;
                default:
                    Add(ValleyRowKind.BigCode, 72f, Shown(sheet.Code));
                    Add(ValleyRowKind.Small, 22f, "friends come in with this code");
                    for (int i = 0; sheet.Who != null && i < Math.Min(4, sheet.Who.Count); i++) Add(ValleyRowKind.Words, 26f, sheet.Who[i]);
                    if (sheet.Lines > 0) Add(ValleyRowKind.Small, 22f, Linked(sheet.Lines));
                    Add(ValleyRowKind.Button, finger, sheet.Copied ? "Copied" : Text(ValleyButton.Copy), ValleyButton.Copy);
                    Me(sheet.Person);
                    Press(ValleyButton.Leave);
                    Press(ValleyButton.Back);
                    break;
                case ValleyView.Who:
                    Faces();
                    Press(ValleyButton.Back);
                    break;
            }
            Squeeze(rows);
            return rows;
        }

        /// <summary>
        /// Under a large finger a full sheet gives up, in this order: what names a line to write on (the empty line
        /// says it then), height of the portraits, the word on one's own adventure where another word must stand,
        /// the heading, and beside a list of valleys the row "You are ...".
        /// </summary>
        private static void Squeeze(List<ValleyRow> rows)
        {
            if (Tall(rows) <= Most) return;
            rows.RemoveAll(r => r.Kind == ValleyRowKind.Small && r.Text.StartsWith(LinkedWith, StringComparison.Ordinal));
            if (Tall(rows) <= Most) return;
            rows.RemoveAll(r => r.Kind == ValleyRowKind.Small && (r.Text == CodeLabel || r.Text == NameLabel || r.Text == "friends come in with this code"));
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Kind == ValleyRowKind.People)
                {
                    ValleyRow faces = rows[i];
                    faces.High = PeopleLow;
                    rows[i] = faces;
                }
            if (Tall(rows) > Most && rows.FindAll(r => r.Kind == ValleyRowKind.Words).Count > 1) rows.RemoveAll(r => r.Text == Stays);
            if (Tall(rows) > Most) rows.RemoveAll(r => r.Kind == ValleyRowKind.Title);
            // Who one is can be changed again once the word why is gone.
            if (Tall(rows) > Most && rows.Exists(r => r.Kind == ValleyRowKind.Entry)) rows.RemoveAll(r => r.Kind == ValleyRowKind.Button && r.Button == ValleyButton.Who);
        }

        // ---- words ----

        private const string LinkedWith = "Linked directly with ";

        public static string Linked(int friends) => LinkedWith + friends + (friends == 1 ? " friend." : " friends.");

        public static string Coming(ValleyPhase phase, float part) =>
            phase == ValleyPhase.Sharing ? "Making your valley..."
            : phase == ValleyPhase.Loading ? "The valley is coming: " + (int)(Math.Max(0f, Math.Min(1f, part)) * 100f) + " %"
            : "Looking for the valley...";

        /// <summary>One plain sentence why one is not in. Takes the short words of the valley, or a sentence.</summary>
        public static string Why(string why)
        {
            switch (why ?? "")
            {
                case "code": return "No valley has this code.";
                case "full": return "This valley already has its four people.";
                case "version": return "Your game is not the same version as the valley. Update both.";
                case "name": return "That name will not do. Write another.";
                case "busy":
                case "rate": return "The valley cannot take you just now. Try again in a moment.";
                case "empty": return "That valley is not ready yet. Try again in a moment.";
                default: return (why ?? "").IndexOf(' ') > 0 ? why : "The valley cannot be reached.";
            }
        }

        public static string Short(string title)
        {
            title = (title ?? "").Trim();
            if (title.Length == 0) return "A valley";
            if (title.Length <= LongestTitle) return title;
            int cut = char.IsHighSurrogate(title[LongestTitle - 2]) ? LongestTitle - 2 : LongestTitle - 1;
            return title.Substring(0, cut).TrimEnd() + "…";
        }

        public static string TitleOf(string name) => name + "'s valley";

        public static string Names(IReadOnlyList<string> names) => names == null ? "" : string.Join(", ", names);

        /// <summary>"Ben is playing now", or when it was last played. <paramref name="seen"/>: null before an answer.</summary>
        public static string When(Seen seen, long played, DateTime now)
        {
            var here = new List<string>();
            for (int i = 0; seen?.Names != null && seen.Here != null && i < Math.Min(seen.Names.Length, seen.Here.Length); i++)
                if (seen.Here[i])
                    here.Add(seen.Names[i]);
            if (here.Count == 1) return here[0] + " is playing now";
            if (here.Count > 1) return string.Join(", ", here.GetRange(0, here.Count - 1)) + " and " + here[here.Count - 1] + " are playing now";
            return Last(seen != null && seen.Played > played ? seen.Played : played, now);
        }

        /// <param name="played">Unix seconds; 0: never.</param>
        /// <param name="now">The time where one sits.</param>
        public static string Last(long played, DateTime now)
        {
            if (played <= 0) return "not played yet";
            int days = (int)(now.Date - DateTimeOffset.FromUnixTimeSeconds(played).ToLocalTime().DateTime.Date).TotalDays;
            string when = days <= 0 ? "today" : days == 1 ? "yesterday" : days < 14 ? days + " days ago"
                : days < 60 ? days / 7 + " weeks ago" : days / 30 + " months ago";
            return "last played " + when;
        }

        /// <summary>Who belongs to the valley, one line each.</summary>
        public static List<string> Who(Seen seen)
        {
            var who = new List<string>();
            for (int i = 0; seen?.Names != null && i < seen.Names.Length; i++)
                who.Add(seen.Here != null && i < seen.Here.Length && seen.Here[i] ? seen.Names[i] : seen.Names[i] + " (not here)");
            return who;
        }

        /// <summary>"Go on": the valley played last, or one's own adventure.</summary>
        /// <param name="own">Unix seconds one's own was kept; 0: there is none.</param>
        public static bool GoesToValley(long own, long valley, int valleys) => valleys > 0 && (own <= 0 || valley > own);

        // ---- the code and the invitation ----

        private static bool Letter(char c) => TogetherPageRules.Letters.IndexOf(char.ToUpperInvariant(c)) >= 0;

        /// <summary>
        /// The code in what was typed or pasted: eight of the code's letters at most. A whole invitation finds its
        /// code by itself: four letters, a dash, four letters.
        /// </summary>
        public static string Code(string typed)
        {
            typed ??= "";
            return Dashed(typed, true) ?? Dashed(typed, false) ?? Sifted(typed);
        }

        private static string Dashed(string text, bool capitals)
        {
            for (int at = 0; at + 9 <= text.Length; at++)
            {
                if (text[at + 4] != '-' || at > 0 && char.IsLetter(text[at - 1]) || at + 9 < text.Length && char.IsLetter(text[at + 9])) continue;
                bool all = true;
                for (int i = 0; all && i < 9; i++)
                    all = i == 4 || Letter(text[at + i]) && (!capitals || char.IsUpper(text[at + i]));
                if (all) return (text.Substring(at, 4) + text.Substring(at + 5, 4)).ToUpperInvariant();
            }
            return null;
        }

        private static string Sifted(string typed)
        {
            var code = new StringBuilder(CodeLength);
            foreach (char c in typed)
                if (code.Length < CodeLength && Letter(c))
                    code.Append(char.ToUpperInvariant(c));
            return code.ToString();
        }

        /// <summary>As a code is shown: KFMR-TWXB.</summary>
        public static string Shown(string code)
        {
            code ??= "";
            return code.Length > 4 ? code.Substring(0, 4) + "-" + code.Substring(4) : code;
        }

        public const string Play = "https://addynoven.github.io/ourwild/play/";

        /// <summary>Opened in a browser it goes to the friends' sheet with the code in it.</summary>
        public static string Link(string code) => Play + "?valley=" + Shown(code);

        /// <summary>The whole code in a page's address (<c>?valley=KFMR-TWXB</c>), or null.</summary>
        public static string FromLink(string address)
        {
            var found = System.Text.RegularExpressions.Regex.Match(address ?? "", @"[?&]valley=([A-Za-z]{4})-?([A-Za-z]{4})(?=$|[&#])");
            if (!found.Success) return null;
            string code = (found.Groups[1].Value + found.Groups[2].Value).ToUpperInvariant();
            foreach (char c in code)
                if (!Letter(c)) return null;
            return code;
        }

        public static string Invitation(string code) =>
            "Come and play in my valley in Ourwild!\n" + Link(code) + "\nCode: " + Shown(code) +
            "\nIn the game: Play with friends, then I have a code.";

        /// <summary>The short line the phone's share sheet is given: the code as it is shown on the sheet, and the link.</summary>
        public static string Sharing(string code) => "Come into my Ourwild valley: " + Shown(code) + "\n" + Link(code);
    }
}
