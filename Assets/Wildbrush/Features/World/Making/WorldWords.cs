using System;
using System.Collections.Generic;
using System.Text;

namespace Wildbrush.World
{
    /// <summary>
    /// Reads a sentence such as "a foggy island with a lake in the middle and an old lighthouse" into a
    /// <see cref="WorldCode"/>, by our own word rules: no service and no key. The same sentence always
    /// gives the same code.
    /// </summary>
    public static class WorldWords
    {
        public sealed class Reading
        {
            public WorldCode Code;
            /// <summary>"what was written: what it did", in the order of the sentence.</summary>
            public readonly List<string> Understood = new List<string>();
            /// <summary>The words that did nothing.</summary>
            public readonly List<string> Unused = new List<string>();
        }

        private struct Token
        {
            public string Text, Type, Value;
        }

        public static Reading Read(string sentence) => Read(sentence, WordList.English);

        public static Reading Read(string sentence, WordList words)
        {
            var read = new Reading();
            List<Token> tokens = Split(sentence ?? "", words, read);

            var kinds = new List<string>();
            var named = new HashSet<string>();
            var code = new WorldCode();
            string last = null, lastText = null;
            string amount = null, amountText = null, place = null, placeText = null;

            void Note(string text, string did) => read.Understood.Add(text + ": " + did);

            // The words that asked for land only.
            var noSea = new List<string>();
            void Inland(string text)
            {
                noSea.Add(text);
                Note(text, "no sea");
            }

            foreach (Token t in tokens)
            {
                switch (t.Type)
                {
                    case "nosea":
                        Inland(t.Text);
                        break;
                    case "amount":
                        if (amount != null) read.Unused.Add(amountText);
                        amount = t.Value;
                        amountText = t.Text;
                        break;
                    case "place":
                    case "placeafter":
                        // "in the middle" speaks of what came before; "northern" of what comes next.
                        if (t.Type == "placeafter" && last != null && SetPlace(ref code, last, t.Value))
                            Note(t.Text, lastText + " " + Lower(t.Value));
                        else
                        {
                            if (place != null) read.Unused.Add(placeText);
                            place = t.Value;
                            placeText = t.Text;
                        }
                        break;
                    case "kind":
                        kinds.Add(t.Value);
                        Note(t.Text, "kind " + t.Value);
                        break;
                    case "shape":
                        code.Shape = (IslandShape)Enum.Parse(typeof(IslandShape), t.Value);
                        // A bay may be on any coast; the others are islands.
                        kinds.Add(code.Shape == IslandShape.Crescent ? "Bay" : "Island");
                        Note(t.Text, "island shape " + Lower(t.Value));
                        break;
                    case "season":
                        code.Season = (CodeSeason)Enum.Parse(typeof(CodeSeason), t.Value);
                        Note(t.Text, "season " + Lower(t.Value));
                        break;
                    case "time":
                        code.Time = (CodeTime)Enum.Parse(typeof(CodeTime), t.Value);
                        Note(t.Text, "time " + Lower(t.Value));
                        break;
                    case "mist":
                        if (code.Time == CodeTime.Auto) code.Time = CodeTime.Dawn;
                        Note(t.Text, "early morning, when the air is soft (there is no fog setting)");
                        break;
                    case "thing":
                    case "things":
                        string what = t.Value;
                        if (what == "sea" && amount == "none")
                        {
                            Inland(amountText + " " + t.Text);
                            amount = null;
                            break;
                        }
                        named.Add(what);
                        last = what;
                        lastText = t.Text;
                        string how = amount ?? (t.Type == "things" ? "plural" : null);
                        string did = Apply(ref code, what, how);
                        if (did == null)
                        {
                            read.Unused.Add(amountText);
                            did = Apply(ref code, what, t.Type == "things" ? "plural" : null);
                        }
                        if (did == null) read.Unused.Add(t.Text);
                        else Note(amount != null ? amountText + " " + t.Text : t.Text, did);
                        amount = null;
                        if (place != null)
                        {
                            if (SetPlace(ref code, what, place)) Note(placeText, t.Text + " " + Lower(place));
                            else read.Unused.Add(placeText);
                            place = null;
                        }
                        break;
                }
            }
            if (amount != null) read.Unused.Add(amountText);
            if (place != null) read.Unused.Add(placeText);

            if (noSea.Count > 0)
            {
                // An island cannot be without its sea: it stays, and those words do nothing.
                if (kinds.Contains("Island") || kinds.Contains("Bay"))
                    foreach (string text in noSea)
                    {
                        read.Understood.Remove(text + ": no sea");
                        read.Unused.Add(text);
                    }
                else
                {
                    code.NoSea = true;
                    code.Sea = Side.Auto;
                    named.Remove("sea");
                    kinds.RemoveAll(k => k == "Coast");
                }
            }

            // The kind that says most about the shape of the land wins; the others are settings.
            WorldKind kind = WorldKind.Surprise;
            foreach (string name in new[] { "Island", "Coast", "Mountains", "Valley", "Lakes", "DeepWoods" })
                if (kinds.Contains(name))
                {
                    kind = (WorldKind)Enum.Parse(typeof(WorldKind), name);
                    break;
                }
            if (kind == WorldKind.Surprise && kinds.Contains("Bay")) kind = WorldKind.Island;
            if (kind == WorldKind.Surprise)
            {
                if (!code.NoSea && (named.Contains("sea") || code.Lighthouse == Choice.Yes)) kind = WorldKind.Coast;
                else if (code.Hills == Hills.High) kind = WorldKind.Mountains;
                else if (code.Lakes == Amount.Many) kind = WorldKind.Lakes;
                else if (code.Trees == Amount.Many) kind = WorldKind.DeepWoods;
                else if (named.Contains("lake") || named.Contains("river")) kind = WorldKind.Valley;
            }
            if (kinds.Contains("Lakes") && kind != WorldKind.Lakes && code.Lakes == Amount.Auto) code.Lakes = Amount.Many;
            if (kinds.Contains("DeepWoods") && kind != WorldKind.DeepWoods) code.Trees = Amount.Many;
            if (kinds.Contains("Mountains") && kind != WorldKind.Mountains && code.Hills == Hills.Auto) code.Hills = Hills.High;

            // The same words, the same world.
            uint hash = 2166136261u;
            foreach (Token t in tokens)
                foreach (char c in t.Text)
                    hash = unchecked((hash ^ c) * 16777619u);
            code.Kind = kind;
            code.Seed = (int)(hash % WorldCode.Seeds);
            read.Code = code;
            return read;
        }

        private static string Lower(string name) => name.ToLowerInvariant();

        private static bool SetPlace(ref WorldCode code, string what, string value)
        {
            var place = (Place)Enum.Parse(typeof(Place), value);
            switch (what)
            {
                case "lake": code.LakePlace = place; return true;
                case "cabin": code.CabinPlace = place; return true;
                case "lighthouse": code.LighthousePlace = place; return true;
                case "hill": code.HillPlace = place; return true;
                case "sea":
                    code.Sea = place == Place.North ? Side.North : place == Place.South ? Side.South
                        : place == Place.East ? Side.East : place == Place.West ? Side.West : code.Sea;
                    return code.Sea != Side.Auto;
                default: return false;
            }
        }

        /// <summary>Set what is said of a feature; null if this much cannot be said of it.</summary>
        private static string Apply(ref WorldCode code, string what, string how)
        {
            bool none = how == "none", few = how == "few" || how == "one", many = how == "many" || how == "plural";
            bool big = how == "big", small = how == "small";
            switch (what)
            {
                case "lake":
                    if (big) code.LakeSize = LakeSize.Big;
                    else if (small) code.LakeSize = LakeSize.Small;
                    code.Lakes = none ? Amount.None : many ? Amount.Many : Amount.Few;
                    return none ? "no lake" : many ? "many lakes" : big ? "a big lake" : small ? "a small lake" : "a lake";
                case "river":
                    code.River = none ? Choice.No : Choice.Yes;
                    return none ? "no river" : "a river";
                case "tree":
                    code.Trees = none ? Amount.None : few || small ? Amount.Few : how == null ? code.Trees : Amount.Many;
                    return none ? "no trees" : few || small ? "few trees" : how == null ? "trees" : "many trees";
                case "flower":
                    code.Flowers = none ? Amount.None : few || small ? Amount.Few : Amount.Many;
                    return none ? "no flowers" : few || small ? "few flowers" : "many flowers";
                case "rock":
                    code.Rocks = none ? Amount.None : few || small ? Amount.Few : Amount.Many;
                    return none ? "no rocks" : few || small ? "few rocks" : "many rocks";
                case "hill":
                    code.Hills = none ? Hills.Flat : few || small ? Hills.Gentle : how == null ? code.Hills : Hills.High;
                    return none ? "flat land" : few || small ? "gentle hills" : how == null ? "hills" : "high hills";
                case "flat":
                    code.Hills = Hills.Flat;
                    return "flat land";
                case "cabin":
                    code.Cabin = none ? CabinCount.None : many || how == "few" ? CabinCount.Few : CabinCount.One;
                    return none ? "no cabin" : code.Cabin == CabinCount.Few ? "a few cabins" : "a cabin";
                case "lighthouse":
                    code.Lighthouse = none ? Choice.No : Choice.Yes;
                    return none ? "no lighthouse" : "a lighthouse";
                case "sea":
                    // "No sea" never gets here.
                    return none ? null : "the sea";
                default:
                    return null;
            }
        }

        private static List<Token> Split(string sentence, WordList words, Reading read)
        {
            var clean = new StringBuilder();
            foreach (char c in sentence.ToLowerInvariant())
                clean.Append(char.IsLetterOrDigit(c) ? c : ' ');
            string[] parts = clean.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var tokens = new List<Token>();
            for (int i = 0; i < parts.Length;)
            {
                int length = Math.Min(words.Longest, parts.Length - i);
                for (; length > 0; length--)
                {
                    string phrase = string.Join(" ", parts, i, length);
                    if (!words.Find(phrase, out string type, out string value)) continue;
                    if (type != "skip") tokens.Add(new Token { Text = phrase, Type = type, Value = value });
                    break;
                }
                if (length == 0)
                {
                    read.Unused.Add(parts[i]);
                    i++;
                }
                else i += length;
            }
            return tokens;
        }
    }
}
