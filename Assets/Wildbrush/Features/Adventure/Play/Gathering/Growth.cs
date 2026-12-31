using System;
using System.Collections.Generic;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What one has to do to get it.</summary>
    public enum GrownBy
    {
        Hand,
        Axe,
        Pick
    }

    /// <summary>One thing that lies or grows on the map.</summary>
    public struct Grown
    {
        public string Item, Model;
        public int Count;
        public float X, Y, Z, Yaw, Scale;
        /// <summary>Its number in its cell: the same for ever, whatever else is picked.</summary>
        public int Number;
        public GrownBy By;
        /// <summary>How often it gives before it is used up.</summary>
        public int Times;
        /// <summary>A living tree of the woods: the forest draws it while it stands. Its height in metres.</summary>
        public bool Living, Young;
        public float Tall;
    }

    /// <summary>
    /// What lies and grows in each cell of the map. All of it comes from the seed and the land: the same map
    /// always has the same things at the same places. No Unity types. What was picked is in <see cref="Picks"/>.
    /// </summary>
    public sealed partial class Growth
    {
        public const float CellSize = 16f;
        /// <summary>Within this far of the cabin there is always what a first evening needs.</summary>
        public const float HomeReach = 80f;
        private const int PerSlot = 64;

        // The number of a thing is made of these: add at the end only, saves know them.
        private enum Slot
        {
            Stick, Bolete, Chanterelle, Fly, Resin, Feather, RedBerry, BlueBerry, Mint, Yarrow, BlueFlower,
            WhiteFlower, Reed, Moss, Clay, Stone, Morel, Ink, DeadWood, Boulder, Home, TreeMoss, Living
        }

        private readonly WorldData world;
        private readonly List<Plant> trees = new List<Plant>();
        private readonly List<Rock> rocks = new List<Rock>();
        private readonly List<MapPlace> near = new List<MapPlace>();
        private readonly Dictionary<int, List<Grown>> homes = new Dictionary<int, List<Grown>>();
        private int homesOf = int.MinValue;

        private readonly Boulders stones;

        public Growth(WorldData world)
        {
            this.world = world;
            stones = new Boulders(world, CellSize);
        }

        public static int CellOf(float v) => (int)Math.Floor(v / CellSize);

        /// <summary>The name of one thing in a save: its cell and its number.</summary>
        public static int Key(int cx, int cz, int number) => ((cz + 128) << 20) | ((cx + 128) << 12) | number;

        /// <summary>
        /// The days until a thing is back after it was picked, by its key alone: a save keeps only that.
        /// </summary>
        public static int Back(int key)
        {
            int number = key & 0xFFF;
            var slot = (Slot)(number / PerSlot);
            if (slot != Slot.Home) return Days(slot);
            int which = number % PerSlot;
            return which < HomeThings.Length ? Days(HomeThings[which]) : 1;
        }

        private static int Days(Slot slot)
        {
            switch (slot)
            {
                case Slot.Stick:
                case Slot.Stone:
                    return 1;
                case Slot.RedBerry:
                case Slot.BlueBerry:
                case Slot.Mint:
                case Slot.Yarrow:
                case Slot.BlueFlower:
                case Slot.WhiteFlower:
                case Slot.Reed:
                case Slot.Feather:
                    return 2;
                case Slot.DeadWood:
                case Slot.Boulder:
                    return 5;
                case Slot.Living:
                    return 8;
                default:
                    return 3;
            }
        }

        /// <summary>
        /// The day of the last rain, which moves the mushrooms: 0 before the first. Any part that makes rain
        /// says so in State.Numbers["rain"]; without one, every third night or so is a wet one.
        /// </summary>
        public static int LastRain(int seed, int day, double told)
        {
            if (told > 0) return (int)Math.Min(told, day);
            for (int d = day; d > 1 && d > day - 30; d--)
                if (Hash.Seeded(seed).Add("wet night").Add(d).Unit < .34)
                    return d;
            return 0;
        }

        /// <summary>All that is there when nothing is picked. <paramref name="rain"/>: <see cref="LastRain"/>.</summary>
        public void Fill(int cx, int cz, int rain, List<Grown> into)
        {
            into.Clear();
            float x0 = cx * CellSize, z0 = cz * CellSize, mx = x0 + CellSize / 2, mz = z0 + CellSize / 2;
            float edge = world.WalkRadius + CellSize;
            if (mx * mx + mz * mz > edge * edge) return;
            if (homesOf != rain) Homes(rain);
            if (homes.TryGetValue(Key(cx, cz, 0), out List<Grown> home)) into.AddRange(home);

            near.Clear();
            foreach (MapPlace place in world.Spots)
            {
                float dx = place.X - mx, dz = place.Z - mz, far = place.Radius + 24f;
                if (dx * dx + dz * dz < far * far) near.Add(place);
            }
            trees.Clear();
            rocks.Clear();
            // All of them, felled or not: things are numbered by their order.
            Scatter.Trees(world, x0, z0, CellSize, trees, true);
            Scatter.Rocks(world, x0, z0, CellSize, rocks);

            Wood(cx, cz, into);
            ByRocks(cx, cz, into);
            bool wet = Wet(x0, z0);
            foreach (Wild wild in OnGround)
                if (wet || !wild.Water)
                    Points(wild, cx, cz, 0, into);
            for (int i = 0; i < trees.Count && i < PerSlot; i++) UnderTree(trees[i], i, cx, cz, into);
            // Last, as they move with the rain and must not push the others about.
            for (int i = 0; i < trees.Count && i < PerSlot; i++) Mushrooms(trees[i], i, cx, cz, rain, into);
            foreach (Wild wild in AfterRain) Points(wild, cx, cz, rain, into);
            // After all the rest, and not through Put: a standing tree takes no other thing's place.
            for (int i = 0; i < trees.Count && i < PerSlot; i++) Living(trees[i], i, into);
        }

        private void Living(in Plant tree, int i, List<Grown> into)
        {
            float edge = ForestRules.EdgeAt(world, tree.X, tree.Z);
            ForestTree look = ForestRules.Tree(tree.Look, tree.Height, edge, tree.Id);
            // Where the painting has a broken or a fallen pine, the forest shows an old one standing (ForestView.Name).
            ForestTree stands = look == ForestTree.PineBroken || look == ForestTree.PineFallen ? ForestTree.PineTallA : look;
            into.Add(new Grown
            {
                Item = "wood", Model = ForestRules.TreeNames[(int)stands], Count = 3, Times = DeadTree.Standing + DeadTree.Lying - 1, By = GrownBy.Axe,
                Number = Number(Slot.Living, i), X = tree.X, Y = tree.Y, Z = tree.Z, Yaw = ForestRules.Unit(tree.Id, 6) * 360f, Scale = 1f,
                Living = true, Young = look == ForestTree.PineYoungA || look == ForestTree.PineYoungB,
                Tall = ForestRules.Tall(look, tree.Height, edge, tree.Id)
            });
        }

        public static bool IsTree(int key) => (key & 0xFFF) / PerSlot == (int)Slot.Living;

        /// <summary>The tree of this name in a save, also when it is felled.</summary>
        public bool TreeOf(int key, out Plant tree)
        {
            tree = default;
            if (!IsTree(key)) return false;
            trees.Clear();
            Scatter.Trees(world, (((key >> 12) & 0xFF) - 128) * CellSize, ((key >> 20) - 128) * CellSize, CellSize, trees, true);
            int i = (key & 0xFFF) % PerSlot;
            if (i >= trees.Count) return false;
            tree = trees[i];
            return true;
        }

        // ---- the land ----

        /// <summary>Is there water in this cell or at its edge?</summary>
        private bool Wet(float x0, float z0)
        {
            const float step = 5f;
            for (float z = z0 - 2f; z <= z0 + CellSize + 2f; z += step)
            for (float x = x0 - 2f; x <= x0 + CellSize + 2f; x += step)
                if (world.Underwater(x, z))
                    return true;
            return false;
        }

        private bool WaterWithin(float x, float z, float far)
        {
            const float slant = .7071f;
            for (int i = 0; i < 2; i++)
            {
                float r = i == 0 ? far * .5f : far, s = r * slant;
                if (world.Underwater(x + r, z) || world.Underwater(x - r, z) || world.Underwater(x, z + r) || world.Underwater(x, z - r)) return true;
                if (world.Underwater(x + s, z + s) || world.Underwater(x - s, z + s) || world.Underwater(x + s, z - s) || world.Underwater(x - s, z - s)) return true;
            }
            return false;
        }

        /// <summary>1 inside a place of this type, fading to 0 this far outside it.</summary>
        private float In(PlaceType type, float x, float z, float margin)
        {
            float most = 0f;
            foreach (MapPlace place in near)
            {
                if (place.Type != type) continue;
                float dx = x - place.X, dz = z - place.Z, far = (float)Math.Sqrt(dx * dx + dz * dz);
                most = Math.Max(most, far <= place.Radius ? 1f : 1f - (far - place.Radius) / margin);
            }
            return most;
        }

        /// <summary>In the way of a house, a cave's mouth or old walls: nothing lies there.</summary>
        private static bool Kept(in MapPlace place, float x, float z)
        {
            float keep;
            switch (place.Type)
            {
                case PlaceType.Cabin:
                    keep = Math.Max(9.5f, place.Radius);
                    break;
                case PlaceType.Cave:
                case PlaceType.BearDen:
                case PlaceType.FoxDen:
                case PlaceType.RadioTower:
                case PlaceType.Lighthouse:
                    keep = place.Radius * .8f;
                    break;
                case PlaceType.Ruin:
                    keep = place.Radius * .55f;
                    break;
                case PlaceType.Camp:
                    keep = 2.5f;
                    break;
                default:
                    return false;
            }
            float dx = x - place.X, dz = z - place.Z;
            return dx * dx + dz * dz < keep * keep;
        }

        /// <summary>Dry ground with room on it, no wall of rock and no boulder.</summary>
        private bool Lies(float x, float z, float above, List<MapPlace> places, out float y)
        {
            y = 0f;
            if (x * x + z * z > world.WalkRadius * world.WalkRadius) return false;
            foreach (MapPlace place in places)
                if (Kept(place, x, z))
                    return false;
            if (!Scatter.Clear(world, x, z, .4f) || world.OnWall(x, z)) return false;
            y = world.Height(x, z);
            return y > WorldData.WaterLevel + above && !stones.Covers(x, z, .15f);
        }

        // ---- rolling ----

        /// <summary>A row of numbers for one thing, which no other thing disturbs.</summary>
        private struct Roll
        {
            private ulong state;

            public Roll(int seed, int cx, int cz, int number, int turn)
            {
                uint hash = Hash.Seeded(seed).Add("grows").Add(cx).Add(cz).Add(number).Add(turn).Value;
                state = hash * 0x9E3779B97F4A7C15UL;
            }

            public float Next()
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return (uint)((z ^ (z >> 31)) >> 40) / 16777216f;
            }

            public float Range(float a, float b) => a + (b - a) * Next();
        }

        private static int Number(Slot slot, int i) => (int)slot * PerSlot + i;

        /// <summary>Put it down here, if nothing else lies there already.</summary>
        private static bool Put(List<Grown> into, Grown one, float apart = .4f)
        {
            foreach (Grown other in into)
            {
                float dx = other.X - one.X, dz = other.Z - one.Z;
                if (dx * dx + dz * dz < apart * apart) return false;
            }
            into.Add(one);
            return true;
        }

        /// <summary>A little inside its cell, so that the thing and its cell never part.</summary>
        private static float Inside(float v, int cell) => Math.Max(cell * CellSize + .02f, Math.Min((cell + 1) * CellSize - .02f, v));
    }
}
