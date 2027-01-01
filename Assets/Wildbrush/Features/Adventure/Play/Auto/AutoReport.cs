using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What a run of the game that plays itself found: steps, errors, frame times. Plain, no engine calls.</summary>
    public sealed class AutoReport
    {
        public sealed class Step
        {
            public string Name, Note;
            public bool Ok;
            public float Seconds;
        }

        private sealed class Error
        {
            public string Part, First;
            public int Count;
        }

        public const float Slow = 33f;

        public readonly string Mode;
        public readonly int Seed;
        public readonly List<Step> Steps = new List<Step>();
        /// <summary>Anything worth telling: things handed to the player, missing models, parts not there.</summary>
        public readonly List<string> Notes = new List<string>();
        /// <summary>Parts switched off after a failure.</summary>
        public readonly SortedSet<string> Off = new SortedSet<string>(StringComparer.Ordinal);
        public float MapSeconds;
        public long MemoryFirst, MemoryLast, MemoryMost, ManagedFirst, ManagedLast;

        private readonly Dictionary<string, Error> errors = new Dictionary<string, Error>(StringComparer.Ordinal);
        private readonly SortedDictionary<string, List<float>> frames = new SortedDictionary<string, List<float>>(StringComparer.Ordinal);

        public AutoReport(string mode, int seed)
        {
            Mode = mode;
            Seed = seed;
        }

        public int Errors
        {
            get
            {
                int all = 0;
                foreach (Error one in errors.Values) all += one.Count;
                return all;
            }
        }

        public int ExitCode => errors.Count == 0 && Steps.TrueForAll(step => step.Ok) ? 0 : 1;

        public void Note(string words)
        {
            if (!Notes.Contains(words) && Notes.Count < 200) Notes.Add(words);
        }

        /// <summary>One error or exception of the log.</summary>
        public void Fault(string message, string stack)
        {
            const string left = "adventure part ";
            if (message.StartsWith(left, StringComparison.Ordinal) && message.Contains(" left out"))
                Off.Add(message.Substring(left.Length, message.IndexOf(" left out", StringComparison.Ordinal) - left.Length));
            string line = message.Split('\n')[0].Trim();
            if (line.Length > 220) line = line.Substring(0, 220);
            if (!errors.TryGetValue(line, out Error one)) errors[line] = one = new Error { Part = PartOf(message, stack), First = Where(stack) };
            one.Count++;
        }

        /// <summary>Which part an error is from: the host's own words, else the first file or class of ours in it.</summary>
        public static string PartOf(string message, string stack)
        {
            const string left = "adventure part ";
            int at = message.IndexOf(left, StringComparison.Ordinal);
            if (at >= 0)
            {
                int end = message.IndexOf(' ', at + left.Length);
                if (end > 0) return message.Substring(at + left.Length, end - at - left.Length);
            }
            string all = message + "\n" + stack;
            const string folder = "Features/Adventure/Play/";
            for (int from = all.IndexOf(folder, StringComparison.Ordinal); from >= 0; from = all.IndexOf(folder, from + 1, StringComparison.Ordinal))
            {
                int start = from + folder.Length, slash = all.IndexOf('/', start);
                if (slash > start && Word(all, start) == slash - start) return all.Substring(start, slash - start);
            }
            const string space = "Wildbrush.";
            at = all.IndexOf(space, StringComparison.Ordinal);
            if (at < 0) return "unknown";
            int to = at;
            while (to < all.Length && (char.IsLetterOrDigit(all[to]) || all[to] == '.' || all[to] == '_')) to++;
            string[] names = all.Substring(at, to - at).Split('.');
            // The class: the last name but the method.
            return names.Length > 2 ? names[names.Length - 2] : names[names.Length - 1];
        }

        private static int Word(string text, int start)
        {
            int to = start;
            while (to < text.Length && char.IsLetterOrDigit(text[to])) to++;
            return to - start;
        }

        private static string Where(string stack)
        {
            if (string.IsNullOrEmpty(stack)) return "";
            foreach (string line in stack.Split('\n'))
                if (line.Contains("Wildbrush"))
                    return line.Trim();
            return stack.Split('\n')[0].Trim();
        }

        public void Frame(string place, float milliseconds)
        {
            if (!frames.TryGetValue(place, out List<float> list)) frames[place] = list = new List<float>();
            list.Add(milliseconds);
        }

        /// <summary>Average, 95th of a hundred and worst.</summary>
        public static (float average, float high, float worst) Times(IReadOnlyList<float> all)
        {
            if (all.Count == 0) return (0f, 0f, 0f);
            var sorted = new List<float>(all);
            sorted.Sort();
            double sum = 0;
            foreach (float one in sorted) sum += one;
            int high = Math.Max(0, (int)Math.Ceiling(sorted.Count * .95) - 1);
            return ((float)(sum / sorted.Count), sorted[high], sorted[sorted.Count - 1]);
        }

        private static string F(float value) => value.ToString("F1", CultureInfo.InvariantCulture);

        /// <summary>The head (the first lines) says it all; the rest is for looking up.</summary>
        public string Text(bool done)
        {
            var text = new StringBuilder();
            int ok = 0;
            foreach (Step step in Steps)
                if (step.Ok)
                    ok++;
            text.AppendLine($"# Adventure {Mode}, seed {Seed}");
            text.AppendLine($"result: {(!done ? "NOT FINISHED" : errors.Count == 0 ? "no errors" : "ERRORS")}");
            text.AppendLine($"errors: {Errors}");
            text.AppendLine($"exit code: {(done ? ExitCode : 1)}");
            text.AppendLine($"steps: {ok} of {Steps.Count} ok");
            text.AppendLine($"parts switched off: {(Off.Count == 0 ? "none" : string.Join(", ", Off))}");
            text.AppendLine($"map made in {F(MapSeconds)} s");
            text.AppendLine($"memory MB: {MemoryFirst >> 20} at the start, {MemoryLast >> 20} at the end, {MemoryMost >> 20} most; managed {ManagedFirst >> 20} to {ManagedLast >> 20}");
            if (Steps.Count > 0)
            {
                text.AppendLine().AppendLine("## Steps");
                foreach (Step step in Steps)
                    text.AppendLine($"- {(step.Ok ? "ok    " : "NOT OK")} {step.Name} ({F(step.Seconds)} s){(string.IsNullOrEmpty(step.Note) ? "" : ": " + step.Note)}");
            }
            if (errors.Count > 0)
            {
                text.AppendLine().AppendLine("## Errors");
                foreach (KeyValuePair<string, Error> one in errors)
                    text.AppendLine($"- [{one.Value.Part}] x{one.Value.Count} {one.Key}{(one.Value.First.Length > 0 ? "  | " + one.Value.First : "")}");
            }
            if (frames.Count > 0)
            {
                text.AppendLine().AppendLine("## Frame times, ms").AppendLine("| place | frames | average | 95th | worst | over 33 |").AppendLine("|---|---|---|---|---|---|");
                foreach (KeyValuePair<string, List<float>> place in frames)
                {
                    (float average, float high, float worst) = Times(place.Value);
                    int slow = place.Value.FindAll(ms => ms > Slow).Count;
                    text.AppendLine($"| {place.Key} | {place.Value.Count} | {F(average)} | {F(high)} | {F(worst)} | {slow} |");
                }
            }
            if (Notes.Count > 0)
            {
                text.AppendLine().AppendLine("## Notes");
                foreach (string note in Notes) text.AppendLine("- " + note);
            }
            return text.ToString();
        }
    }
}
