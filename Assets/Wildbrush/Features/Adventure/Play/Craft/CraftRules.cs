using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    // The rules of fire, making and growing: numbers only, no scene, so they can be tested without Unity.

    /// <summary>One campfire: how many game hours of wood are left, below zero while the embers die.</summary>
    public sealed class Fire
    {
        public const float HoursPerWood = 4f, Most = 12f, EmberHours = 1.5f, Low = .75f;
        public float Fuel = -EmberHours;

        public bool Burning => Fuel > 0f;
        public bool Embers => !Burning && Fuel > -EmberHours;
        /// <summary>Room for one more piece of wood without wasting most of it.</summary>
        public bool Takes => Fuel <= Most - HoursPerWood * .5f;

        public void Burn(float hours) => Fuel = Math.Max(-EmberHours, Fuel - Math.Max(0f, hours));
        /// <summary>Lighting and adding wood are the same to the fire.</summary>
        public void Feed() => Fuel = Math.Min(Most, Math.Max(0f, Fuel) + HoursPerWood);

        /// <summary>How brightly it glows, 0 to 1.</summary>
        public float Glow => Burning ? Math.Min(1f, .5f + .5f * Fuel / HoursPerWood) : .3f * Math.Max(0f, 1f + Fuel / EmberHours);

        public static readonly Need[] Kindling = { new Need("stick", 3) };

        /// <summary>One wood, or else two sticks; null when there is neither.</summary>
        public static Need[] Fuelling(AdventureState state, Player player) =>
            state.Have(player, "wood") >= 1 ? new[] { new Need("wood", 1) } :
            state.Have(player, "stick") >= 2 ? new[] { new Need("stick", 2) } : null;
    }

    /// <summary>One thing being made at one kind of place.</summary>
    public sealed class Job
    {
        public string Recipe = "";
        /// <summary>Seconds still to wait.</summary>
        public float Left;
        /// <summary>Made, but not yet taken because the bag was full.</summary>
        public int Waiting;
        public float X, Y, Z;

        public bool Ready => Left <= 0f;

        /// <summary>Warm hands make it faster: <paramref name="hands"/> is the share of <see cref="Kindness"/>.</summary>
        public static float Takes(Recipe recipe, float hands) => recipe.Seconds / (1f + Math.Max(0f, hands));
    }

    /// <summary>One bed with one sowing.</summary>
    public sealed class Bed
    {
        public const float DaysWatered = 3f, DaysDry = 5f;
        /// <summary>The seed's id, or null for bare soil.</summary>
        public string Seed;
        /// <summary>0 just sown to 1 ripe.</summary>
        public float Grown;
        /// <summary>The day it was last watered; the soil is wet until that night is over.</summary>
        public int WateredDay;

        public bool Empty => Seed == null;
        public bool Ripe => Seed != null && Grown >= 1f;
        /// <summary>1 sprout, 2 half grown, 3 ripe.</summary>
        public int Stage => Grown >= 1f ? 3 : Grown >= .4f ? 2 : 1;

        /// <summary>Once a day.</summary>
        public bool Thirsty(int day) => !Empty && !Ripe && WateredDay != day;

        public void Sow(string seed)
        {
            Seed = seed;
            Grown = 0f;
            WateredDay = 0;
        }

        public bool Water(int day)
        {
            if (!Thirsty(day)) return false;
            WateredDay = day;
            return true;
        }

        /// <summary>The night after <paramref name="day"/>: it grows, more when watered that day. Nothing ever dies.</summary>
        public void Night(int day, bool warm)
        {
            if (Empty) return;
            Grown += (WateredDay == day ? 1f / DaysWatered : 1f / DaysDry) * (warm ? 2f : 1f);
            if (Grown > .9999f) Grown = 1f;
        }

        /// <summary>What a ripe bed gives, 3 to 4 crops and often a seed; empties the bed. Two rolls in 0..1.</summary>
        public List<Need> Harvest(double many, double seed)
        {
            var got = new List<Need>();
            if (!Ripe) return got;
            int count = many < .5 ? 3 : 4;
            string crop = Garden.Crop(Seed);
            if (Seed == "seed_herb")
            {
                got.Add(new Need(crop, count - 1));
                got.Add(new Need("herb_yarrow", 1));
            }
            else got.Add(new Need(crop, count));
            if (seed < .6) got.Add(new Need(Seed, 1));
            Seed = null;
            Grown = 0f;
            return got;
        }
    }

    /// <summary>What grows from what.</summary>
    public static class Garden
    {
        public static readonly string[] Seeds = { "seed_carrot", "seed_potato", "seed_tomato", "seed_herb" };
        /// <summary>The two small beds beside the cabin take only these.</summary>
        public static readonly string[] Outside = { "seed_carrot", "seed_herb" };

        public static string Crop(string seed) => seed == "seed_herb" ? "herb_mint" : seed.Substring(5);
        public static string Model(string seed, int stage) => "Crop" + Items.Camel(seed.Substring(5)) + stage;

        /// <summary>Once in a game: a first handful for the small beds, put by in the chest.</summary>
        public static void Starter(AdventureState state)
        {
            if (state.Number("craft_seeds") > 0) return;
            state.Numbers["craft_seeds"] = 1;
            foreach (string seed in Outside) state.Store.Add(seed, 2);
        }
    }

    /// <summary>All this part keeps in the save.</summary>
    public sealed class CraftData
    {
        private const byte Version = 1;
        /// <summary>The game's hour when time was last counted; below 0 before the first time.</summary>
        public float Hour = -1f;
        /// <summary>The adventure's day the beds have grown up to; 0 before the first time.</summary>
        public int Day;
        /// <summary>By <see cref="FireName"/>.</summary>
        public readonly Dictionary<string, Fire> Fires = new Dictionary<string, Fire>(StringComparer.Ordinal);
        public readonly Dictionary<Station, Job> Jobs = new Dictionary<Station, Job>();
        /// <summary>By the bed's name.</summary>
        public readonly Dictionary<string, Bed> Beds = new Dictionary<string, Bed>(StringComparer.Ordinal);

        public static string FireName(float x, float z) => (int)Math.Round(x) + "," + (int)Math.Round(z);

        public Fire FireAt(string name)
        {
            if (!Fires.TryGetValue(name, out Fire fire)) Fires[name] = fire = new Fire();
            return fire;
        }

        public Bed BedAt(string name)
        {
            if (!Beds.TryGetValue(name, out Bed bed)) Beds[name] = bed = new Bed();
            return bed;
        }

        /// <summary>
        /// The game hours gone by since the last look. The day is a circle: sleeping goes round past midnight.
        /// A clock set a little back counts as nothing.
        /// </summary>
        public float Pass(float hour)
        {
            float passed = Hour < 0f ? 0f : ((hour - Hour) % 24f + 24f) % 24f;
            Hour = hour;
            return passed > 23.75f ? 0f : passed;
        }

        public void Burn(float hours)
        {
            foreach (Fire fire in Fires.Values) fire.Burn(hours);
        }

        /// <summary>Let the beds have every night up to this day.</summary>
        public void Nights(int day, bool warm)
        {
            if (Day <= 0) Day = day;
            for (; Day < day; Day++)
                foreach (Bed bed in Beds.Values)
                    bed.Night(Day, warm);
        }

        /// <summary>
        /// Time that passed with nobody there, up to this hour of this day: the fires burn down, and the beds have
        /// their nights as if somebody had watered them each day.
        /// </summary>
        public void Away(float hour, float hours, int dawns, int day, bool warm)
        {
            Burn(hours);
            // Counted here: the next look must not count it again.
            Hour = hour;
            if (Day <= 0) Day = day - dawns;
            for (; Day < day; Day++)
                foreach (Bed bed in Beds.Values)
                {
                    bed.WateredDay = Day;
                    bed.Night(Day, warm);
                }
        }

        public void Write(BinaryWriter to)
        {
            to.Write(Version);
            to.Write(Hour);
            to.Write(Day);
            to.Write(Fires.Count);
            foreach (KeyValuePair<string, Fire> pair in Fires)
            {
                to.Write(pair.Key);
                to.Write(pair.Value.Fuel);
            }
            to.Write(Jobs.Count);
            foreach (KeyValuePair<Station, Job> pair in Jobs)
            {
                to.Write((byte)pair.Key);
                to.Write(pair.Value.Recipe);
                to.Write(pair.Value.Left);
                to.Write(pair.Value.Waiting);
                to.Write(pair.Value.X);
                to.Write(pair.Value.Y);
                to.Write(pair.Value.Z);
            }
            to.Write(Beds.Count);
            foreach (KeyValuePair<string, Bed> pair in Beds)
            {
                to.Write(pair.Key);
                to.Write(pair.Value.Seed ?? "");
                to.Write(pair.Value.Grown);
                to.Write(pair.Value.WateredDay);
            }
        }

        public void Read(BinaryReader from)
        {
            if (from.ReadByte() != Version) throw new InvalidDataException("Fire and garden of another version");
            Fires.Clear();
            Jobs.Clear();
            Beds.Clear();
            Hour = from.ReadSingle();
            Day = from.ReadInt32();
            for (int i = from.ReadInt32(); i > 0; i--) Fires[from.ReadString()] = new Fire { Fuel = from.ReadSingle() };
            for (int i = from.ReadInt32(); i > 0; i--)
            {
                var station = (Station)from.ReadByte();
                Jobs[station] = new Job
                {
                    Recipe = from.ReadString(), Left = from.ReadSingle(), Waiting = from.ReadInt32(),
                    X = from.ReadSingle(), Y = from.ReadSingle(), Z = from.ReadSingle()
                };
            }
            for (int i = from.ReadInt32(); i > 0; i--)
            {
                string name = from.ReadString(), seed = from.ReadString();
                Beds[name] = new Bed
                {
                    Seed = seed.Length == 0 ? null : seed, Grown = from.ReadSingle(), WateredDay = from.ReadInt32()
                };
            }
        }
    }
}
