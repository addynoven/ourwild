using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    // Sharing what a part keeps (docs/adventure-together.md, "The parts"). No Unity.

    /// <summary>The kinds of the parts' messages.</summary>
    public static class SharedKind
    {
        public const byte Things = 32, Animals = 33, AnimalWish = 34, Line = 35;
    }

    /// <summary>One shared thing: which list of its part, and its number or name there.</summary>
    public readonly struct SharedThing : IEquatable<SharedThing>
    {
        public readonly byte List;
        public readonly int Number;
        public readonly string Name;

        public SharedThing(byte list, int number, string name = "")
        {
            List = list;
            Number = number;
            Name = name ?? "";
        }

        public bool Equals(SharedThing other) => List == other.List && Number == other.Number && string.Equals(Name, other.Name, StringComparison.Ordinal);
        public override bool Equals(object other) => other is SharedThing thing && Equals(thing);
        public override int GetHashCode() => unchecked((Number * 397 ^ StringComparer.Ordinal.GetHashCode(Name ?? "")) * 7 + List);
    }

    /// <summary>
    /// How a thing is. Only <see cref="N"/> and <see cref="Text"/> say whether it changed; the numbers go along
    /// so that the exact value arrives.
    /// </summary>
    public readonly struct SharedMark
    {
        public readonly long N;
        public readonly string Text;
        public readonly float A, B, C, D;

        public SharedMark(long n, string text = "", float a = 0f, float b = 0f, float c = 0f, float d = 0f)
        {
            N = n;
            Text = text ?? "";
            A = a;
            B = b;
            C = c;
            D = d;
        }

        public bool Same(in SharedMark other) => N == other.N && string.Equals(Text, other.Text, StringComparison.Ordinal);
    }

    /// <summary>What a part shares: things that can be looked at, set as the host says, and taken from a guest.</summary>
    public interface IShares
    {
        /// <summary>All shared things as they are now.</summary>
        void Look(Dictionary<SharedThing, SharedMark> into);
        /// <summary>A guest: the host's word. Null: there is no such thing.</summary>
        void Set(in SharedThing thing, SharedMark? now);
        /// <summary>The host: a guest changed this from <paramref name="before"/> to <paramref name="now"/>.</summary>
        void Take(in SharedThing thing, SharedMark? before, SharedMark? now);
        /// <summary>A guest: a message has been set; <paramref name="all"/>: it was everything at once.</summary>
        void Done(bool all);
    }

    /// <summary>A part that has things to share.</summary>
    public interface ISharing
    {
        IShares Shares { get; }
    }

    /// <summary>
    /// The things of all parts of one game in a room. Four times a second they are compared with what was agreed.
    /// The host tells how changed things are now; a guest asks with before and after, and the host decides.
    /// Who asks numbers its asking and repeats what was not answered once it has everything anew.
    /// </summary>
    public sealed class SharedThings : IDisposable
    {
        private const float Beat = .25f;
        private const int Largest = 48 * 1024;
        private const byte IsAsk = 0, IsTell = 1, IsFirst = 2, IsMore = 3, IsLast = 4;

        private sealed class Held
        {
            public IShares Part;
            public Dictionary<SharedThing, SharedMark> Agreed = new Dictionary<SharedThing, SharedMark>(), Now = new Dictionary<SharedThing, SharedMark>();
        }

        private struct Change
        {
            public byte Part;
            public SharedThing SharedThing;
            public SharedMark? Before, Now;
        }

        private readonly TogetherSession session;
        private readonly Held[] parts;
        private readonly List<Change> changes = new List<Change>(), all = new List<Change>();
        private readonly List<(int number, byte[] message, List<Change> asked)> pending = new List<(int, byte[], List<Change>)>();
        /// <summary>The leader's: what it told and may not have reached the server.</summary>
        private readonly List<(int mark, Change change)> told_ = new List<(int, Change)>();
        private bool led;
        /// <summary>Every asking already taken, by who asked, so that a repeat changes nothing. All keep it: any may lead.</summary>
        private readonly HashSet<(int, int)> taken = new HashSet<(int, int)>();
        private readonly int self = Guid.NewGuid().GetHashCode();
        private int number;
        private float wait;
        /// <summary>A guest has had everything once: from then on its own doings are asked.</summary>
        private bool has;

        public SharedThings(TogetherSession session, params IShares[] shares)
        {
            this.session = session;
            parts = new Held[shares.Length];
            for (int i = 0; i < shares.Length; i++)
            {
                parts[i] = new Held { Part = shares[i] };
                shares[i]?.Look(parts[i].Agreed);
            }
            session.Stepped += Step;
            session.Part += From;
            session.Arrived += Everything;
            session.Moved += Moved;
            led = session.IsHost;
        }

        public void Dispose()
        {
            session.Stepped -= Step;
            session.Part -= From;
            session.Arrived -= Everything;
            session.Moved -= Moved;
        }

        /// <summary>The lead moved.</summary>
        private void Moved()
        {
            bool leads = session.IsHost;
            if (leads && !led)
            {
                // What I asked and nobody answered is mine to tell now.
                var mine = new List<Change>();
                foreach ((int _, byte[] _, List<Change> asked) in pending)
                    foreach (Change change in asked)
                        mine.Add(new Change { Part = change.Part, SharedThing = change.SharedThing, Now = How(change) });
                pending.Clear();
                has = true;
                if (mine.Count > 0) Send(-1, IsTell, IsTell, mine, 0, 0);
            }
            else if (!leads && led)
            {
                // What I told last may not have arrived: ask for it.
                has = true;
                var again = new List<Change>();
                foreach ((int mark, Change change) in told_)
                    if (mark >= session.PassedMark)
                        again.Add(change);
                told_.Clear();
                if (again.Count > 0) Send(session.Lead, IsAsk, IsAsk, again, self, 0);
            }
            else if (!leads)
                foreach ((int _, byte[] message, List<Change> _) in pending)
                    session.SendPart(session.Lead, message);
            led = leads;
        }

        private SharedMark? How(in Change change) =>
            parts[change.Part].Agreed.TryGetValue(change.SharedThing, out SharedMark now) ? now : (SharedMark?)null;

        private void Step(float step)
        {
            if ((wait += step) < Beat) return;
            wait = 0f;
            Compare();
        }

        private void Compare()
        {
            if (!session.IsHost && !has) return;
            changes.Clear();
            for (byte i = 0; i < parts.Length; i++)
            {
                Held held = parts[i];
                if (held.Part == null) continue;
                held.Now.Clear();
                held.Part.Look(held.Now);
                foreach (KeyValuePair<SharedThing, SharedMark> pair in held.Now)
                {
                    bool had = held.Agreed.TryGetValue(pair.Key, out SharedMark before);
                    if (!had || !before.Same(pair.Value))
                        changes.Add(new Change { Part = i, SharedThing = pair.Key, Before = had ? before : (SharedMark?)null, Now = pair.Value });
                }
                foreach (KeyValuePair<SharedThing, SharedMark> pair in held.Agreed)
                    if (!held.Now.ContainsKey(pair.Key))
                        changes.Add(new Change { Part = i, SharedThing = pair.Key, Before = pair.Value });
                (held.Agreed, held.Now) = (held.Now, held.Agreed);
            }
            if (changes.Count == 0) return;
            if (session.IsHost)
            {
                told_.RemoveAll(t => t.mark < session.PassedMark);
                foreach (Change change in changes) told_.Add((session.Mark, change));
                if (told_.Count > 4096) told_.RemoveRange(0, told_.Count - 4096);
                Send(-1, IsTell, IsTell, changes, 0, 0);
            }
            else Send(session.Lead, IsAsk, IsAsk, changes, self, 0);
        }

        /// <summary>One or more messages of at most <see cref="Largest"/> bytes.</summary>
        private void Send(int to, byte first, byte last, List<Change> list, int who, int answered)
        {
            int at = 0;
            bool begun = false;
            do
            {
                var bytes = new MemoryStream();
                var into = new BinaryWriter(bytes);
                var body = new MemoryStream();
                var entries = new BinaryWriter(body);
                int count = 0, begin = at;
                while (at < list.Count && body.Length < Largest)
                {
                    Change change = list[at++];
                    entries.Write(change.Part);
                    entries.Write(change.SharedThing.List);
                    entries.Write(change.SharedThing.Number);
                    entries.Write(change.SharedThing.Name);
                    if (first == IsAsk) Write(entries, change.Before);
                    Write(entries, change.Now);
                    count++;
                }
                entries.Flush();
                byte how = first == IsFirst ? at >= list.Count ? begun ? IsLast : IsTell : begun ? IsMore : IsFirst : first;
                // Everything in one message: said by the flag beside it.
                bool whole = first == IsFirst && !begun && at >= list.Count;
                into.Write(SharedKind.Things);
                into.Write(whole ? IsLast : how);
                into.Write(whole);
                into.Write(who);
                int asking = first == IsAsk ? ++number : answered;
                into.Write(asking);
                into.Write(count);
                into.Write(body.GetBuffer(), 0, (int)body.Length);
                into.Flush();
                byte[] message = bytes.ToArray();
                if (first == IsAsk) pending.Add((asking, message, list.GetRange(begin, at - begin)));
                session.SendPart(to, message);
                begun = true;
            } while (at < list.Count);
        }

        private static void Write(BinaryWriter to, SharedMark? mark)
        {
            to.Write(mark.HasValue);
            if (!(mark is SharedMark m)) return;
            to.Write(m.N);
            to.Write(m.Text ?? "");
            to.Write(m.A);
            to.Write(m.B);
            to.Write(m.C);
            to.Write(m.D);
        }

        private static SharedMark? ReadMark(BinaryReader from) => from.ReadBoolean()
            ? new SharedMark(from.ReadInt64(), from.ReadString(), from.ReadSingle(), from.ReadSingle(), from.ReadSingle(), from.ReadSingle())
            : (SharedMark?)null;

        /// <summary>The host: a guest has come, or come back: everything at once.</summary>
        private void Everything(int slot)
        {
            Compare();
            var whole = new List<Change>();
            for (byte i = 0; i < parts.Length; i++)
                foreach (KeyValuePair<SharedThing, SharedMark> pair in parts[i].Agreed)
                    whole.Add(new Change { Part = i, SharedThing = pair.Key, Now = pair.Value });
            Send(slot, IsFirst, IsLast, whole, 0, 0);
        }

        private void From(int from, byte[] payload)
        {
            if (payload[0] != SharedKind.Things) return;
            var read = new List<Change>();
            byte how;
            bool whole;
            int who, asking;
            try
            {
                var bytes = new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1));
                how = bytes.ReadByte();
                whole = bytes.ReadBoolean();
                who = bytes.ReadInt32();
                asking = bytes.ReadInt32();
                for (int i = bytes.ReadInt32(); i > 0; i--)
                {
                    var change = new Change { Part = bytes.ReadByte() };
                    change.SharedThing = new SharedThing(bytes.ReadByte(), bytes.ReadInt32(), bytes.ReadString());
                    if (how == IsAsk) change.Before = ReadMark(bytes);
                    change.Now = ReadMark(bytes);
                    if (change.Part >= parts.Length || parts[change.Part].Part == null) continue;
                    read.Add(change);
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                return;
            }
            if (session.IsHost)
            {
                if (how == IsAsk) Asked(from, who, asking, read);
            }
            else if (how != IsAsk) Told(how, whole, who, asking, read);
        }

        private void Asked(int from, int who, int asking, List<Change> asked)
        {
            Compare();
            if (taken.Add((who, asking)))
                foreach (Change change in asked) parts[change.Part].Part.Take(change.SharedThing, change.Before, change.Now);
            Compare();
            // How the asked things are now, also where nothing came of the asking.
            var answer = new List<Change>();
            foreach (Change change in asked)
            {
                bool is_ = parts[change.Part].Agreed.TryGetValue(change.SharedThing, out SharedMark now);
                answer.Add(new Change { Part = change.Part, SharedThing = change.SharedThing, Now = is_ ? now : (SharedMark?)null });
            }
            // To all, so that whoever leads next knows that this asking was taken.
            Send(-1, IsTell, IsTell, answer, who, asking);
        }

        private void Told(byte how, bool whole, int who, int answered, List<Change> told)
        {
            if (who == self) pending.RemoveAll(p => p.number == answered);
            if (who != 0) taken.Add((who, answered));
            bool everything = whole || how == IsFirst || how == IsMore || how == IsLast;
            if (everything)
            {
                if (whole || how == IsFirst) all.Clear();
                all.AddRange(told);
                if (!whole && how != IsLast) return;
                told = all;
            }
            // What was done here and not yet asked goes first, so that setting does not swallow it.
            Compare();
            if (everything)
                foreach (Held held in parts)
                {
                    if (held.Part == null) continue;
                    held.Agreed.Clear();
                    held.Part.Look(held.Agreed);
                }
            if (everything)
                for (byte i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Part == null) continue;
                    var there = new HashSet<SharedThing>();
                    foreach (Change change in told)
                        if (change.Part == i)
                            there.Add(change.SharedThing);
                    foreach (SharedThing thing in parts[i].Agreed.Keys)
                        if (!there.Contains(thing))
                            parts[i].Part.Set(thing, null);
                }
            foreach (Change change in told) parts[change.Part].Part.Set(change.SharedThing, change.Now);
            foreach (Held held in parts)
            {
                if (held.Part == null) continue;
                held.Part.Done(everything);
                held.Agreed.Clear();
                held.Part.Look(held.Agreed);
            }
            if (!everything) return;
            has = true;
            all.Clear();
            foreach ((int _, byte[] message, List<Change> _) in pending) session.SendPart(session.Lead, message);
        }
    }
}
