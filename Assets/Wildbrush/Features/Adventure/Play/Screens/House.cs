using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>A box on the ground in metres of the cabin, or on a page in its units.</summary>
    internal readonly struct Box
    {
        public readonly float X, Y, W, H;

        public Box(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public float MidX => X + W / 2f;
        public float MidY => Y + H / 2f;
        public bool Has(float x, float y) => x >= X && y >= Y && x < X + W && y < Y + H;
    }

    internal enum RoomLook { Fog, Possible, Built }

    /// <summary>One room and its cards, as the plan shows them.</summary>
    internal sealed class RoomPlan
    {
        public string Id, Name;
        /// <summary>From above: x across, y the way to the lake (z). No size: it is no room of the house.</summary>
        public Box Floor;
        public bool Upstairs;
        /// <summary>In order of their steps.</summary>
        public readonly List<UpgradeCard> Cards = new List<UpgradeCard>();
        /// <summary>The highest step that is built, 0 for none.</summary>
        public int Step;
        /// <summary>The next one to build, or null when all is done or nothing is known.</summary>
        public UpgradeCard Next;
        public RoomLook Look;
    }

    /// <summary>The cabin from above. Measures: docs/adventure-parts.md, section 1. No Unity.</summary>
    internal static class House
    {
        private static readonly (string id, string name, float x0, float x1, float z0, float z1, bool up)[] rooms =
        {
            ("kitchen", "Kitchen", -4f, 1f, -7f, -3f, false),
            ("workshop", "Workshop", 1f, 5.5f, -7f, -3f, false),
            ("greenhouse", "Greenhouse", -8f, -4f, -7f, -3f, false),
            ("reading", "Reading corner", -8f, -4f, -2.95f, 1.2f, false),
            ("bedroom", "Bedroom", -3f, 3f, -7f, -3f, true),
            ("pier", "Pier", -3f, 3.2f, 6.8f, 14f, false)
        };

        /// <summary>What a card belongs to: what it shows, else the front of its id ("kitchen_2").</summary>
        private static string RoomOf(UpgradeCard card)
        {
            if (!string.IsNullOrEmpty(card.Shows)) return card.Shows;
            int cut = card.Id.LastIndexOf('_');
            return cut > 0 ? card.Id.Substring(0, cut) : card.Id;
        }

        /// <summary>The room's name for a card of a room, else the card's own.</summary>
        public static string NameOf(UpgradeCard card)
        {
            string id = RoomOf(card);
            foreach (var room in rooms)
                if (room.id == id)
                    return room.name;
            return string.IsNullOrEmpty(card.Name) ? id : card.Name;
        }

        /// <summary>All rooms as they are now, then what else can be built, one each.</summary>
        public static List<RoomPlan> Of(AdventureState state)
        {
            var all = new List<RoomPlan>();
            foreach (var room in rooms)
                all.Add(new RoomPlan
                {
                    Id = room.id, Name = room.name, Upstairs = room.up,
                    Floor = new Box(room.x0, room.z0, room.x1 - room.x0, room.z1 - room.z0)
                });
            foreach (UpgradeCard card in Book.Cards)
            {
                string id = RoomOf(card);
                RoomPlan room = all.Find(r => r.Id == id);
                if (room == null) all.Add(room = new RoomPlan { Id = id, Name = string.IsNullOrEmpty(card.Name) ? id : card.Name });
                room.Cards.Add(card);
            }
            foreach (RoomPlan room in all) See(state, room);
            return all;
        }

        internal static void See(AdventureState state, RoomPlan room)
        {
            room.Cards.Sort((a, b) => a.Step.CompareTo(b.Step));
            room.Step = 0;
            room.Next = null;
            foreach (UpgradeCard card in room.Cards)
                if (state.Built.Contains(card.Id)) room.Step = Math.Max(room.Step, card.Step);
                else if (room.Next == null) room.Next = card;
            room.Look = room.Step > 0 ? RoomLook.Built : room.Next != null && state.Open(room.Next) ? RoomLook.Possible : RoomLook.Fog;
        }

        /// <summary>Why this one cannot be begun yet, in words; null when it can.</summary>
        public static string Before(AdventureState state, UpgradeCard card)
        {
            if (state.Pierless(card)) return "No water lies before this house.";
            foreach (string id in card.After)
                if (!state.Built.Contains(id))
                {
                    UpgradeCard first = Book.Card(id);
                    if (first == null) return "Something else comes first.";
                    // The step matters only when that room is already begun.
                    return first.Step > 1 ? $"First: {NameOf(first).ToLowerInvariant()}, step {first.Step}." : $"First: the {NameOf(first).ToLowerInvariant()}.";
                }
            return state.Learned(card.Behind) ? null : "Somewhere out there lies a plan for this.";
        }

        /// <summary>What a card opens, line by line: first the things that can be made then, in one line, then
        /// each of the others in its own words.</summary>
        public static List<string> Opens(UpgradeCard card)
        {
            var names = new List<string>();
            var lines = new List<string>();
            foreach (string id in card.Opens)
                if (Perks.Words.ContainsKey(id)) lines.Add(Book.Opened(id));
                else if (Book.Recipe(id) != null || Items.Known(id)) names.Add(Book.Opened(id).ToLowerInvariant());
            if (names.Count > 0) lines.Insert(0, "Opens: " + string.Join(", ", names));
            return lines;
        }
    }

    /// <summary>Which spot of a page the arrow keys go to next. No Unity.</summary>
    internal static class Arrows
    {
        /// <summary>The nearest box that way, straight ahead before sideways; -1 when there is none.</summary>
        public static int Next(IReadOnlyList<Box> all, Box from, int right, int down)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                Box to = all[i];
                float along = right != 0 ? (to.MidX - from.MidX) * right : (to.MidY - from.MidY) * down;
                if (along <= 1f) continue;
                float across = right != 0 ? Gap(from.Y, from.H, to.Y, to.H) : Gap(from.X, from.W, to.X, to.W);
                float lean = right != 0 ? Math.Abs(to.MidY - from.MidY) : Math.Abs(to.MidX - from.MidX);
                float far = along + across * 3f + lean * .2f;
                if (far >= least) continue;
                least = far;
                best = i;
            }
            return best;
        }

        private static float Gap(float a, float wideA, float b, float wideB) => Math.Max(0f, Math.Max(a, b) - Math.Min(a + wideA, b + wideB));
    }
}
