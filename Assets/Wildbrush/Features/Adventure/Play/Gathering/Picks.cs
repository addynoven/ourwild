using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// What was picked and when, by <see cref="Growth.Key"/>. Only that: everything else follows from the seed,
    /// so the save stays small. Things come back by themselves after <see cref="Growth.Back"/> days.
    /// </summary>
    public sealed class Picks
    {
        private const byte Version = 1;
        private const int Most = 60000;

        private struct Pick
        {
            public int Day;
            /// <summary>How often it was worked on: a fallen tree gives several times.</summary>
            public byte Used;
        }

        private readonly Dictionary<int, Pick> all = new Dictionary<int, Pick>();
        private readonly List<int> over = new List<int>();

        public int Count => all.Count;

        /// <summary>How often this was taken from since it last was whole.</summary>
        public int Used(int key, int day) => all.TryGetValue(key, out Pick pick) && day < pick.Day + Growth.Back(key) ? pick.Used : 0;

        /// <summary>All there is, as it stands (playing together).</summary>
        public void Each(Action<int, int, int> seen)
        {
            foreach (KeyValuePair<int, Pick> pair in all) seen(pair.Key, pair.Value.Day, pair.Value.Used);
        }

        /// <summary>As the host says it is.</summary>
        public void Set(int key, int day, int used) => all[key] = new Pick { Day = day, Used = (byte)Math.Min(255, Math.Max(0, used)) };

        public void Remove(int key) => all.Remove(key);

        /// <summary>Somebody else took from it: never less than is known, so that two at once count once.</summary>
        public void Merge(int key, int day, int used, int today)
        {
            day = Math.Min(day, today);
            if (today >= day + Growth.Back(key)) return;
            if (all.TryGetValue(key, out Pick had) && today < had.Day + Growth.Back(key)) Set(key, Math.Max(day, had.Day), Math.Max(used, had.Used));
            else Set(key, day, used);
        }

        /// <summary>Once more on this day.</summary>
        public void Take(int key, int day) => all[key] = new Pick { Day = day, Used = (byte)Math.Min(255, Used(key, day) + 1) };

        /// <summary>Forget what has come back.</summary>
        public void Tidy(int day)
        {
            over.Clear();
            foreach (KeyValuePair<int, Pick> pair in all)
                if (day >= pair.Value.Day + Growth.Back(pair.Key))
                    over.Add(pair.Key);
            foreach (int key in over) all.Remove(key);
        }

        public void Write(BinaryWriter to)
        {
            to.Write(Version);
            to.Write(all.Count);
            foreach (KeyValuePair<int, Pick> pair in all)
            {
                to.Write(pair.Key);
                to.Write((ushort)Math.Min(ushort.MaxValue, pair.Value.Day));
                to.Write(pair.Value.Used);
            }
        }

        public void Read(BinaryReader from)
        {
            all.Clear();
            if (from.ReadByte() != Version) throw new InvalidDataException("Picked things of another version");
            int count = from.ReadInt32();
            if (count < 0 || count > Most) throw new InvalidDataException("Bad count of picked things");
            for (int i = 0; i < count; i++) all[from.ReadInt32()] = new Pick { Day = from.ReadUInt16(), Used = from.ReadByte() };
        }
    }
}
