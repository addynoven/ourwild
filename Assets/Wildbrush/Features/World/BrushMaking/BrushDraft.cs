using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>The things a player can put into a brush.</summary>
    public enum Subject
    {
        Pines,
        Birches,
        BareTrees,
        Bushes,
        Ferns,
        Flowers,
        TallGrass,
        Stones,
        Boulders
    }

    /// <summary>One of up to four things that grow, with its share and colour.</summary>
    public struct Pick
    {
        public Subject Subject;
        /// <summary>0 a little, 1 some, 2 lots.</summary>
        public int Share;
        public BrushTint Tint;

        public Pick(Subject subject, int share = 1, BrushTint tint = BrushTint.None)
        {
            Subject = subject;
            Share = share;
            Tint = tint;
        }
    }

    /// <summary>
    /// What the brush maker's sliders say. It only ever becomes an ordinary <see cref="BrushRecipe"/>, and
    /// is read back from one, so there is no second kind of brush file.
    /// </summary>
    public sealed class BrushDraft
    {
        public const int MostPicks = 4, Steps = 5, Middle = 2;

        public readonly List<Pick> Picks = new List<Pick>();
        /// <summary>0 to 4 each.</summary>
        public int Close = Middle, Tall = Middle, Wild = Middle;
        public GroundLook Ground = GroundLook.Meadow;
        public Draws Animals;
        public int Sound;
        public string Name = "", After = "", Maker = "";

        public static readonly string[] CloseWords = { "far apart", "open", "easy", "close", "crowded" };
        public static readonly string[] TallWords = { "tiny", "low", "as usual", "tall", "towering" };
        public static readonly string[] WildWords = { "tidy", "calm", "natural", "loose", "wild" };
        public static readonly string[] ShareWords = { "a little", "some", "lots" };

        public static readonly (string Name, NoteVoice Voice, int Step, float Volume)[] Sounds =
        {
            ("soft chime", NoteVoice.Chime, 11, .17f),
            ("high chime", NoteVoice.Chime, 15, .12f),
            ("piano", NoteVoice.Piano, 8, .22f),
            ("far bell", NoteVoice.Bell, 8, .2f),
            ("water drop", NoteVoice.Plop, 10, .3f),
            ("low pebble", NoteVoice.Plop, 5, .32f)
        };

        private static readonly float[] Apart = { 1.8f, 1.35f, 1f, .85f, .7f }, Height = { .6f, .8f, 1f, 1.3f, 1.6f },
            Clump = { 0f, .2f, .4f, .65f, .9f }, Spread = { .08f, .18f, .3f, .45f, .6f }, Share = { .45f, 1f, 1.7f };

        private sealed class Sort
        {
            public GrowKind Kind;
            public float Density, Spacing, Size;
            public int[] Looks;
        }

        private static readonly Sort[] Sorts =
        {
            new Sort { Kind = GrowKind.Pine, Density = .55f, Spacing = 3.3f, Size = 13f, Looks = new[] { 0, 1, 2, 4, 6, 8 } },
            new Sort { Kind = GrowKind.Pine, Density = .55f, Spacing = 3.6f, Size = 8f, Looks = new[] { 10, 11 } },
            new Sort { Kind = GrowKind.Pine, Density = .35f, Spacing = 4.4f, Size = 8f, Looks = new[] { 3, 9 } },
            new Sort { Kind = GrowKind.Bush, Density = .3f, Spacing = 2.6f, Size = 2f, Looks = new[] { 0, 1, 2 } },
            new Sort { Kind = GrowKind.Fern, Density = .35f, Spacing = 1.7f, Size = .8f, Looks = new[] { 0, 1 } },
            new Sort { Kind = GrowKind.Flower, Density = .3f, Spacing = 1.15f, Size = .65f, Looks = new[] { 0 } },
            new Sort { Kind = GrowKind.Grass, Density = .4f, Size = .4f },
            new Sort { Kind = GrowKind.Rock, Density = .35f, Spacing = 2f, Size = .7f, Looks = new[] { 0 } },
            new Sort { Kind = GrowKind.Rock, Density = .35f, Spacing = 5.6f, Size = 1.9f, Looks = new[] { 0 } }
        };

        public static bool IsTree(Subject s) => Sorts[(int)s].Kind == GrowKind.Pine;
        public static bool Colours(Subject s) => Sorts[(int)s].Kind != GrowKind.Grass;

        public static string Words(Subject s) =>
            s == Subject.BareTrees ? "Bare trees" : s == Subject.TallGrass ? "Tall grass" : s.ToString();

        public BrushDraft Clone()
        {
            var made = new BrushDraft
            {
                Close = Close, Tall = Tall, Wild = Wild, Ground = Ground, Animals = Animals,
                Sound = Sound, Name = Name, After = After, Maker = Maker
            };
            made.Picks.AddRange(Picks);
            return made;
        }

        /// <summary>Put it in, or take it out when it is already there. False when four are in already.</summary>
        public bool Toggle(Subject subject)
        {
            int at = Picks.FindIndex(p => p.Subject == subject);
            if (at >= 0) Picks.RemoveAt(at);
            else if (Picks.Count >= MostPicks) return false;
            else Picks.Add(new Pick(subject));
            return true;
        }

        public BrushRecipe Recipe(string id)
        {
            var grows = new List<Growth>();
            bool trees = false, grass = false, flowers = false;
            foreach (Pick pick in Picks)
            {
                Sort sort = Sorts[(int)pick.Subject];
                var g = new Growth(sort.Kind, Math.Min(1f, sort.Density * Share[pick.Share]));
                if (sort.Kind == GrowKind.Grass)
                {
                    g.Taller = Math.Min(1f, sort.Size * Height[Tall]);
                    grass = true;
                }
                else
                {
                    KindRules rules = KindRules.Of(sort.Kind);
                    g.Spacing = Math.Max(rules.LeastSpacing, sort.Spacing * Apart[Close]);
                    g.Looks = (int[])sort.Looks.Clone();
                    float mid = sort.Size * Height[Tall];
                    g.SizeMin = Within(mid * (1f - Spread[Wild]), rules);
                    g.SizeMax = Within(mid * (1f + Spread[Wild]), rules);
                    g.Clump = Clump[Wild];
                    g.Tint = pick.Tint;
                    // Only real boulders grow boulder sized.
                    if (sort.Kind == GrowKind.Rock)
                    {
                        g.BigMin = pick.Subject == Subject.Boulders ? Within(mid * 1.3f, rules) : g.SizeMax;
                        g.BigMax = pick.Subject == Subject.Boulders ? Within(mid * 1.8f, rules) : g.SizeMax;
                    }
                    trees |= sort.Kind == GrowKind.Pine;
                    flowers |= sort.Kind == GrowKind.Flower;
                }
                grows.Add(g);
            }
            // Under trees the meadow's grass stands thinner.
            if (trees && !grass) grows.Add(new Growth(GrowKind.Grass, -.3f));
            var sound = Sounds[Sound];
            return new BrushRecipe
            {
                Id = id, Name = Name.Length > 0 ? Name : "My brush", Maker = Maker, After = After,
                Icon = trees ? "tree" : flowers || grass ? "flower" : "stones",
                Ground = Ground, Voice = sound.Voice, Step = sound.Step, Volume = sound.Volume,
                Woods = trees, Attracts = Animals, Grows = grows.ToArray()
            };
        }

        private static float Within(float v, KindRules rules) =>
            Math.Max(rules.SmallestSize, Math.Min(rules.LargestSize, v));

        /// <summary>The sliders nearest to a recipe, also one that was not made here.</summary>
        public static BrushDraft From(BrushRecipe r)
        {
            var draft = new BrushDraft
            {
                Name = r.Name ?? "", After = r.After ?? "", Maker = r.Maker ?? "", Ground = r.Ground, Animals = r.Attracts
            };
            for (int i = 0; i < Sounds.Length; i++)
                if (Sounds[i].Voice == r.Voice)
                {
                    draft.Sound = i;
                    if (Sounds[i].Step == r.Step) break;
                }
            bool read = false;
            foreach (Growth g in r.Grows)
            {
                if (draft.Picks.Count >= MostPicks || g.Kind == GrowKind.Grass && g.Density <= 0f) continue;
                Subject subject = Which(g);
                if (draft.Picks.Exists(p => p.Subject == subject)) continue;
                Sort sort = Sorts[(int)subject];
                draft.Picks.Add(new Pick(subject, Nearest(Share, g.Density / sort.Density), g.Tint));
                if (g.Kind == GrowKind.Grass)
                {
                    if (!read) draft.Tall = Nearest(Height, g.Taller / sort.Size);
                }
                else if (!read)
                {
                    read = true;
                    draft.Close = Nearest(Apart, g.Spacing / sort.Spacing);
                    draft.Wild = Nearest(Clump, g.Clump);
                    draft.Tall = TallOf(g, sort, Spread[draft.Wild]);
                }
            }
            return draft;
        }

        private static int TallOf(Growth g, Sort sort, float spread)
        {
            KindRules rules = KindRules.Of(g.Kind);
            int best = Middle;
            float least = float.MaxValue;
            for (int i = 0; i < Height.Length; i++)
            {
                float mid = sort.Size * Height[i];
                float off = Math.Abs(Within(mid * (1f - spread), rules) - g.SizeMin) + Math.Abs(Within(mid * (1f + spread), rules) - g.SizeMax);
                if (off >= least) continue;
                least = off;
                best = i;
            }
            return best;
        }

        private static Subject Which(Growth g)
        {
            switch (g.Kind)
            {
                case GrowKind.Bush: return Subject.Bushes;
                case GrowKind.Fern: return Subject.Ferns;
                case GrowKind.Flower: return Subject.Flowers;
                case GrowKind.Grass: return Subject.TallGrass;
                case GrowKind.Rock: return g.Spacing > 3.75f ? Subject.Boulders : Subject.Stones;
                default:
                    if (Only(g.Looks, 10, 11)) return Subject.Birches;
                    return Only(g.Looks, 3, 9) ? Subject.BareTrees : Subject.Pines;
            }
        }

        private static bool Only(int[] looks, int a, int b)
        {
            foreach (int look in looks)
                if (look != a && look != b)
                    return false;
            return true;
        }

        private static int Nearest(float[] steps, float value)
        {
            int best = 0;
            for (int i = 1; i < steps.Length; i++)
                if (Math.Abs(steps[i] - value) < Math.Abs(steps[best] - value))
                    best = i;
            return best;
        }

        // Things that look well together, with the ground, colours and company that suit them.
        private static readonly (Subject[] Things, GroundLook Ground, BrushTint[] Tints, Draws Animals, int Sound)[] Mixes =
        {
            (new[] { Subject.Birches, Subject.Ferns, Subject.Flowers }, GroundLook.Meadow,
                new[] { BrushTint.None, BrushTint.Gold, BrushTint.Snow }, Draws.Deer | Draws.Songbird, 2),
            (new[] { Subject.Pines, Subject.Ferns, Subject.Stones }, GroundLook.Woods,
                new[] { BrushTint.None, BrushTint.Moss, BrushTint.Sky }, Draws.Owl | Draws.Squirrel | Draws.Firefly, 0),
            (new[] { Subject.Flowers, Subject.TallGrass, Subject.Bushes }, GroundLook.Meadow,
                new[] { BrushTint.Lavender, BrushTint.Rose, BrushTint.Gold }, Draws.Butterfly | Draws.Rabbit, 1),
            (new[] { Subject.Boulders, Subject.Stones, Subject.Ferns }, GroundLook.Stones,
                new[] { BrushTint.Moss, BrushTint.None, BrushTint.Snow }, Draws.Fox, 5),
            (new[] { Subject.Bushes, Subject.Birches, Subject.TallGrass }, GroundLook.Meadow,
                new[] { BrushTint.Rust, BrushTint.Gold, BrushTint.Rose }, Draws.Fox | Draws.Deer, 3),
            (new[] { Subject.TallGrass, Subject.Ferns, Subject.Flowers }, GroundLook.Meadow,
                new[] { BrushTint.Sky, BrushTint.Moss, BrushTint.Snow }, Draws.Duck | Draws.Firefly, 4)
        };

        /// <summary>A good mix: one that belongs together, with sliders away from the extremes.</summary>
        public static BrushDraft Surprise(int seed)
        {
            var r = new Random(seed);
            var mix = Mixes[r.Next(Mixes.Length)];
            var draft = new BrushDraft
            {
                Close = 1 + r.Next(3), Tall = 1 + r.Next(3), Wild = 1 + r.Next(3), Ground = mix.Ground,
                Animals = mix.Animals, Sound = mix.Sound
            };
            BrushTint tint = mix.Tints[r.Next(mix.Tints.Length)];
            int count = 2 + r.Next(mix.Things.Length - 1);
            for (int i = 0; i < count; i++)
                draft.Picks.Add(new Pick(mix.Things[i], i == 0 ? 1 + r.Next(2) : r.Next(2), Colours(mix.Things[i]) ? tint : BrushTint.None));
            draft.Name = Suggest(draft, seed);
            return draft;
        }

        /// <summary>A name from what is in it.</summary>
        public static string Suggest(BrushDraft draft, int seed)
        {
            if (draft.Picks.Count == 0) return "My brush";
            var r = new Random(seed);
            string[] first = { "Quiet", "Morning", "Old", "Hidden", "Little", "Evening", "Far", "Soft" };
            string[] places;
            Pick lead = draft.Picks[0];
            switch (lead.Subject)
            {
                case Subject.Pines: places = new[] { "pine wood", "dark firs", "pine hollow" }; break;
                case Subject.Birches: places = new[] { "birch grove", "birch walk" }; break;
                case Subject.BareTrees: places = new[] { "bare wood", "grey stand" }; break;
                case Subject.Bushes: places = new[] { "thicket", "hedge" }; break;
                case Subject.Ferns: places = new[] { "fern bed", "green hollow" }; break;
                case Subject.Flowers: places = new[] { "flower slope", "meadow" }; break;
                case Subject.TallGrass: places = new[] { "long grass", "grass bank" }; break;
                default: places = new[] { "stones", "rock garden" }; break;
            }
            string colour = lead.Tint == BrushTint.None ? first[r.Next(first.Length)]
                : lead.Tint == BrushTint.Char ? "Burnt" : lead.Tint == BrushTint.Moss ? "Mossy"
                : lead.Tint == BrushTint.Gold ? "Golden" : lead.Tint == BrushTint.Snow ? "Snowy" : lead.Tint.ToString();
            return colour + " " + places[r.Next(places.Length)];
        }
    }
}
