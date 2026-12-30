using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    public enum Chapter { Plants, Mushrooms, Fish, Animals, Places, Finds }

    /// <summary>One drawing of the sketchbook, found or not.</summary>
    public struct Sketch
    {
        public Chapter Chapter;
        /// <summary>Item id, animal, place type or find id. Empty for a find not yet guessed.</summary>
        public string Id;
        public string Name, Words;
        public bool Found;
        /// <summary>First found on this day; 0 when unknown.</summary>
        public int Day;
        public int Count;
        /// <summary>Kilograms of the heaviest, for fish.</summary>
        public double Best;
    }

    /// <summary>What the sketchbook, the compass and the map know, without a picture.</summary>
    public static class JournalRules
    {
        /// <summary>Kept in Numbers: the spot of the place found last (one more than its number), days an animal was met.</summary>
        public const string LastPlace = "journal.last", MetDays = "journal.met.";

        private static readonly (string id, string name, string words)[] animals =
        {
            ("fox", "Fox", "Watches from the edge of things. Comes closer if one waits."),
            ("rabbit", "Rabbit", "Two ears, one thought, gone."),
            ("deer", "Deer", "Steps as if the ground were asleep."),
            ("stag", "Stag", "Carries a small forest on its head."),
            ("bear", "Bear", "Give it the path. There are others."),
            ("duck", "Duck", "Argues softly with its own reflection."),
            ("owl", "Owl", "Asks the same question every night."),
            ("songbird", "Songbird", "The first to know that it is morning.")
        };

        private static readonly (PlaceType type, string name, string words)[] places =
        {
            (PlaceType.Cave, "Cave", "It breathes cold, summer and winter."),
            (PlaceType.Ruin, "Ruin", "Walls that remember a roof."),
            (PlaceType.RadioTower, "Radio tower", "Rust and wire on the highest hill."),
            (PlaceType.Lighthouse, "Lighthouse", "A lamp for boats that no longer pass."),
            (PlaceType.Camp, "Old camp", "Cold ashes, and somebody's careful knots."),
            (PlaceType.BearDen, "Bear den", "Warm smell. Walk on quietly."),
            (PlaceType.FoxDen, "Fox den", "Small tracks, all leading in."),
            (PlaceType.Lake, "Lake", "Holds the whole sky without trying."),
            (PlaceType.Pier, "Pier", "Boards that end where thinking starts."),
            (PlaceType.Clearing, "Clearing", "A room in the forest, open above."),
            (PlaceType.Quarry, "Quarry", "Somebody took stones here, one by one."),
            (PlaceType.BerryPatch, "Berry patch", "Stained fingers guaranteed."),
            (PlaceType.MushroomWood, "Mushroom wood", "Damp, quiet and generous.")
        };

        public static string PlaceName(PlaceType type)
        {
            foreach ((PlaceType one, string name, string _) in places)
                if (one == type)
                    return name;
            return type == PlaceType.Cabin ? "Home" : "";
        }

        public static bool IsAnimal(string id) => Array.Exists(animals, a => a.id == id);

        /// <summary>"chapel_bell": "Chapel bell".</summary>
        public static string Plain(string id)
        {
            string words = (id ?? "").Replace('_', ' ').Trim();
            return words.Length == 0 ? "" : char.ToUpperInvariant(words[0]) + words.Substring(1);
        }

        private static bool ChapterOf(ItemKind kind, out Chapter chapter)
        {
            chapter = kind == ItemKind.Mushroom ? Chapter.Mushrooms : kind == ItemKind.Fish ? Chapter.Fish
                : kind == ItemKind.Find ? Chapter.Finds : Chapter.Plants;
            return kind == ItemKind.Plant || kind == ItemKind.Food || kind == ItemKind.Mushroom || kind == ItemKind.Fish || kind == ItemKind.Find;
        }

        private static Sketch Make(AdventureState state, Chapter chapter, string id, string name, string words)
        {
            Entry entry = state.Find(id);
            return new Sketch
            {
                Chapter = chapter, Id = id, Name = name, Words = words, Found = entry != null,
                Day = entry?.Day ?? 0, Count = entry?.Count ?? 0
            };
        }

        /// <summary>The item a numbered find is one of: "carving_3" is a "carving". Else the id itself.</summary>
        public static string ItemOf(string id)
        {
            int cut = id?.LastIndexOf('_') ?? -1;
            if (cut <= 0 || !int.TryParse(id.Substring(cut + 1), out _)) return id;
            string item = id.Substring(0, cut);
            return Items.Known(item) ? item : id;
        }

        /// <summary>
        /// The name a place has of its own, from the places part (<c>PlaceTitles.Name</c>, looked up so that the
        /// book works without it); else the name of its kind.
        /// </summary>
        public static string SpotName(WorldData world, int index)
        {
            MethodInfo name = typeof(JournalRules).Assembly.GetType("Wildbrush.Adventure.Play.PlaceTitles")?.GetMethod("Name",
                new[] { typeof(int), typeof(IReadOnlyList<MapPlace>), typeof(int) });
            var own = name?.Invoke(null, new object[] { world.Seed, world.Spots, index }) as string;
            return string.IsNullOrEmpty(own) ? PlaceName(world.Spots[index].Type) : own;
        }

        /// <summary>Been there, or looked down on it from the mended tower.</summary>
        private static bool Seen(AdventureState state, int spot) =>
            state.Known.Contains("been_" + spot) || state.Known.Contains("seen_" + spot) || state.Find("place_" + spot) != null;

        /// <summary>All drawings of the book, chapter by chapter.</summary>
        public static List<Sketch> Pages(AdventureState state, WorldData world = null)
        {
            var all = new List<Sketch>();
            foreach (ItemInfo item in Items.All)
            {
                if (!ChapterOf(item.Kind, out Chapter chapter) || chapter == Chapter.Finds) continue;
                Sketch sketch = Make(state, chapter, item.Id, item.Name, item.Words);
                if (chapter == Chapter.Fish) sketch.Best = state.Number("fish.best." + item.Id);
                all.Add(sketch);
            }
            foreach ((string id, string name, string words) in animals)
            {
                Sketch sketch = Make(state, Chapter.Animals, id, name, words);
                if (sketch.Found) sketch.Count = Math.Max(1, (int)state.Number(MetDays + id));
                all.Add(sketch);
            }
            foreach ((PlaceType type, string name, string words) in places)
            {
                Sketch sketch = Make(state, Chapter.Places, type.ToString(), name, words);
                int been = Goals.Been(state, type);
                sketch.Found |= been > 0;
                if (sketch.Found) sketch.Count = Math.Max(1, been);
                // Those with a name of their own are written under it.
                var named = new List<string>();
                for (int i = 0; world != null && i < world.Spots.Count && named.Count < 4; i++)
                    if (world.Spots[i].Type == type && state.Find("place_" + i) != null)
                        named.Add(SpotName(world, i));
                if (named.Count > 0) sketch.Words += "\n" + string.Join(", ", named);
                all.Add(sketch);
            }
            // The finds of the last goal have ids of their own; the ones still out there are blank pages.
            var ids = new List<string>();
            foreach (string known in state.Known)
                if (known.StartsWith("find_", StringComparison.Ordinal))
                    ids.Add(known.Substring(5));
            ids.Sort(StringComparer.Ordinal);
            int finds = 0;
            var numbered = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                finds++;
                string item = ItemOf(id);
                numbered.Add(item);
                Blueprint plan = Blueprints.Of(id);
                string name = plan?.Name, words = plan?.Words;
                if (plan == null && Items.Known(item))
                {
                    name = item == "letter" ? LetterWords.Of(id).title : Items.Of(item).Name;
                    words = Items.Of(item).Words;
                }
                Sketch sketch = Make(state, Chapter.Finds, id, name ?? Plain(id), words ?? "Kept, and drawn before it could be forgotten.");
                sketch.Found = true;
                sketch.Count = Math.Max(1, sketch.Count);
                all.Add(sketch);
            }
            // Picked up without a number of its own.
            foreach (ItemInfo item in Items.All)
                if (item.Kind == ItemKind.Find && state.Find(item.Id) != null && !numbered.Contains(item.Id))
                    all.Add(Make(state, Chapter.Finds, item.Id, item.Name, item.Words));
            for (; finds < Goals.AllFinds; finds++)
                all.Add(new Sketch { Chapter = Chapter.Finds, Id = "", Name = "", Words = "" });
            return all;
        }

        /// <summary>Something was told: write it into the book where nobody else has.</summary>
        public static void Heard(AdventureState state, WorldData world, string what, string which, float amount, float x, float z)
        {
            if (string.IsNullOrEmpty(which)) return;
            switch (what)
            {
                case "gained":
                    if (state.Find(which) == null) state.Note(which);
                    break;
                case "caught":
                    if (state.Find(which) == null) state.Note(which);
                    if (amount > state.Number("fish.best." + which)) state.Numbers["fish.best." + which] = amount;
                    break;
                case "met":
                    string animal = which.ToLowerInvariant();
                    if (state.Find(animal) == null) state.Note(animal);
                    state.Numbers[MetDays + animal] = state.Number(MetDays + animal) + 1;
                    break;
                case "found":
                    if (state.Find(which) == null) state.Note(which);
                    if (Enum.TryParse(which, out PlaceType type)) Remember(state, world, type, x, z);
                    break;
                case "entered" when which == "cave":
                    if (state.Find(nameof(PlaceType.Cave)) == null) state.Note(nameof(PlaceType.Cave));
                    Remember(state, world, PlaceType.Cave, x, z);
                    break;
            }
        }

        private static void Remember(AdventureState state, WorldData world, PlaceType type, float x, float z)
        {
            int nearest = -1;
            double best = double.PositiveInfinity;
            for (int i = 0; i < world.Spots.Count; i++)
            {
                MapPlace place = world.Spots[i];
                double far = (place.X - x) * (place.X - x) + (place.Z - z) * (place.Z - z);
                if (place.Type != type || far >= best || far > (place.Radius + 60.0) * (place.Radius + 60.0)) continue;
                best = far;
                nearest = i;
            }
            if (nearest >= 0) state.Numbers[LastPlace] = nearest + 1;
        }

        /// <summary>
        /// The places of the map to show: home, and those one has been to. With the wide map also the others,
        /// only guessed at (faint, without a name).
        /// </summary>
        public static List<(MapPlace place, string name, bool faint)> Marks(AdventureState state, WorldData world)
        {
            var marks = new List<(MapPlace, string, bool)>();
            bool wide = state.Known.Contains("map_wide");
            for (int i = 0; i < world.Spots.Count; i++)
            {
                MapPlace place = world.Spots[i];
                if (place.Type == PlaceType.Start) continue;
                if (place.Type == PlaceType.Cabin || Seen(state, i)) marks.Add((place, PlaceName(place.Type) == "" ? "" : SpotName(world, i), false));
                else if (wide) marks.Add((place, "?", true));
            }
            return marks;
        }

        /// <summary>Degrees from north, clockwise, of the way from here to there.</summary>
        public static float Bearing(float x, float z, float toX, float toZ) =>
            (float)(Math.Atan2(toX - x, toZ - z) * 180 / Math.PI);

        /// <summary>
        /// Where a bearing stands on the compass strip while one looks along yaw: -1 the left end, 0 the middle,
        /// 1 the right end. False when it is beyond an end; then <paramref name="at"/> is that end.
        /// </summary>
        public static bool OnStrip(float bearing, float yaw, out float at, float half = 90f)
        {
            float off = (bearing - yaw) % 360f;
            if (off > 180f) off -= 360f;
            if (off < -180f) off += 360f;
            at = Math.Max(-1f, Math.Min(1f, off / half));
            return Math.Abs(off) <= half;
        }

        public static string Weight(double kg) => kg >= .995
            ? kg.ToString("0.0", CultureInfo.InvariantCulture) + " kg"
            : Math.Max(1, Math.Round(kg * 1000)).ToString("0", CultureInfo.InvariantCulture) + " g";

        public static string Hours(double seconds) => seconds < 3600
            ? (int)(seconds / 60) + " minutes"
            : (seconds / 3600).ToString("0.0", CultureInfo.InvariantCulture) + " hours";
    }
}
