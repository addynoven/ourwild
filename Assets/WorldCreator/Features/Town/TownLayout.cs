using System;
using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>A part that knows when it started to grow.</summary>
    public readonly struct GrowingPart
    {
        public readonly Part Part;
        public readonly float Birth;

        public GrowingPart(Part part, float birth)
        {
            Part = part;
            Birth = birth;
        }
    }

    /// <summary>
    /// Remembers what the town looked like last time: which parts are new (they grow in) and which
    /// spatial chunks changed (only their meshes are rebuilt).
    /// </summary>
    public sealed class TownLayout
    {
        public const int ChunkSize = 10;

        private readonly Dictionary<string, (float birth, int hash)> known =
            new Dictionary<string, (float, int)>();
        private readonly Dictionary<(int, int, int), int> signatures = new Dictionary<(int, int, int), int>();

        /// <summary>
        /// Returns only the chunks whose content changed; an empty list means "this chunk is gone".
        /// </summary>
        public Dictionary<(int, int, int), List<GrowingPart>> Update(IReadOnlyList<Part> parts, float now)
        {
            var chunks = new Dictionary<(int, int, int), List<GrowingPart>>();
            var sums = new Dictionary<(int, int, int), int>();
            var alive = new HashSet<string>();
            foreach (Part part in parts)
            {
                int hash = part.ContentHash();
                float birth;
                if (!known.TryGetValue(part.Id, out var old)) birth = now + Delay(part);
                // A piece that changed shape gives a small soft bounce instead of snapping.
                else if (old.hash != hash) birth = Math.Max(old.birth, now - 0.13f);
                else birth = old.birth;
                known[part.Id] = (birth, hash);
                alive.Add(part.Id);

                Prim anchor = part.Prims[0];
                var key = (Cell(anchor.X), Cell(anchor.Y), Cell(anchor.Z));
                if (!chunks.TryGetValue(key, out List<GrowingPart> list))
                {
                    chunks[key] = list = new List<GrowingPart>();
                    sums[key] = 17;
                }
                list.Add(new GrowingPart(part, birth));
                unchecked
                {
                    // Order independent, so a different scan order is not a change.
                    sums[key] += (part.Id.GetHashCode() * 397) ^ hash;
                }
            }

            var gone = new List<string>();
            foreach (string id in known.Keys)
                if (!alive.Contains(id))
                    gone.Add(id);
            foreach (string id in gone) known.Remove(id);

            var dirty = new Dictionary<(int, int, int), List<GrowingPart>>();
            foreach (var chunk in chunks)
                if (!signatures.TryGetValue(chunk.Key, out int before) || before != sums[chunk.Key])
                    dirty[chunk.Key] = chunk.Value;
            foreach (var key in signatures.Keys)
                if (!chunks.ContainsKey(key))
                    dirty[key] = new List<GrowingPart>();

            signatures.Clear();
            foreach (var sum in sums) signatures[sum.Key] = sum.Value;
            return dirty;
        }

        private static int Cell(float v) => (int)Math.Floor(v / ChunkSize);

        /// <summary>Walls first, then roofs, then the small things.</summary>
        private static float Delay(Part part)
        {
            float jitter = (float)Hash.Start().Add(part.Id).Unit;
            switch (part.Kind)
            {
                case PartKind.Wall:
                case PartKind.Rock: return jitter * 0.08f;
                case PartKind.Trim:
                case PartKind.Roof: return 0.12f + jitter * 0.1f;
                default: return 0.22f + jitter * 0.28f;
            }
        }
    }
}
