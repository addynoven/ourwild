using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class FishingTests
    {
        private static string MostOften(Cast cast)
        {
            var random = new Random(5);
            var counts = new Dictionary<string, int>();
            for (int i = 0; i < 2000; i++)
            {
                string id = Fishes.Pick(cast, random).Id;
                counts[id] = counts.TryGetValue(id, out int n) ? n + 1 : 1;
            }
            string best = null;
            foreach (KeyValuePair<string, int> one in counts)
                if (best == null || one.Value > counts[best])
                    best = one.Key;
            return best;
        }

        [Test]
        public void EachFishHasItsWaterAndItsHour()
        {
            Assert.AreEqual("fish_perch", MostOften(new Cast { Water = WaterKind.SmallLake, Reeds = true, Depth = .2f, Hour = 13f }));
            Assert.AreEqual("fish_trout", MostOften(new Cast { Water = WaterKind.Stream, Depth = .3f, Hour = 6f, Bait = "berry_red" }));
            Assert.AreEqual("fish_pike", MostOften(new Cast { Water = WaterKind.BigLake, Reeds = true, Depth = .3f, Hour = 19f, Bait = "fish_minnow" }));
            Assert.AreEqual("fish_char", MostOften(new Cast { Water = WaterKind.CaveLake, Depth = .8f, Hour = 12f }));
            Assert.AreEqual("fish_eel", MostOften(new Cast { Water = WaterKind.SmallLake, Depth = .5f, Hour = 0f }));
            var cave = new Cast { Water = WaterKind.CaveLake, Depth = .5f, Hour = 19f };
            var random = new Random(1);
            for (int i = 0; i < 500; i++) Assert.AreNotEqual("fish_pike", Fishes.Pick(cave, random).Id);
        }

        [Test]
        public void EveryFishIsAThingOfTheBagWithAModel()
        {
            foreach (FishKind kind in Fishes.All)
            {
                Assert.IsTrue(Items.Known(kind.Id), kind.Id);
                Assert.AreEqual(ItemKind.Fish, Items.Of(kind.Id).Kind);
            }
            foreach (string bait in Baits.All)
            {
                Assert.IsTrue(Items.Known(bait), bait);
                Assert.IsNotNull(Baits.Group(bait), bait);
            }
        }

        [Test]
        public void TheShapeOfTheWaterTellsItsKind()
        {
            float shore;
            Assert.AreEqual(WaterKind.Stream, WaterShape.Measure((x, z) => Math.Abs(x) < 4, 1, 0, out shore));
            Assert.That(shore, Is.InRange(2f, 5f));
            Assert.AreEqual(WaterKind.SmallLake, WaterShape.Measure((x, z) => x * x + z * z < 30 * 30, 5, 5, out shore));
            Assert.That(shore, Is.InRange(20f, 26f));
            Assert.AreEqual(WaterKind.BigLake, WaterShape.Measure((x, z) => x * x + z * z < 90 * 90, 60, 0, out shore));
            // A pond is no stream, however small.
            Assert.AreEqual(WaterKind.SmallLake, WaterShape.Measure((x, z) => x * x + z * z < 25, 0, 0, out shore));
        }

        [Test]
        public void WeightsHaveALongTailAndStayInTheirRange()
        {
            var random = new Random(3);
            foreach (FishKind kind in Fishes.All)
            {
                var all = new List<double>();
                for (int i = 0; i < 4000; i++) all.Add(Fishes.Weigh(kind, default, random));
                all.Sort();
                Assert.GreaterOrEqual(all[0], kind.Least);
                Assert.LessOrEqual(all[all.Count - 1], kind.Most);
                double middle = all[all.Count / 2];
                Assert.That(middle, Is.InRange(kind.Usual * .8, kind.Usual * 1.25), kind.Id);
                Assert.Greater(all[all.Count - 1], middle * 2.5, kind.Id);
            }
        }

        [Test]
        public void ABetterPlaceAndBaitShortenTheWait()
        {
            double Mean(Cast cast)
            {
                var random = new Random(9);
                double sum = 0;
                for (int i = 0; i < 2000; i++)
                {
                    double wait = Fishes.Wait(cast, random);
                    Assert.That(wait, Is.InRange(5, 42));
                    sum += wait;
                }
                return sum / 2000;
            }
            double plain = Mean(new Cast { Hour = 13f });
            Assert.Less(Mean(new Cast { Hour = 13f, GoodSpot = true }), plain);
            Assert.Less(Mean(new Cast { Hour = 13f, Bait = "berry_red" }), plain);
            Assert.Less(Mean(new Cast { Hour = 13f, LetGo = 20 }), plain);
            Assert.Less(Mean(new Cast { Hour = 6f }), plain);
            Assert.Less(Mean(new Cast { Hour = 13f, Calm = .25f }), plain);
        }

        private static Fight Fought(FishKind kind, double kg, int seed, float far, Func<Fight, bool> reel, Func<Fight, float> lean)
        {
            var fight = new Fight(kind, kg, far, 2.5f, new Random(seed));
            for (int i = 0; i < 60 * 90 && fight.End == FightEnd.None; i++) fight.Step(1f / 60f, reel(fight), lean(fight));
            return fight;
        }

        [Test]
        public void AFightWellFoughtIsWonInFiveToTwentySeconds()
        {
            foreach (FishKind kind in Fishes.All)
                foreach (double kg in new[] { kind.Least, kind.Usual, kind.Most })
                    foreach (float far in new[] { 5f, 11f, 17f })
                        for (int seed = 0; seed < 25; seed++)
                        {
                            Fight fight = Fought(kind, kg, seed, far, f => !f.Running, f => -f.Way);
                            string which = $"{kind.Id} {kg} kg from {far} m, seed {seed}: {fight.Seconds} s";
                            Assert.AreEqual(FightEnd.Landed, fight.End, which);
                            Assert.That(fight.Seconds, Is.InRange(4.5f, 21f), which);
                            Assert.AreEqual(kg >= kind.Big, fight.HasJumped, which);
                        }
        }

        [Test]
        public void ReelingWithoutMercyLosesTheBigOneAndNeverTheSmall()
        {
            int lost = 0;
            FishKind pike = Fishes.Of("fish_pike"), minnow = Fishes.Of("fish_minnow");
            for (int seed = 0; seed < 40; seed++)
            {
                if (Fought(pike, 11, seed, 12f, _ => true, _ => 0f).End == FightEnd.Lost) lost++;
                Assert.AreEqual(FightEnd.Landed, Fought(minnow, .02, seed, 12f, _ => true, _ => 0f).End);
                // Doing nothing at all loses nothing.
                Assert.AreEqual(FightEnd.None, Fought(pike, 11, seed, 12f, _ => false, _ => 0f).End);
            }
            Assert.Greater(lost, 25);
        }

        [Test]
        public void RecordsAreKeptAndSaidOnce()
        {
            var state = new AdventureState();
            FishKind perch = Fishes.Of("fish_perch"), pike = Fishes.Of("fish_pike");
            Assert.AreEqual("your first perch", FishRecords.Note(state, perch, .3));
            Assert.IsNull(FishRecords.Note(state, perch, .25));
            Assert.AreEqual("your first pike", FishRecords.Note(state, pike, 3));
            Assert.AreEqual("your largest perch", FishRecords.Note(state, perch, .5));
            Assert.AreEqual("your largest fish of all", FishRecords.Note(state, pike, 4));
            Assert.AreEqual(4, state.Number(FishRecords.Biggest), 1e-9);
            Assert.AreEqual(5, state.Number(FishRecords.Caught), 1e-9);
            Assert.AreEqual("20 g", FishRecords.Weight(.02));
            Assert.AreEqual("340 g", FishRecords.Weight(.342));
            Assert.AreEqual("2.4 kg", FishRecords.Weight(2.41));
        }

        [Test]
        public void TheHookGoesRoundTheBaitInTheBag()
        {
            var state = new AdventureState();
            Assert.IsNull(Baits.Next(state, null));
            state.Me.Bag.Add("mush_bolete");
            state.Me.Bag.Add("berry_red", 3);
            state.Me.Bag.Add("fish_minnow");
            Assert.AreEqual("berry_red", Baits.Next(state, null));
            Assert.AreEqual("mush_bolete", Baits.Next(state, "berry_red"));
            Assert.IsNull(Baits.Next(state, "mush_bolete"));
            // Minnows, flies and glowing bait are learned first.
            state.Known.Add("bait_minnow");
            Assert.AreEqual("fish_minnow", Baits.Next(state, "mush_bolete"));
            foreach (string bait in Baits.All)
                if (Baits.Behind(bait) != null)
                    Assert.IsTrue(Perks.Words.ContainsKey(Baits.Behind(bait)), bait);
        }
    }
}
