using System;
using System.Collections.Generic;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    public sealed partial class Growth
    {
        /// <summary>A tree this tall is old: a stick always lies under it.</summary>
        private const float OldTree = 18f, GrownTree = 12f;
        private const float HalfFallen = 6.8f, HalfLog = 2.2f;

        /// <summary>What lies or stands free on the ground, tried this often in every cell.</summary>
        private sealed class Wild
        {
            public Slot Slot;
            public int Tries;
            /// <summary>Only where there is water.</summary>
            public bool Water;
            public float Above = .15f, Small = .85f, Large = 1.15f;
        }

        private static readonly Wild[] OnGround =
        {
            new Wild { Slot = Slot.RedBerry, Tries = 3 },
            new Wild { Slot = Slot.BlueBerry, Tries = 3 },
            new Wild { Slot = Slot.Clay, Tries = 2, Above = .03f, Small = .9f, Large = 1.25f },
            new Wild { Slot = Slot.Reed, Tries = 14, Water = true, Above = -.5f, Small = .85f, Large = 1.2f },
            new Wild { Slot = Slot.Mint, Tries = 3, Water = true, Above = .06f },
            new Wild { Slot = Slot.Yarrow, Tries = 2 },
            new Wild { Slot = Slot.BlueFlower, Tries = 2 },
            new Wild { Slot = Slot.WhiteFlower, Tries = 3 },
            new Wild { Slot = Slot.Stone, Tries = 6, Above = .02f, Small = 1.2f, Large = 1.8f }
        };

        private static readonly Wild[] AfterRain =
        {
            new Wild { Slot = Slot.Morel, Tries = 5 },
            new Wild { Slot = Slot.Ink, Tries = 3 }
        };

        /// <summary>What lies round the cabin on every map. Their order is saved: add at the end only.</summary>
        private static readonly Slot[] HomeThings =
        {
            Slot.Stick, Slot.Stick, Slot.Stick, Slot.Stick, Slot.Stick, Slot.Stick, Slot.Stick,
            Slot.Stone, Slot.Stone, Slot.Stone, Slot.Stone, Slot.Stone, Slot.Stone, Slot.Stone, Slot.Stone,
            Slot.RedBerry, Slot.RedBerry, Slot.RedBerry,
            Slot.Chanterelle, Slot.Bolete,
            Slot.Clay, Slot.Clay, Slot.Clay, Slot.Reed, Slot.Reed, Slot.Reed,
            Slot.DeadWood, Slot.DeadWood, Slot.DeadWood
        };

        /// <summary>What a slot gives and how it looks.</summary>
        private static Grown Make(Slot slot, ref Roll roll)
        {
            Grown One(string item, string model, int count) => new Grown { Item = item, Model = model, Count = count, Times = 1, Scale = 1f };
            switch (slot)
            {
                case Slot.Stick:
                {
                    Grown stick = One("stick", "BranchesFallen", 2);
                    stick.Scale = roll.Range(.5f, .7f);
                    return stick;
                }
                case Slot.Stone: return One("stone", "ItemStone", 1);
                case Slot.RedBerry: return One("berry_red", "BushBerry", 3);
                case Slot.BlueBerry: return One("berry_blue", "BushBlueberry", 3);
                case Slot.Mint: return One("herb_mint", "HerbMint", 2);
                case Slot.Yarrow: return One("herb_yarrow", "HerbYarrow", 1);
                case Slot.BlueFlower: return One("flower_blue", "FlowerBlue", 1);
                case Slot.WhiteFlower: return One("flower_white", "FlowerWhite", 1);
                case Slot.Reed: return One("reed", "Reeds", 2);
                case Slot.TreeMoss:
                case Slot.Moss: return One("moss", "MossPatch", 1);
                case Slot.Clay: return One("clay", "ClayBank", 4);
                case Slot.Resin: return One("resin", "ItemResin", 1);
                case Slot.Feather: return One("feather", "FeatherLying", 1);
                case Slot.Bolete: return One("mush_bolete", "MushroomBolete", roll.Next() < .3f ? 2 : 1);
                case Slot.Chanterelle: return One("mush_chanterelle", "MushroomChanterelle", roll.Next() < .5f ? 3 : 2);
                case Slot.Fly: return One("mush_fly", "MushroomFly", 1);
                case Slot.Morel: return One("mush_morel", "MushroomMorel", roll.Next() < .4f ? 2 : 1);
                case Slot.Ink: return One("mush_ink", "MushroomInk", 2);
                case Slot.Boulder:
                {
                    Grown boulder = One("stone", roll.Next() < .5f ? "BoulderA" : "BoulderC", 3);
                    boulder.Scale = roll.Range(.45f, .75f);
                    boulder.By = GrownBy.Pick;
                    boulder.Times = 4;
                    return boulder;
                }
                default:
                {
                    float which = roll.Next();
                    Grown wood = One("wood", which < .45f ? "LogLying" : which < .8f ? "PineFallen" : "PineBroken", 3);
                    wood.By = GrownBy.Axe;
                    wood.Times = wood.Model == "LogLying" ? 1 : 4;
                    return wood;
                }
            }
        }

        // ---- the free ground ----

        private void Points(Wild wild, int cx, int cz, int turn, List<Grown> into)
        {
            for (int i = 0; i < wild.Tries; i++)
            {
                int number = Number(wild.Slot, i);
                var roll = new Roll(world.Seed, cx, cz, number, turn);
                float x = (cx + roll.Next()) * CellSize, z = (cz + roll.Next()) * CellSize, luck = roll.Next();
                x = Inside(x, cx);
                z = Inside(z, cz);
                float chance = Chance(wild.Slot, x, z);
                if (luck >= chance || !Lies(x, z, wild.Above, near, out float y) || !Suits(wild.Slot, x, z, y)) continue;
                Grown one = Make(wild.Slot, ref roll);
                one.X = x;
                one.Y = y;
                one.Z = z;
                one.Number = number;
                one.Yaw = wild.Slot == Slot.Clay ? ToWater(x, z) : roll.Next() * 360f;
                one.Scale *= roll.Range(wild.Small, wild.Large);
                Put(into, one, wild.Slot == Slot.RedBerry || wild.Slot == Slot.BlueBerry ? 1.3f : .4f);
            }
        }

        /// <summary>How likely here, before the ground is asked, which costs more.</summary>
        private float Chance(Slot slot, float x, float z)
        {
            switch (slot)
            {
                case Slot.RedBerry:
                    return Math.Max(Patch(x, z, true), Edge(x, z) * .16f);
                case Slot.BlueBerry:
                    return Math.Max(Patch(x, z, false), world.Cover(x, z) > .2f ? .05f : Edge(x, z) * .04f);
                case Slot.Clay:
                    return Math.Max(.3f, In(PlaceType.Quarry, x, z, 4f) * .5f);
                case Slot.Reed:
                    return .75f;
                case Slot.Mint:
                    return .4f;
                case Slot.Yarrow:
                    return Math.Max(In(PlaceType.Clearing, x, z, 5f) * .5f, Open(x, z) * .05f);
                case Slot.BlueFlower:
                    return Math.Max(In(PlaceType.Clearing, x, z, 7f) * .3f, Edge(x, z) * .07f);
                case Slot.WhiteFlower:
                    return Math.Max(In(PlaceType.Clearing, x, z, 5f) * .5f, Open(x, z) * .06f);
                case Slot.Stone:
                    // A quarry is worth the walk.
                    return Math.Max(.25f, In(PlaceType.Quarry, x, z, 4f) * .9f);
                case Slot.Morel:
                    return In(PlaceType.Ruin, x, z, 7f) * .4f;
                case Slot.Ink:
                    return Math.Max(In(PlaceType.Camp, x, z, 6f) * .3f, Trodden(x, z) ? .45f : 0f);
                default:
                    return 0f;
            }
        }

        /// <summary>What only the water near by can say.</summary>
        private bool Suits(Slot slot, float x, float z, float y)
        {
            float over = y - WorldData.WaterLevel;
            switch (slot)
            {
                case Slot.Mint:
                    return over < 1.1f && WaterWithin(x, z, 3.2f);
                case Slot.Reed:
                    return over < .06f;
                case Slot.Clay:
                    return In(PlaceType.Quarry, x, z, 4f) > 0f || (over < .8f && WaterWithin(x, z, 2.4f));
                case Slot.Stone:
                    // Everywhere at a shore and in a quarry, seldom elsewhere.
                    return In(PlaceType.Quarry, x, z, 4f) > 0f || (over < .9f && WaterWithin(x, z, 4f)) || Noise.Value(x * 7.3f, z * 7.3f) < .12f;
                default:
                    return true;
            }
        }

        /// <summary>Berry patches: each mostly of one sort.</summary>
        private float Patch(float x, float z, bool red)
        {
            float most = 0f;
            foreach (MapPlace place in near)
            {
                if (place.Type != PlaceType.BerryPatch) continue;
                float dx = x - place.X, dz = z - place.Z, far = (float)Math.Sqrt(dx * dx + dz * dz);
                bool own = (((int)Math.Floor(place.X) + (int)Math.Floor(place.Z)) & 1) == 0 == red;
                most = Math.Max(most, (far <= place.Radius ? 1f : 1f - (far - place.Radius) / 5f) * (own ? .8f : .2f));
            }
            return most;
        }

        /// <summary>The sunny edge of the woods.</summary>
        private float Edge(float x, float z)
        {
            float cover = world.Cover(x, z);
            return cover > .04f && cover < .5f ? 1f : 0f;
        }

        private float Open(float x, float z) => world.Cover(x, z) < .06f ? 1f : 0f;

        /// <summary>At a path: bare painted ground, well away from the water.</summary>
        private bool Trodden(float x, float z)
        {
            for (int i = 0; i < 4; i++)
            {
                byte cell = world.GroundCell(x + (i == 0 ? 1.5f : i == 1 ? -1.5f : 0f), z + (i == 2 ? 1.5f : i == 3 ? -1.5f : 0f));
                if (GroundPaint.Kind(cell) == GroundKind.Sand && GroundPaint.Strength(cell) > 12) return !WaterWithin(x, z, 5f);
            }
            return false;
        }

        private float ToWater(float x, float z)
        {
            float low = float.MaxValue, best = 0f;
            for (int i = 0; i < 16; i++)
            {
                double a = i * Math.PI / 8;
                float h = world.Height(x + (float)Math.Sin(a) * 2f, z + (float)Math.Cos(a) * 2f);
                if (h >= low) continue;
                low = h;
                best = i * 22.5f;
            }
            return best;
        }

        // ---- under trees and at rocks ----

        private void UnderTree(in Plant tree, int i, int cx, int cz, List<Grown> into)
        {
            Beside(Slot.Stick, tree, i, cx, cz, 0, tree.Height >= OldTree ? 1f : tree.Height >= GrownTree ? .08f : 0f, .9f, 2.2f, into);
            Beside(Slot.Feather, tree, i, cx, cz, 0, tree.Height >= GrownTree ? .018f : 0f, .6f, 1.8f, into);
            Beside(Slot.TreeMoss, tree, i, cx, cz, 0, tree.Height >= OldTree ? .06f : 0f, .5f, 1f, into);
            // Amber on the bark of a hurt pine, at the height of the hands.
            if (tree.Look >= Planting.PineLooks || tree.Height < GrownTree) return;
            int number = Number(Slot.Resin, i);
            var roll = new Roll(world.Seed, cx, cz, number, 0);
            if (roll.Next() >= .04f) return;
            double turn = roll.Next() * Math.PI * 2;
            float girth = .06f + tree.Height * .017f;
            Grown resin = Make(Slot.Resin, ref roll);
            resin.X = Inside(tree.X + (float)Math.Sin(turn) * girth, cx);
            resin.Z = Inside(tree.Z + (float)Math.Cos(turn) * girth, cz);
            resin.Y = world.Height(tree.X, tree.Z) + roll.Range(1f, 1.35f);
            resin.Yaw = (float)(turn * 180 / Math.PI);
            resin.Scale = roll.Range(1.1f, 1.5f);
            resin.Number = number;
            Put(into, resin, .2f);
        }

        /// <summary>Each kind has its own taste: chanterelles under birches, penny buns by pines, fly agarics by both.</summary>
        private void Mushrooms(in Plant tree, int i, int cx, int cz, int rain, List<Grown> into)
        {
            bool birch = tree.Look >= Planting.PineLooks, old = tree.Height >= OldTree;
            float wood = In(PlaceType.MushroomWood, tree.X, tree.Z, 8f);
            if (birch) Beside(Slot.Chanterelle, tree, i, cx, cz, rain, (old ? .2f : .1f) + wood * .4f, .5f, 1.9f, into);
            else
            {
                Beside(Slot.Bolete, tree, i, cx, cz, rain, (old ? .04f : .008f) + wood * .25f, .6f, 2f, into);
                // Where no birch stands a few chanterelles make do with pines.
                Beside(Slot.Chanterelle, tree, i, cx, cz, rain, .006f + wood * .1f, .5f, 1.9f, into);
            }
            Beside(Slot.Fly, tree, i, cx, cz, rain, (birch ? .05f : .015f) + wood * .1f, .6f, 2f, into);
        }

        private void Beside(Slot slot, in Plant tree, int i, int cx, int cz, int turn, float chance, float from, float to, List<Grown> into)
        {
            if (chance <= 0f) return;
            int number = Number(slot, i);
            var roll = new Roll(world.Seed, cx, cz, number, turn);
            if (roll.Next() >= chance) return;
            double way = roll.Next() * Math.PI * 2;
            float far = roll.Range(from, to);
            float x = Inside(tree.X + (float)Math.Sin(way) * far, cx), z = Inside(tree.Z + (float)Math.Cos(way) * far, cz);
            if (!Lies(x, z, .12f, near, out float y)) return;
            Grown one = Make(slot, ref roll);
            one.X = x;
            one.Y = y;
            one.Z = z;
            one.Yaw = roll.Next() * 360f;
            one.Scale *= roll.Range(.85f, 1.25f);
            one.Number = number;
            Put(into, one);
        }

        /// <summary>Moss at the foot of rocks in the shade.</summary>
        private void ByRocks(int cx, int cz, List<Grown> into)
        {
            for (int i = 0; i < rocks.Count && i < PerSlot; i++)
            {
                Rock rock = rocks[i];
                int number = Number(Slot.Moss, i);
                var roll = new Roll(world.Seed, cx, cz, number, 0);
                if (rock.Sx < .5f || roll.Next() >= (world.Cover(rock.X, rock.Z) > .15f ? .7f : .15f)) continue;
                double way = roll.Next() * Math.PI * 2;
                float x = Inside(rock.X + (float)Math.Sin(way) * rock.Sx * .62f, cx), z = Inside(rock.Z + (float)Math.Cos(way) * rock.Sx * .62f, cz);
                if (!Lies(x, z, .1f, near, out float y)) continue;
                Grown moss = Make(Slot.Moss, ref roll);
                moss.X = x;
                moss.Y = y;
                moss.Z = z;
                moss.Yaw = roll.Next() * 360f;
                moss.Scale = roll.Range(.8f, 1.2f);
                moss.Number = number;
                Put(into, moss);
            }
        }

        // ---- dead wood and boulders ----

        /// <summary>At most one dead tree or log and one boulder in a cell.</summary>
        private void Wood(int cx, int cz, List<Grown> into)
        {
            Large(Slot.DeadWood, cx, cz, into);
            Large(Slot.Boulder, cx, cz, into);
        }

        private void Large(Slot slot, int cx, int cz, List<Grown> into)
        {
            int number = Number(slot, 0);
            var roll = new Roll(world.Seed, cx, cz, number, 0);
            float luck = roll.Next(), x = (cx + roll.Range(.2f, .8f)) * CellSize, z = (cz + roll.Range(.2f, .8f)) * CellSize;
            float chance = slot == Slot.Boulder
                ? Math.Max(In(PlaceType.Quarry, x, z, 3f) * .6f, world.Stony(x, z) ? .3f : .008f)
                : world.Cover(x, z) > .3f ? .2f : .012f;
            if (luck >= chance) return;
            foreach (MapPlace place in near)
                // A quarry is where boulders are; everywhere else a place keeps its ground free.
                if (place.Type != PlaceType.Lake && place.Type != PlaceType.BerryPatch && place.Type != PlaceType.MushroomWood && place.Type != PlaceType.Quarry
                    && Sq(place.X - x) + Sq(place.Z - z) < Sq(place.Radius + 3f)) return;
            Grown one = Make(slot, ref roll);
            if (!Room(ref one, x, z, ref roll)) return;
            one.Number = number;
            Put(into, one, slot == Slot.Boulder ? 5f : 1f);
        }

        private static float Sq(float v) => v * v;

        /// <summary>Turn it to where no tree stands in it, on ground that is not steep.</summary>
        private bool Room(ref Grown one, float x, float z, ref Roll roll)
        {
            if (!Lies(x, z, .3f, near, out float y)) return false;
            float half = one.Model == "PineFallen" ? HalfFallen : one.Model == "LogLying" ? HalfLog : 0f;
            float thick = one.By == GrownBy.Pick ? 3.2f : .9f, turn = roll.Next() * 360f, best = -1f;
            for (int i = 0; i < 6; i++)
            {
                float yaw = turn + i * 30f, free = float.MaxValue;
                Along(yaw, out float ax, out float az);
                foreach (Plant tree in trees)
                {
                    float dx = tree.X - x, dz = tree.Z - z, t = Math.Max(-half, Math.Min(half, dx * ax + dz * az));
                    free = Math.Min(free, Sq(dx - ax * t) + Sq(dz - az * t));
                }
                if (free > best)
                {
                    best = free;
                    one.Yaw = yaw % 360f;
                }
                if (half <= 0f) break;
            }
            if (best < thick * thick) return false;
            Along(one.Yaw, out float wx, out float wz);
            float a = world.Height(x - wx * half, z - wz * half), b = world.Height(x + wx * half, z + wz * half);
            if (Math.Abs(a - b) > half * .7f || Math.Min(a, b) < WorldData.WaterLevel + .1f || Math.Abs((a + b) / 2f - y) > .7f) return false;
            one.X = x;
            one.Y = half > 0f ? (a + b) / 2f : y;
            one.Z = z;
            return true;
        }

        /// <summary>The way a lying trunk runs: its model lies along x.</summary>
        internal static void Along(float yaw, out float x, out float z)
        {
            double turn = yaw * Math.PI / 180;
            x = (float)Math.Cos(turn);
            z = -(float)Math.Sin(turn);
        }

        // ---- round the cabin ----

        /// <summary>The same few things on every map, so that nobody's first evening is a search.</summary>
        private void Homes(int rain)
        {
            homesOf = rain;
            homes.Clear();
            if (!Spots.First(world, PlaceType.Cabin, out MapPlace cabin)) return;
            var close = new List<MapPlace>();
            foreach (MapPlace place in world.Spots)
                if (Sq(place.X - cabin.X) + Sq(place.Z - cabin.Z) < Sq(place.Radius + HomeReach)) close.Add(place);
            var all = new List<Grown>();
            near.Clear();
            near.AddRange(close);
            for (int i = 0; i < HomeThings.Length; i++)
            {
                Slot slot = HomeThings[i];
                bool mushroom = slot == Slot.Chanterelle || slot == Slot.Bolete, large = slot == Slot.DeadWood;
                int number = Number(Slot.Home, i);
                var roll = new Roll(world.Seed, 0, 0, number, mushroom ? rain : 0);
                Grown one = Make(slot, ref roll);
                // The last of the dead wood is a whole tree, the others are logs one can clear at once.
                if (large) SetWood(ref one, i == HomeThings.Length - 1);
                if (slot == Slot.Stone) one.Count = 2;
                float inner = Math.Max(9.5f, cabin.Radius) + (large ? 5f : 1.5f);
                // Clay and reeds look for the water a good while before they take any other ground.
                bool water = slot == Slot.Clay || slot == Slot.Reed;
                const int tries = 900, forWater = 700;
                for (int t = 0; t < tries; t++)
                {
                    // Further out the longer it takes, never beyond what "home" means.
                    float far = inner + (HomeReach - 6f - inner) * Math.Min(1f, (float)Math.Sqrt(roll.Next()) * (.3f + t / (water ? 400f : 200f)));
                    double way = roll.Next() * Math.PI * 2;
                    float x = cabin.X + (float)Math.Sin(way) * far, z = cabin.Z + (float)Math.Cos(way) * far;
                    int cx = CellOf(x), cz = CellOf(z);
                    x = Inside(x, cx);
                    z = Inside(z, cz);
                    trees.Clear();
                    if (large)
                    {
                        Scatter.Trees(world, x - 8f, z - 8f, 16f, trees, true);
                        if (!Room(ref one, x, z, ref roll)) continue;
                    }
                    else
                    {
                        bool ashore = water && t < forWater;
                        if (!Lies(x, z, !ashore ? .15f : slot == Slot.Reed ? -.5f : .03f, close, out float y) || (ashore && !Suits(slot, x, z, y))) continue;
                        one.X = x;
                        one.Y = y;
                        one.Z = z;
                        one.Yaw = slot == Slot.Clay ? ToWater(x, z) : roll.Next() * 360f;
                    }
                    one.Number = number;
                    if (!Put(all, one, large ? 8f : 2.2f)) continue;
                    int key = Key(cx, cz, 0);
                    if (!homes.TryGetValue(key, out List<Grown> cell)) homes[key] = cell = new List<Grown>();
                    cell.Add(one);
                    break;
                }
            }
        }

        private static void SetWood(ref Grown wood, bool tree)
        {
            wood.Model = tree ? "PineFallen" : "LogLying";
            wood.Times = tree ? 4 : 1;
        }
    }
}
