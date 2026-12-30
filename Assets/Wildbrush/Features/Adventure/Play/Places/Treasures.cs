using System;
using System.Collections.Generic;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One find of the map: which item lies in which nook of which place.</summary>
    public struct Treasure
    {
        /// <summary>For ever its own: "letter_01", "photo_1", "radio_part_2", "blueprint_3". Saved when taken.</summary>
        public string Id;
        public string Item;
        /// <summary>Index into <see cref="WorldData.Spots"/>, and the nook there.</summary>
        public int Place, Nook;
        public int Number;
    }

    /// <summary>
    /// What was left behind in the valley, spread from the seed: always all blueprints and the parts of the tower,
    /// the first blueprint in the camp or ruin nearest to the cabin, and enough else that the sketchbook can be filled.
    /// </summary>
    public static class Treasures
    {
        private static readonly (string item, int least, int most)[] Others = { ("letter", 6, 10), ("photo", 3, 5), ("carving", 3, 6), ("old_key", 1, 3) };

        /// <summary>How many finds a place of this kind has when the map has places enough.</summary>
        private static int Room(PlaceType type)
        {
            switch (type)
            {
                case PlaceType.Ruin:
                case PlaceType.Camp: return 3;
                case PlaceType.RadioTower:
                case PlaceType.Lighthouse:
                case PlaceType.Quarry:
                case PlaceType.Clearing:
                case PlaceType.Pier: return 2;
                default: return 1;
            }
        }

        public static List<Treasure> Spread(int seed, IReadOnlyList<MapPlace> spots)
        {
            var all = new List<Treasure>();
            var room = new int[spots.Count];
            float homeX = 0f, homeZ = 0f;
            int slots = 0;
            bool any = false;
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].Type == PlaceType.Cabin) (homeX, homeZ) = (spots[i].X, spots[i].Z);
                if (!Scene.Has(spots[i].Type)) continue;
                any = true;
                slots += room[i] = Room(spots[i].Type);
            }
            if (!any) return all;

            // What must be there: the plans, the parts, and of the others so many that there are 24 in all.
            var wanted = new List<(string item, int number)>();
            for (int i = 1; i <= Blueprints.All.Count; i++) wanted.Add(("blueprint", i));
            for (int i = 1; i <= AdventureState.TowerParts; i++) wanted.Add(("radio_part", i));
            foreach ((string item, int least, int _) in Others)
                for (int i = 1; i <= least; i++)
                    wanted.Add((item, i));
            // A map with few places has more at each.
            for (int more = 1; slots < wanted.Count && more <= Scene.Nook; more++)
                for (int i = 0; i < room.Length && slots < wanted.Count; i++)
                    if (Scene.Has(spots[i].Type) && room[i] < Scene.Nook)
                    {
                        room[i]++;
                        slots++;
                    }
            for (int extra = 1; extra < 6; extra++)
                foreach ((string item, int least, int most) in Others)
                    if (least + extra <= most && wanted.Count < slots)
                        wanted.Add((item, least + extra));

            var used = new int[spots.Count];
            var same = new Dictionary<(string, int), int>();
            foreach ((string item, int number) in wanted)
            {
                int best = -1;
                double least = double.PositiveInfinity;
                for (int i = 0; i < spots.Count; i++)
                {
                    if (used[i] >= room[i]) continue;
                    double score = Score(seed, item, number, spots[i], i, homeX, homeZ)
                        + 100 * (same.TryGetValue((item, i), out int there) ? there : 0) + used[i] * 2;
                    if (score >= least) continue;
                    least = score;
                    best = i;
                }
                if (best < 0) break;
                same[(item, best)] = same.TryGetValue((item, best), out int count) ? count + 1 : 1;
                all.Add(new Treasure
                {
                    Id = item + "_" + (item == "letter" ? number.ToString("00") : number.ToString()), Item = item, Number = number, Place = best, Nook = used[best]++
                });
            }
            return all;
        }

        /// <summary>Less is a better place for this thing.</summary>
        private static double Score(int seed, string item, int number, in MapPlace place, int index, float homeX, float homeZ)
        {
            bool lived = place.Type == PlaceType.Camp || place.Type == PlaceType.Ruin;
            if (item == "blueprint" && number == 1)
            {
                double dx = place.X - homeX, dz = place.Z - homeZ;
                return Math.Sqrt(dx * dx + dz * dz) + (lived ? 0 : 100000);
            }
            double score = Hash.Seeded(seed).Add("find").Add(item).Add(number).Add(index).Unit * 10;
            switch (item)
            {
                // Plans lie where somebody worked or slept.
                case "blueprint": return score + (lived || place.Type == PlaceType.Quarry ? 0 : Room(place.Type) > 1 ? 4 : 30);
                // The parts were carried off: never at the tower itself.
                case "radio_part": return score + (place.Type == PlaceType.RadioTower || place.Type == PlaceType.Lighthouse ? 60 : 0);
                case "old_key": return score + (place.Type == PlaceType.Ruin ? 0 : 5);
                default: return score;
            }
        }
    }

    /// <summary>The names of the places of a map: always the same for the same map.</summary>
    public static class PlaceTitles
    {
        /// <summary>The page in the sketchbook of the place with this index in World.Spots: "place_7".</summary>
        public static string Page(int index) => "place_" + index;

        /// <summary>"Lanternmoor, an old chapel".</summary>
        public static string Line(WorldData world, int index) => Name(world.Seed, world.Spots, index) + ", " + What(world.Spots[index]);

        /// <summary>A name of its own from the map's lists, never one twice.</summary>
        public static string Name(int seed, IReadOnlyList<MapPlace> spots, int index)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            string name = null;
            for (int i = 0; i <= index; i++)
            {
                if (!Scene.Has(spots[i].Type)) continue;
                string[] list = NameLists.Of(Kind(spots[i].Type));
                int start = (int)(Hash.Seeded(seed).Add("title").Add(i).Value % (uint)list.Length);
                for (int k = 0; k < list.Length; k++)
                    if (used.Add(name = list[(start + k) % list.Length]))
                        break;
            }
            return name;
        }

        private static PlaceKind Kind(PlaceType type)
        {
            switch (type)
            {
                case PlaceType.RadioTower:
                case PlaceType.Quarry:
                case PlaceType.BearDen: return PlaceKind.Hill;
                case PlaceType.Lighthouse: return PlaceKind.Cape;
                case PlaceType.Clearing:
                case PlaceType.BerryPatch: return PlaceKind.Meadow;
                case PlaceType.MushroomWood:
                case PlaceType.FoxDen: return PlaceKind.Wood;
                case PlaceType.Pier: return PlaceKind.Bay;
                default: return PlaceKind.Land;
            }
        }

        public static string What(in MapPlace place)
        {
            switch (place.Type)
            {
                case PlaceType.Ruin:
                    switch (place.Look)
                    {
                        case 0: return "an old chapel";
                        case 1: return "what is left of a house";
                        case 2: return "a wall with one window";
                        case 3: return "an arch without a house";
                        case 4: return "a ring of stones";
                        default: return "a forgotten well";
                    }
                case PlaceType.RadioTower: return "the old radio tower";
                case PlaceType.Lighthouse: return "a lighthouse, far from any ship";
                case PlaceType.Camp: return "somebody's old camp";
                case PlaceType.Quarry: return place.Look == 0 ? "a bank of grey clay" : "a silent quarry";
                case PlaceType.Clearing: return "a clearing full of light";
                case PlaceType.BerryPatch: return "a berry patch";
                case PlaceType.MushroomWood: return "good ground for mushrooms";
                case PlaceType.BearDen: return "a large den. Walk softly";
                case PlaceType.FoxDen: return "a small den";
                case PlaceType.Pier: return "a landing place";
                default: return "a quiet place";
            }
        }
    }
}
