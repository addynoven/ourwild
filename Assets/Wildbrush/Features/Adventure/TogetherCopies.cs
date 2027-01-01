using System.Collections.Generic;

namespace Wildbrush.Adventure
{
    /// <summary>A guest's changes with their number, until the host has answered.</summary>
    public sealed class TogetherWish
    {
        public int Number;
        public int Players;
        public TogetherChanges Changes;
    }

    /// <summary>The host's side: its state is the true one, this is what all were last told.</summary>
    public sealed class TogetherHostCopy
    {
        private TogetherShared agreed;
        public int Version { get; private set; }

        public TogetherHostCopy(AdventureState state) => agreed = TogetherShared.Of(state);

        /// <summary>A guest who takes the lead: all were last told this, and it was this version.</summary>
        public TogetherHostCopy(TogetherShared told, int version)
        {
            agreed = told;
            Version = version;
        }

        /// <summary>What all were last told. A new one with every change, never changed itself.</summary>
        public TogetherShared Agreed => agreed;

        /// <summary>What has changed in the host's game since all were told, or null.</summary>
        public TogetherChanges Compare(AdventureState state)
        {
            TogetherShared now = TogetherShared.Of(state);
            TogetherChanges changes = now.Since(agreed);
            if (changes.Empty) return null;
            agreed = now;
            Version++;
            return changes;
        }

        /// <summary>
        /// Take a wish. <see cref="Compare"/> first and tell its changes. What comes back is never null: the guest
        /// waits for an answer also when nothing was taken.
        /// </summary>
        public TogetherChanges Take(AdventureState state, TogetherChanges wish, int players, out List<Need> given)
        {
            given = TogetherRules.Take(state, wish, players);
            TogetherShared now = TogetherShared.Of(state);
            TogetherChanges taken = now.Since(agreed);
            agreed = now;
            Version++;
            return taken;
        }
    }

    /// <summary>A guest's side: it shows what was agreed and its own wishes not yet answered.</summary>
    public sealed class TogetherGuestCopy
    {
        private TogetherShared agreed, shown;
        /// <summary>The number of the last wish made in this slot.</summary>
        public int Number { get; set; }
        private readonly List<TogetherWish> pending = new List<TogetherWish>();

        /// <summary>The wishes not yet answered, oldest first.</summary>
        public IReadOnlyList<TogetherWish> Pending => pending;

        public TogetherGuestCopy(AdventureState state)
        {
            agreed = TogetherShared.Of(state);
            shown = agreed.Clone();
        }

        /// <summary>Who led and follows now: all were last told this, and these of one's own never reached them.</summary>
        public TogetherGuestCopy(AdventureState state, TogetherShared told, IEnumerable<TogetherWish> open, int number)
        {
            agreed = told.Clone();
            pending.AddRange(open);
            Number = number;
            Show(state);
        }

        /// <summary>What the leader last told, without one's own wishes.</summary>
        public TogetherShared Agreed => agreed;

        /// <summary>What has changed in the guest's game since the last look, as a new wish; or null.</summary>
        public TogetherWish Compare(AdventureState state)
        {
            TogetherShared now = TogetherShared.Of(state);
            TogetherChanges changes = now.Since(shown);
            changes.Places = 0; // the host's to say
            if (changes.Empty) return null;
            shown = now;
            var wish = new TogetherWish { Number = ++Number, Players = state.Players.Count, Changes = changes };
            pending.Add(wish);
            return wish;
        }

        /// <summary>
        /// The host told a change. <paramref name="mine"/>: the number of the own wish it answers, or 0.
        /// <see cref="Compare"/> first, so that nothing done meanwhile is overwritten.
        /// </summary>
        public void Answer(AdventureState state, TogetherChanges changes, int mine, List<Need> given)
        {
            agreed.Apply(changes);
            if (mine > 0) pending.RemoveAll(w => w.Number == mine);
            Show(state);
            if (given != null && given.Count > 0) TogetherRules.GiveBack(state, given);
        }

        /// <summary>After a lost connection: all of it anew. Wishes up to <paramref name="taken"/> are in it.</summary>
        public void Again(AdventureState state, TogetherShared all, int taken)
        {
            agreed = all;
            pending.RemoveAll(w => w.Number <= taken);
            Number = System.Math.Max(Number, taken);
            Show(state);
        }

        private void Show(AdventureState state)
        {
            TogetherShared view = agreed.Clone();
            foreach (TogetherWish wish in pending) view.Apply(wish.Changes);
            view.PutInto(state);
            shown = TogetherShared.Of(state);
        }
    }
}
