using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public class SoundsTests
    {
        private const string Folder = "Assets/Wildbrush/Features/Adventure/Play/Sounds/Resources/AdventureSounds";

        private static float[] Beds(Surroundings a)
        {
            var levels = new float[Mix.Beds];
            Mix.BedLevels(a, levels);
            return levels;
        }

        [Test]
        public void EveryHourHasItsOwnLoopAndNeverMoreThanFive()
        {
            Assert.Greater(Beds(Surroundings.Open(6.5f))[(int)Loop.Dawn], .3f);
            Assert.Greater(Beds(Surroundings.Open(13f))[(int)Loop.Noon], .2f);
            Assert.Greater(Beds(Surroundings.Open(19f))[(int)Loop.Evening], .2f);
            Surroundings lake = Surroundings.Open(1f);
            lake.Water = 5f;
            Assert.Greater(Beds(lake)[(int)Loop.Night], Beds(Surroundings.Open(1f))[(int)Loop.Night] * 2f);
            Assert.AreEqual(0f, Beds(Surroundings.Open(13f))[(int)Loop.Night]);
            float[] before = Beds(Surroundings.Open(0f));
            for (float hour = 0f; hour < 24f; hour += .1f)
            {
                Surroundings a = Surroundings.Open(hour);
                a.Water = 4f;
                a.Woods = .7f;
                Assert.LessOrEqual(Beds(a).Count(v => v > 0f), Mix.MostLayers);
                float[] now = Beds(Surroundings.Open(hour));
                for (int i = 0; i < Mix.Beds; i++) Assert.Less(Math.Abs(now[i] - before[i]), .1f, "it popped");
                before = now;
            }
            Assert.LessOrEqual(Mix.MostLayers * 2 + Mix.Shots, 16);
        }

        [Test]
        public void WallsDullTheWorldAndACaveTakesItAway()
        {
            Surroundings a = Surroundings.Open(6.5f);
            a.Water = 3f;
            float open = Beds(a).Sum();
            a.Indoors = true;
            a.Clock = 2f;
            a.Rain = 1f;
            Assert.Less(Beds(a).Sum(), open * .3f);
            Assert.Less(Mix.Cutoff(a), 1000f);
            var spots = new float[Mix.Spots];
            Mix.SpotLevels(a, spots);
            Assert.Greater(spots[(int)Spot.Clock], 0f);
            Assert.Greater(spots[(int)Spot.Rain], .5f);

            a = Surroundings.Open(6.5f);
            a.Cave = 1f;
            Assert.AreEqual(0f, Beds(a).Sum());
            Assert.Less(Mix.Cutoff(a), 200f);
            Mix.SpotLevels(a, spots);
            Assert.Greater(spots[(int)Spot.Cave], .5f);

            a = Surroundings.Open(22f);
            a.Fire = 2f;
            Mix.SpotLevels(a, spots);
            float close = spots[(int)Spot.Fire];
            a.Fire = 10f;
            Mix.SpotLevels(a, spots);
            Assert.Less(spots[(int)Spot.Fire], close * .5f);
        }

        [Test]
        public void EverySoundAskedForHasItsFile()
        {
            var random = new Random(1);
            var names = new List<string>(Mix.BedClips.Concat(Mix.SpotClips))
            {
                "cast", "splash", "reel", "fish_on", "line_gone", "water", "log_fall", "drop", "paper", "radio", "deer_step"
            };
            foreach (ItemInfo item in Items.All) names.Add(Cues.Gained(item.Id).Name);
            foreach (string what in new[] { "noise", "caught", "cooked", "crafted", "built", "found", "goal", "planted", "harvested", "tool", "lit", "eat" })
                for (int i = 0; i < 8; i++)
                {
                    Assert.IsTrue(Cues.Of(what, what == "noise" ? i % 2 == 0 ? "chop" : "mine" : "", 1f, random, out Sfx cue), what);
                    names.Add(cue.Name);
                }
            foreach (string animal in new[] { "fox", "deer", "duck", "owl", "bear", "rabbit" }) names.Add(Cues.Voice(animal));
            foreach (string name in names.Distinct()) Assert.IsTrue(File.Exists($"{Folder}/{name}.ogg"), name);
            Assert.Less(new DirectoryInfo(Folder).GetFiles("*.ogg").Sum(f => f.Length), 6_000_000);
            var sounds = new[] { "wood", "stone", "moss", "crystal" }.Select(id => Cues.Gained(id).Name);
            Assert.AreEqual(4, sounds.Distinct().Count());
        }

        [Test]
        public void ATreeFallsWhenTheAxeStopsAndTheRodCastsBeforeItReels()
        {
            var chop = new ChopEar();
            int falls = 0;
            for (int stroke = 0; stroke < 3; stroke++)
            {
                chop.Hit();
                for (int i = 0; i < 23; i++) Assert.IsFalse(chop.Tick(.05f), "not between strokes");
            }
            for (int i = 0; i < 100; i++) falls += chop.Tick(.05f) ? 1 : 0;
            Assert.AreEqual(1, falls);

            var rod = new RodEar();
            var heard = new List<string>();
            void Run(float seconds, bool busy)
            {
                for (float t = 0f; t < seconds; t += .05f)
                {
                    string cue = rod.Tick(.05f, true, busy);
                    if (cue != null) heard.Add(cue);
                }
            }
            Run(1.6f, true);
            Run(3f, false);
            Run(1.6f, true);
            CollectionAssert.AreEqual(new[] { "cast", "reel", "reel" }, heard);
            rod.In();
            heard.Clear();
            Run(.2f, false);
            Run(1f, true);
            CollectionAssert.AreEqual(new[] { "cast" }, heard);
        }

        [Test]
        public void SixMinutesOfNatureLieBetweenTwoPieces()
        {
            var rare = new Rare();
            Assert.IsTrue(rare.Try());
            float quiet = 0f;
            while (rare.Playing) rare.Tick(1f);
            while (!rare.Try())
            {
                rare.Tick(1f);
                quiet++;
            }
            Assert.GreaterOrEqual(quiet, Rare.Gap);
            Assert.Less(quiet, Rare.Gap + 2f);
            var throttle = new Throttle();
            Assert.IsTrue(throttle.Pass("splash", 1.0));
            Assert.IsFalse(throttle.Pass("splash", 1.05));
            Assert.IsTrue(throttle.Pass("splash", 2.0));
        }

        [Test]
        public void AnimalsCallInTheirOwnHours()
        {
            HashSet<Calls.Who> Heard(float hour, float water, bool bear)
            {
                var calls = new Calls(5);
                var heard = new HashSet<Calls.Who>();
                for (int i = 0; i < 1200; i++)
                {
                    Calls.Who? who = calls.Tick(1f, hour, water, .8f, bear);
                    if (who.HasValue) heard.Add(who.Value);
                }
                return heard;
            }
            CollectionAssert.AreEquivalent(new[] { Calls.Who.Owl, Calls.Who.Fox }, Heard(23f, 5f, false));
            CollectionAssert.AreEquivalent(new[] { Calls.Who.Songbird, Calls.Who.Duck, Calls.Who.Deer }, Heard(6.5f, 5f, false));
            CollectionAssert.AreEquivalent(new[] { Calls.Who.Bear }, Heard(13f, 80f, true));
        }
    }
}
