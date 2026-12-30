using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The recipes, cards and goals, and a simulator that plays them with a clock.</summary>
    public sealed class RulesTests
    {
        // Where each thing is found, minutes to walk there from the cabin (about 180 m each), and how many one
        // person gathers there in a minute. The other parts should come near these numbers.
        private static readonly (string place, double walk, (string item, double rate)[] items)[] Land =
        {
            ("the wood around the cabin", 0, new[] { ("stick", 6.0), ("wood", 4), ("stone", 5) }),
            ("the shore", .75, new[] { ("reed", 5.0), ("feather", 2), ("herb_mint", 3), ("fish_minnow", 2), ("fish_perch", 1), ("fish_trout", .8), ("fish_pike", .5) }),
            ("the deep water", 2, new[] { ("fish_char", .4), ("fish_eel", .4) }),
            ("the old pines", 1.25, new[] { ("resin", 1.5), ("moss", 4) }),
            ("the clay bank", 1.5, new[] { ("clay", 2.0) }),
            ("the berry patch", 1.5, new[] { ("berry_red", 4.0), ("berry_blue", 4) }),
            ("the clearing", 1.5, new[] { ("flower_blue", 4.0), ("flower_white", 4), ("herb_yarrow", 3) }),
            ("the mushroom wood", 2, new[] { ("mush_bolete", 2.0), ("mush_chanterelle", 2), ("mush_fly", 2), ("mush_ink", 2), ("mush_morel", 1) }),
            ("the cave", 2.5, new[] { ("iron", 1.0), ("mush_glow", 2) }),
            ("the deep cave", 3, new[] { ("crystal", .7) }),
            ("the greenhouse", 0, new[] { ("carrot", 2.0), ("potato", 2), ("tomato", 2) })
        };

        private const double Hand = 4 / 60.0, Chunk = 1.5;

        /// <summary>What has to be there before a thing can be gathered.</summary>
        private static readonly Dictionary<string, string> NeedsFirst = new Dictionary<string, string>
        {
            ["wood"] = "axe", ["iron"] = "pick", ["crystal"] = "pick", ["carrot"] = "seed_carrot", ["potato"] = "seed_potato", ["tomato"] = "seed_tomato",
            ["fish_minnow"] = "rod", ["fish_perch"] = "rod", ["fish_trout"] = "rod", ["fish_pike"] = "rod", ["fish_char"] = "rod", ["fish_eel"] = "rod"
        };

        /// <summary>The recipe one would take for a thing, or null for what lies in the forest or grows.</summary>
        private static Recipe Maker(AdventureState state, string item) =>
            Land.Any(p => p.items.Any(i => i.item == item)) ? null
                : Book.Recipes.Where(r => r.Gives == item).OrderByDescending(r => r.Behind == null || state.Known.Contains(r.Behind) ? r.Count : 0).First();

        /// <summary>Down to what lies in the forest. Adds the minutes of work by hand and the seconds things stand and cook.</summary>
        private static void Raw(AdventureState state, string item, int count, IDictionary<string, int> into, ref double hands, ref double waits)
        {
            Recipe recipe = Maker(state, item);
            if (recipe == null)
            {
                into[item] = (into.TryGetValue(item, out int had) ? had : 0) + count;
                return;
            }
            int times = (count + recipe.Count - 1) / recipe.Count;
            hands += times * Hand;
            waits += times * recipe.Seconds;
            foreach (Need need in recipe.Needs) Raw(state, need.Item, need.Count * times, into, ref hands, ref waits);
        }

        private struct Round
        {
            /// <summary>Minutes until the last one is back, minutes the others wait for them, minutes at the bench.</summary>
            public double Minutes, Idle, Waits;
        }

        /// <summary>
        /// Everybody sets out for these things, a place each, helping where most is left. <paramref name="helped"/>:
        /// what the cabin and the tools give counts, and the walks are walked well fed.
        /// </summary>
        private static Round Gather(AdventureState state, IEnumerable<Need> needs, bool shared, bool helped)
        {
            var raw = new Dictionary<string, int>();
            double hands = 0, waits = 0;
            foreach (Need need in needs) Raw(state, need.Item, shared ? state.Cost(need) : need.Count, raw, ref hands, ref waits);
            double pace = !helped ? 1 : state.Known.Contains("rested") ? 1.2 : 1.1;
            var work = new List<(string place, double walk, double minutes)>();
            foreach ((string place, double walk, (string item, double rate)[] items) in Land)
            {
                double minutes = items.Where(i => raw.ContainsKey(i.item))
                    .Sum(i => raw[i.item] / (i.rate * (helped ? Perks.Yield(state, i.item) : 1)));
                if (minutes > 0) work.Add((place, 2 * walk / pace, minutes));
            }
            work.Add(("the bench", 0, hands));
            var busy = new double[state.Players.Count];
            var been = busy.Select(_ => new HashSet<string>()).ToArray();
            foreach ((string place, double walk, double minutes) in work.OrderByDescending(w => w.walk + w.minutes))
                for (double left = minutes; left > 1e-9; left -= Chunk)
                {
                    int who = Enumerable.Range(0, busy.Length).OrderBy(i => busy[i] + (been[i].Contains(place) ? 0 : walk)).First();
                    busy[who] += Math.Min(left, Chunk) + (been[who].Add(place) ? walk : 0);
                }
            return new Round { Minutes = busy.Max(), Idle = busy.Max() - busy.Average(), Waits = waits / 60 };
        }

        /// <summary>One card alone, as if nothing helped: what its price tag says.</summary>
        private static Round Price(UpgradeCard card, int players) => Gather(AdventureState.Begin("a", players), card.Needs, true, false);

        /// <summary>What a player with a little sense has in mind on each way out: two rooms, as soon as there are two.</summary>
        private static readonly string[][] Outings =
        {
            new[] { "kitchen_1" }, new[] { "workshop_1" }, new[] { "reading_1", "pier_1" }, new[] { "greenhouse_1", "bedroom_1" },
            new[] { "workshop_2", "kitchen_2" }, new[] { "pier_2", "reading_2" }, new[] { "greenhouse_2", "bedroom_2" },
            new[] { "workshop_3", "kitchen_3" }, new[] { "pier_3", "reading_3" }, new[] { "greenhouse_3", "bedroom_3" }
        };

        /// <summary>The whole cabin, from the first fire: minutes at which each card stands.</summary>
        private static List<(string card, double at, double idle)> PlayThrough(int players)
        {
            AdventureState state = AdventureState.Begin("a", players);
            var stood = new List<(string, double, double)>();
            var tools = new List<Recipe>();
            double clock = FirstEvening(state);
            foreach (string[] outing in Outings)
            {
                UpgradeCard[] cards = outing.Select(Book.Card).ToArray();
                foreach (UpgradeCard card in cards)
                {
                    if (card.Behind != null && state.Known.Add(card.Behind) && card.Id != "kitchen_1") clock += LookAround / players;
                    Assert.IsTrue(state.Open(card), card.Id + " cannot be built when its turn comes");
                }
                // The tools the last rooms taught are made on the way: a pick and a basket for each, the rest is learned once.
                Need[] needs = cards.SelectMany(c => c.Needs).Select(n => new Need(n.Item, state.Cost(n))).Concat(tools.SelectMany(t => t.Needs.Select(n => new Need(n.Item, n.Count * (t.Gives == null ? 1 : players))))).ToArray();
                Round round = Gather(state, needs, false, true);
                clock += round.Minutes;
                foreach (Recipe tool in tools) state.Made(tool);
                state.Store.Places = 500;
                foreach (UpgradeCard card in cards)
                {
                    foreach (Need need in card.Needs) state.Store.Add(need.Item, state.Cost(need));
                    Assert.IsTrue(state.Build(state.Me, card), card.Id);
                    stood.Add((card.Id, clock += Building, card == cards[0] ? round.Idle : 0));
                }
                tools = Book.Recipes.Where(r => r.At == Station.Workbench && cards.Any(c => c.Opens.Contains(r.Behind)) && (r.Id == "pick" || r.Gives == null)).ToList();
                if (cards[0].Id == "kitchen_1") tools.Add(Book.Recipe("basket"));
            }
            return stood;
        }

        private const double LookAround = 3, Building = .5;

        /// <summary>Fire, berries, a rod and a fish, supper, sleep, and the first plan. Talking and looking included.</summary>
        private static double FirstEvening(AdventureState state)
        {
            const double arrive = 3, fire = 1.5, supper = 1.5, sleep = 1, firstPlan = 5;
            double minutes = arrive + fire + supper + sleep + firstPlan;
            minutes += Gather(state, new[] { new Need("stick", 6), new Need("wood", 3) }, false, false).Minutes;
            minutes += Gather(state, new[] { new Need("berry_blue", 6) }, false, false).Minutes;
            minutes += Gather(state, new[] { new Need("rod", 1), new Need("fish_perch", 1) }, false, false).Minutes;
            return minutes;
        }

        /// <summary>To the test's own output, and with RULES_TABLE=file also there: tools/check.sh shows only what fails.</summary>
        private static void Print(StringBuilder table)
        {
            TestContext.Out.WriteLine(table);
            string file = Environment.GetEnvironmentVariable("RULES_TABLE");
            if (!string.IsNullOrEmpty(file)) System.IO.File.AppendAllText(file, table + "\n");
        }

        [Test]
        public void EveryCardCostsWhatItsStepSays()
        {
            var table = new StringBuilder("minutes to gather   1      2      3      4 players\n");
            var wrong = new List<string>();
            foreach (UpgradeCard card in Book.Cards)
            {
                Round[] rounds = Enumerable.Range(1, 4).Select(n => Price(card, n)).ToArray();
                table.AppendLine($"{card.Id,-14}" + string.Concat(rounds.Select(r => $"{r.Minutes,7:0.0}")));
                (double least, double most) = card.Step == 1 ? (10, 15) : card.Step == 2 ? (20, 30) : (35, 45);
                if (rounds[0].Minutes < least || rounds[0].Minutes > most) wrong.Add($"{card.Id}: {rounds[0].Minutes:0.0} minutes");
                if (rounds[0].Waits > rounds[0].Minutes / 3) wrong.Add($"{card.Id}: {rounds[0].Waits:0.0} minutes at the bench");
            }
            Print(table);
            Assert.IsEmpty(wrong, string.Join("\n", wrong) + "\n" + table);
        }

        [Test]
        public void TheFirstEveningAndTheWholeCabinTakeTheirTime()
        {
            List<(string card, double at, double idle)>[] games = Enumerable.Range(1, 4).Select(PlayThrough).ToArray();
            var table = new StringBuilder("stands after minutes 1      2      3      4 players\n");
            for (int i = 0; i < games[0].Count; i++)
                table.AppendLine($"{games[0][i].card,-14}" + string.Concat(games.Select(g => $"{g[i].at,7:0}")));
            Print(table);
            Assert.That(games[0][0].at, Is.InRange(25, 35), "the first session\n" + table);
            double alone = games[0].Last().at;
            Assert.That(alone, Is.InRange(300, 360), "the whole cabin\n" + table);
            Assert.That(games[3].Last().at / alone, Is.InRange(.5, .7), "with four\n" + table);
            for (int n = 1; n < 4; n++)
            {
                Assert.Less(games[n].Last().at, games[n - 1].Last().at, "one more hand must help\n" + table);
                Assert.Less(games[n].Sum(c => c.idle) / games[n].Last().at, .15, $"{n + 1} players wait for each other\n" + table);
            }
        }

        [Test]
        public void EverythingCanBeReachedAndNothingNeedsItself()
        {
            // From the first tools on, take whatever is possible until nothing new comes.
            AdventureState state = AdventureState.Begin("a");
            var have = new HashSet<string>(state.Me.Bag.Order);
            foreach (Blueprint plan in Blueprints.All) state.Known.Add(plan.Id);
            for (bool more = true; more;)
            {
                more = false;
                foreach (string item in Land.SelectMany(p => p.items).Select(i => i.item))
                    if (!NeedsFirst.TryGetValue(item, out string first) || have.Contains(first))
                        more |= have.Add(item);
                foreach (Recipe recipe in Book.Recipes)
                    if (state.Learned(recipe.Behind) && state.Learned(Book.Brings(recipe.At)) && recipe.Needs.All(n => have.Contains(n.Item)))
                        more |= recipe.Gives != null ? have.Add(recipe.Gives) : state.Known.Add(recipe.Learns) | have.Add(recipe.Id);
                foreach (UpgradeCard card in Book.Cards)
                    if (state.Open(card) && card.Needs.All(n => have.Contains(n.Item)))
                    {
                        more = state.Built.Add(card.Id);
                        state.Known.UnionWith(card.Opens);
                        // The first seeds come with the card.
                        have.UnionWith(card.Opens.Where(o => Items.Of(o).Kind == ItemKind.Seed));
                    }
            }
            CollectionAssert.AreEquivalent(Book.Cards.Select(c => c.Id), state.Built);
            Assert.IsEmpty(Book.Recipes.Where(r => !have.Contains(r.Gives ?? r.Id)).Select(r => r.Id));
            Assert.IsEmpty(Items.All.Where(i => i.Kind != ItemKind.Find && !have.Contains(i.Id)).Select(i => i.Id));
        }

        [Test]
        public void EveryThingIsKnownAndGoodForSomething()
        {
            CollectionAssert.AreEquivalent(
                from room in new[] { "kitchen", "workshop", "greenhouse", "reading", "bedroom", "pier" } from step in new[] { 1, 2, 3 } select room + "_" + step,
                Book.Cards.Select(c => c.Id));
            CollectionAssert.AllItemsAreUnique(Book.Recipes.Select(r => r.Id));
            Need[] needs = Book.Recipes.SelectMany(r => r.Needs).Concat(Book.Cards.SelectMany(c => c.Needs)).ToArray();
            Assert.IsEmpty(needs.Where(n => !Items.Known(n.Item) || n.Count < 1).Select(n => n.Item));
            // Tools are used by hand, finds fill the sketchbook, seeds are sown, meals are eaten.
            var used = new HashSet<string>(needs.Select(n => n.Item));
            Assert.IsEmpty(Items.All.Where(i => !used.Contains(i.Id) && i.Kind != ItemKind.Tool && i.Kind != ItemKind.Find && i.Kind != ItemKind.Seed && Meals.Of(i.Id) == null).Select(i => i.Id));
            Assert.IsEmpty(Items.All.Where(i => i.Kind == ItemKind.Meal != (Meals.Of(i.Id) != null)).Select(i => i.Id));
            Assert.IsEmpty(Items.All.Where(i => i.Words.Length == 0 || i.Words.Contains("!")).Select(i => i.Id));

            // Every card opens something new that means something, and what is behind a door has one that opens it.
            string[] opens = Book.Cards.SelectMany(c => c.Opens).ToArray();
            CollectionAssert.AllItemsAreUnique(opens);
            Assert.IsTrue(Book.Cards.All(c => c.Opens.Length > 0));
            Assert.IsEmpty(opens.Where(o => !Perks.Words.ContainsKey(o) && Book.Recipe(o) == null));
            Assert.IsEmpty(Book.Recipes.Where(r => r.Behind != null && !opens.Contains(r.Behind)).Select(r => r.Id));
            Assert.IsEmpty(Book.Cards.Where(c => c.Behind != null && Blueprints.Of(c.Behind) == null).Select(c => c.Id));
            Assert.IsTrue(Book.Recipes.All(r => r.Seconds <= 120 && (r.Gives == null ? r.Learns != null : Items.Known(r.Gives) && r.Count > 0)));
        }

        [Test]
        public void AnyMapGivesThePlansInAGoodOrder()
        {
            var state = new AdventureState();
            var found = new List<Blueprint>();
            for (Blueprint next; (next = Blueprints.Next(state, PlaceType.Cave)) != null; found.Add(next)) state.Known.Add(next.Id);
            Assert.AreEqual(Blueprints.All.Count, found.Count);
            Assert.AreEqual("plan_kitchen", found[0].Id);
            Assert.IsTrue(found.Take(6).All(p => !p.Drawn));
            Assert.AreEqual("plan_pier", Blueprints.Next(new AdventureState { Known = { "plan_kitchen" } }, PlaceType.Pier).Id);
        }

        [Test]
        public void AMealDoesGoodForADayAndNeverTakesAway()
        {
            AdventureState state = AdventureState.Begin("a");
            Assert.IsNull(state.Eat(state.Me, "herb_tea", 8f));
            state.Me.Bag.Add("berry_pie");
            state.Store.Add("grilled_fish");
            Assert.AreEqual("walk", state.Eat(state.Me, "berry_pie", 8f).Id);
            Assert.AreEqual(.12f, state.Kind("walk", 12f), 1e-5f);
            state.Eat(state.Me, "grilled_fish", 20f);
            Assert.AreEqual(0, state.Store.Count("grilled_fish"));
            Assert.AreEqual(.12f, state.Kind("walk", 23f), 1e-5f);
            Assert.AreEqual(.12f, state.Kind("walk", 5f), 1e-5f, "past midnight");
            Assert.AreEqual(0f, state.Kind("walk", 7f), "and then it is over");
            state.Day++;
            Assert.AreEqual(0f, state.Kind("walk", 9f));
        }

        [Test]
        public void TheCabinGivesPlacesSeedsAndEasierWork()
        {
            AdventureState state = AdventureState.Begin("a", 4);
            Assert.AreEqual(2, state.Cost(new Need("old_key", 2)), "finds are few");
            Assert.IsTrue(state.Me.Bag.Count("axe") + state.Me.Bag.Count("lantern") + state.Me.Bag.Count("mug") == 3);
            Assert.IsTrue(state.Made(Book.Recipe("basket")));
            Assert.IsFalse(state.Made(Book.Recipe("basket")));
            Assert.IsTrue(state.Players.All(p => p.Bag.Places == Perks.Bag + 5));
            state.Built.UnionWith(new[] { "kitchen_1", "workshop_1" });
            state.Known.Add("plan_greenhouse");
            foreach (Need need in Book.Card("greenhouse_1").Needs) state.Store.Add(need.Item, 60);
            state.Store.Places = state.Store.Used;
            Assert.IsTrue(state.Build(state.Me, Book.Card("greenhouse_1")));
            Assert.AreEqual(AdventureState.FirstSeeds, state.Store.Count("seed_carrot"));
            Assert.AreEqual(1f, Perks.Yield(state, "wood"));
            state.Known.Add("axe_fine");
            Assert.AreEqual(1.5f, Perks.Yield(AdventureState.Read(state.Write()), "wood"));
        }

        [Test]
        public void TheGoalsLeadFromTheFirstFireToTheTower()
        {
            var world = new WorldData(3);
            world.Spots.Add(new MapPlace { Type = PlaceType.Cave, X = 50f, Z = 0f, Radius = 12f });
            world.Spots.Add(new MapPlace { Type = PlaceType.Cave, X = -90f, Z = 0f, Radius = 12f });
            AdventureState state = AdventureState.Begin("a");
            Goals.Begin(state, world);
            var lines = new List<string>();
            void Then(Action deed)
            {
                lines.Add(Goals.Now(state).Id);
                deed();
                CollectionAssert.Contains(Goals.Reach(state).Select(g => g.Id), lines.Last());
            }
            Then(() => state.Numbers["fire"] = 1);
            Then(() => state.Note("berry_red", 7));
            Then(() => state.Note("fish_perch"));
            Then(() => state.Note("grilled_fish"));
            Then(() => state.Day++);
            Then(() => state.Known.Add("plan_kitchen"));
            Then(() => state.Built.Add("kitchen_1"));
            CollectionAssert.AreEqual(new[] { "fire", "berries", "fish", "cook", "sleep", "plan", "kitchen" }, lines);
            Assert.IsEmpty(Goals.Reach(state));

            // The same cave twice is one cave.
            Goals.Heard(state, world, "found", "Cave", 48f, 3f);
            Goals.Heard(state, world, "entered", "cave", 52f, -9f);
            Assert.AreEqual(1, Goals.Been(state, PlaceType.Cave));
            Goals.Heard(state, world, "entered", "cave", -88f, 2f);
            for (int i = 0; i < 2 * Goals.AllFinds; i++) Goals.Heard(state, world, "found", "find_" + i % Goals.AllFinds, 0f, 0f);
            Assert.IsFalse(state.MendTower(state.Me));
            state.Store.Add("radio_part", 3);
            Assert.IsTrue(state.MendTower(state.Me));
            state.Numbers["fox"] = 1;
            CollectionAssert.IsSubsetOf(new[] { "caves", "finds", "tower", "fox" }, Goals.Reach(state).Select(g => g.Id));

            foreach (Goal goal in Goals.All)
            {
                Assert.IsFalse(goal.Words.Contains("!"));
                Assert.IsTrue(goal.After.All(a => Goals.Of(a) != null && Goals.Of(a) != goal), goal.Id);
            }
            foreach (Goal goal in Goals.All) state.Known.Add("goal_" + goal.Id);
            Assert.AreEqual("all", Goals.Now(state).Id);
        }
    }
}
