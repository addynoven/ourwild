using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What was picked, felled and broken, and what lies on the ground.</summary>
    internal sealed class GatherShares : IShares
    {
        private const byte Picked_ = 0, Lies = 1;

        private readonly Picks picks;
        private readonly List<Dropped> drops;
        private readonly Func<int> today;
        /// <summary>Heaps that are gone, so that asking twice does not bring one back.</summary>
        private readonly HashSet<int> gone = new HashSet<int>();
        /// <summary>For the picture; any may be null.</summary>
        public Action<int> Picked;
        public Action<Dropped> Put, Less;
        public Action Anew;
        private bool anew;

        public GatherShares(Picks picks, List<Dropped> drops, Func<int> today)
        {
            this.picks = picks;
            this.drops = drops;
            this.today = today;
        }

        public void Look(Dictionary<SharedThing, SharedMark> into)
        {
            picks.Each((key, day, used) => into[new SharedThing(Picked_, key)] = new SharedMark(day * 256L + used));
            foreach (Dropped drop in drops)
                into[new SharedThing(Lies, drop.Id)] = new SharedMark(drop.Count, drop.Item, drop.At.x, drop.At.y, drop.At.z, drop.Yaw);
        }

        public void Set(in SharedThing thing, SharedMark? now)
        {
            if (thing.List == Picked_)
            {
                if (!(now is SharedMark pick)) picks.Remove(thing.Number);
                else
                {
                    picks.Set(thing.Number, (int)(pick.N / 256), (int)(pick.N % 256));
                    Picked?.Invoke(thing.Number);
                }
                return;
            }
            Dropped drop = Find(thing.Number);
            if (!(now is SharedMark heap))
            {
                // Remembered by all: whoever leads next must not let an old asking bring it back.
                gone.Add(thing.Number);
                if (drop == null) return;
                drops.Remove(drop);
                drop.Count = 0;
                Less?.Invoke(drop);
            }
            else if (drop == null) Add(thing.Number, heap);
            else if (drop.Count != (int)heap.N)
            {
                drop.Count = (int)heap.N;
                Less?.Invoke(drop);
            }
        }

        public void Take(in SharedThing thing, SharedMark? before, SharedMark? now)
        {
            if (thing.List == Picked_)
            {
                // A guest forgetting what has grown again says nothing: the host's days count.
                if (!(now is SharedMark pick)) return;
                picks.Merge(thing.Number, (int)(pick.N / 256), (int)(pick.N % 256), today());
                Picked?.Invoke(thing.Number);
                return;
            }
            Dropped drop = Find(thing.Number);
            if (now is SharedMark heap)
            {
                if (!before.HasValue)
                {
                    if (drop == null && !gone.Contains(thing.Number) && heap.N > 0 && heap.Text.Length > 0) Add(thing.Number, heap);
                }
                else if (drop != null && heap.N < drop.Count)
                {
                    // Two who take at once both have it; the heap is less only once.
                    drop.Count = (int)Math.Max(1, heap.N);
                    Less?.Invoke(drop);
                }
                return;
            }
            gone.Add(thing.Number);
            if (drop == null) return;
            drops.Remove(drop);
            drop.Count = 0;
            Less?.Invoke(drop);
        }

        public void Done(bool all)
        {
            if (all || anew) Anew?.Invoke();
            anew = false;
        }

        private Dropped Find(int id)
        {
            foreach (Dropped drop in drops)
                if (drop.Id == id)
                    return drop;
            return null;
        }

        private void Add(int id, in SharedMark heap)
        {
            var drop = new Dropped { Id = id, Item = heap.Text, Count = (int)heap.N, At = new Vector3(heap.A, heap.B, heap.C), Yaw = heap.D };
            drops.Add(drop);
            Put?.Invoke(drop);
        }
    }

    /// <summary>The campfires and the beds of the garden.</summary>
    internal sealed class CraftShares : IShares
    {
        private const byte Fires = 0, Beds = 1;

        private readonly CraftData data;
        private readonly Func<int> today;

        public CraftShares(CraftData data, Func<int> today)
        {
            this.data = data;
            this.today = today;
        }

        public void Look(Dictionary<SharedThing, SharedMark> into)
        {
            // Told by half hours of wood: a burning fire is no news every moment.
            foreach (KeyValuePair<string, Fire> pair in data.Fires)
                into[new SharedThing(Fires, 0, pair.Key)] = new SharedMark((long)Math.Ceiling(pair.Value.Fuel * 2f), "", pair.Value.Fuel);
            foreach (KeyValuePair<string, Bed> pair in data.Beds)
            {
                Bed bed = pair.Value;
                into[new SharedThing(Beds, 0, pair.Key)] = new SharedMark(bed.WateredDay * 1000L + (long)(bed.Grown * 100f), bed.Seed, bed.Grown, bed.WateredDay);
            }
        }

        public void Set(in SharedThing thing, SharedMark? now)
        {
            // A fire or a bed is never gone; one the host has not built yet stays as it is.
            if (!(now is SharedMark mark)) return;
            if (thing.List == Fires) data.FireAt(thing.Name).Fuel = mark.A;
            else
            {
                Bed bed = data.BedAt(thing.Name);
                bed.Seed = mark.Text.Length == 0 ? null : mark.Text;
                bed.Grown = mark.A;
                bed.WateredDay = (int)mark.B;
            }
        }

        public void Take(in SharedThing thing, SharedMark? before, SharedMark? now)
        {
            if (!(now is SharedMark mark)) return;
            if (thing.List == Fires)
            {
                // More wood than before: somebody fed it. Less is only burning.
                if (mark.A > (before?.A ?? 0f) + .05f) data.FireAt(thing.Name).Feed();
                return;
            }
            Bed bed = data.BedAt(thing.Name);
            string was = before?.Text ?? "", seed = mark.Text;
            if (was != seed)
            {
                if (seed.Length == 0)
                {
                    if (bed.Seed == was)
                    {
                        bed.Seed = null;
                        bed.Grown = 0f;
                    }
                }
                else if (bed.Empty && Array.IndexOf(Garden.Seeds, seed) >= 0) bed.Sow(seed);
            }
            if (mark.B > (before?.B ?? 0f)) bed.Water(today());
        }

        public void Done(bool all) { }
    }
}
