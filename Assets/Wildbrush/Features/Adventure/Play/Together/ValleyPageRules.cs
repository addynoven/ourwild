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
    }

    public enum ValleyButton { HaveCode, Start, More, GoIn, FromMine, NewOne, Make, Copy, Leave, Again, Back }

    public enum ValleyRowKind { Title, Words, Small, BigCode, CodeLine, NameLine, Entry, Button, Land }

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
        public bool NeedsName, HasOwn, InAdventure, Copied;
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
        private const float Top = 16f, Bottom = 14f, Gap = 4f, Heading = 52f, EntryHigh = 92f, LandHigh = 470f, WhyHigh = 44f;
        private const int LongestTitle = 28, MostOnAPage = 4;

        public const string Stays = "Your own adventure stays as it is.";

        // ---- which sheet ----

        /// <param name="chosen">What was last chosen on the title's sheet.</param>
        /// <param name="trying">The page has asked to go in or to share, and waits for it.</param>
        public static ValleyView View(ValleyView chosen, ValleyPhase phase, bool trying, bool inAdventure, bool code)
        {
            bool coming = phase == ValleyPhase.Sharing || phase == ValleyPhase.Entering || phase == ValleyPhase.Loading;
            if (inAdventure)
            {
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
            if (inAdventure) return null;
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
                default: return "Back";
            }
        }

        /// <summary>The height of the whole sheet.</summary>
        public static float Tall(IReadOnlyList<ValleyRow> rows)
        {
            float high = Top + Bottom;
            foreach (ValleyRow row in rows) high += row.High + Gap;
            return high;
        }

        /// <summary>How many valleys stand on one page: as many as fit, four at most.</summary>
        public static int PerPage(int count, float finger)
        {
            // Title, a word why, "I have a code", "Start a valley", "Back".
            float fixedHigh = Top + Bottom + Heading + Gap + WhyHigh + Gap + 3 * (finger + Gap);
            int fit = Fit(fixedHigh);
            if (count <= fit) return fit;
            return Fit(fixedHigh + finger + Gap);

            static int Fit(float taken) => Math.Max(1, Math.Min(MostOnAPage, (int)((Most - taken) / (EntryHigh + Gap))));
        }

        /// <summary>The page of valleys after this one; the first again after the last.</summary>
        public static int NextPage(int page, int count, float finger)
        {
            int per = PerPage(count, finger);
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
                Add(ValleyRowKind.Small, 22f, "your name");
                Add(ValleyRowKind.NameLine, finger);
            }

            string why = sheet.Why ?? "";
            Add(ValleyRowKind.Title, Heading, "Play with friends");
            switch (view)
            {
                case ValleyView.List:
                {
                    int per = PerPage(sheet.Count, finger);
                    int from = sheet.Page * per < sheet.Count ? sheet.Page * per : 0;
                    for (int i = from; i < Math.Min(sheet.Count, from + per); i++) Add(ValleyRowKind.Entry, EntryHigh, index: i);
                    if (sheet.Count == 0) Add(ValleyRowKind.Words, 52f, "No valley yet. Start one, or go into a friend's.");
                    if (why.Length > 0) Add(ValleyRowKind.Words, WhyHigh, why);
                    if (sheet.Count > per) Press(ValleyButton.More);
                    Press(ValleyButton.HaveCode);
                    Press(ValleyButton.Start);
                    Press(ValleyButton.Back);
                    break;
                }
                case ValleyView.Code:
                    Add(ValleyRowKind.Small, 22f, "the code");
                    Add(ValleyRowKind.CodeLine, Math.Max(finger, 58f));
                    if (sheet.NeedsName) NameLine();
                    if (why.Length > 0) Add(ValleyRowKind.Words, 52f, why);
                    Press(ValleyButton.GoIn);
                    Press(ValleyButton.Back);
                    break;
                case ValleyView.Start:
                    if (sheet.HasOwn) Add(ValleyRowKind.Words, 30f, Stays);
                    if (sheet.NeedsName) NameLine();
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
                    if (sheet.NeedsName) NameLine();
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
                    Add(ValleyRowKind.Button, finger, sheet.Copied ? "Copied" : Text(ValleyButton.Copy), ValleyButton.Copy);
                    Press(ValleyButton.Leave);
                    Press(ValleyButton.Back);
                    break;
            }
            return rows;
        }

        // ---- words ----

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

        public static string Invitation(string code) =>
            "Come and play in my valley in Wildbrush!\nCode: " + Shown(code) + "\nIn the game: Play with friends, then I have a code.";
    }
}
