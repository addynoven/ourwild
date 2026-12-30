using System.Linq;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class NoSeaTests
    {
        [TestCase("no sea")]
        [TestCase("without sea")]
        [TestCase("only land")]
        [TestCase("just land")]
        [TestCase("inland")]
        public void AWorldOfLandHasNoSea(string words)
        {
            foreach (string sentence in new[]
            {
                words, "a foggy " + words + " with a cabin", words + " with a lake and a river", "a valley " + words,
                "autumn " + words + " with rocks", words + " and many trees", "mountains " + words
            })
            {
                WorldWords.Reading read = WorldWords.Read(sentence);
                Assert.That(read.Understood.Any(u => u.EndsWith(": no sea")), Is.True, sentence);
                Assert.That(read.Code.Kind, Is.Not.EqualTo(WorldKind.Coast).And.Not.EqualTo(WorldKind.Island), sentence);
                Assert.That(WorldCode.TryParse(read.Code.ToString(), out WorldCode typed), Is.True, sentence);
                Assert.That(typed, Is.EqualTo(read.Code), sentence);
                Assert.That(read.Code.ToString().Length, Is.LessThan(WorldData.LongestMadeFrom), sentence);
                WorldCode code = read.Code;
                // Several seeds of the same wishes.
                foreach (int seed in new[] { code.Seed, 1, 77, 4711 })
                {
                    code.Seed = seed;
                    Made made = WorldMaker.Build(code);
                    Assert.That(made.World.Maps[(int)Layer.Sea].All(v => v == 0), Is.True, $"sea in '{sentence}' seed {seed}");
                    Assert.That(made.Lighthouse, Is.False, $"lighthouse in '{sentence}' seed {seed}");
                    Assert.That(made.Kind, Is.Not.EqualTo(WorldKind.Coast).And.Not.EqualTo(WorldKind.Island), sentence);
                }
            }
        }

        [Test]
        public void OnlyLandStillHasItsLakesAndRivers()
        {
            WorldCode code = WorldWords.Read("only land with many lakes and a river").Code;
            Assert.That(WorldMaker.Make(code).Maps[(int)Layer.Water].Any(v => v > 0), Is.True);
        }

        [Test]
        public void ALighthouseAskedForStandsWithoutASea()
        {
            WorldCode code = WorldWords.Read("inland with a lake and a lighthouse").Code;
            Made made = WorldMaker.Build(code);
            Assert.That(made.World.Maps[(int)Layer.Sea].All(v => v == 0), Is.True);
            Assert.That(made.Lighthouse, Is.True);
        }

        [TestCase("an island without sea", "without sea")]
        [TestCase("islands, no sea", "no sea")]
        [TestCase("only land, an island", "only land")]
        public void AnIslandKeepsItsSea(string sentence, string unused)
        {
            WorldWords.Reading read = WorldWords.Read(sentence);
            Assert.That(read.Code.Kind, Is.EqualTo(WorldKind.Island));
            Assert.That(read.Unused, Does.Contain(unused));
            Assert.That(read.Understood.Any(u => u.EndsWith(": no sea")), Is.False);
        }

        /// <summary>Taken from the maker before "no sea" was understood.</summary>
        [Test]
        public void OtherSentencesAndCodesAreAsBefore()
        {
            foreach ((string sentence, string code) in Before)
                Assert.That(WorldWords.Read(sentence).Code.ToString(), Is.EqualTo(code), sentence);
        }

        private static readonly (string, string)[] Before =
        {
            ("a foggy island with a lake", "moon-ginger-4697-fell-apple"),
            ("a valley with a river and a cabin", "inlet-beech-4989-acorn-flax-boat"),
            ("the coast in winter", "paddle-gull-4188-amber"),
            ("mountains with many trees and a lighthouse in the north", "foam-lamp-3430-ivy-alder-bloom-quill"),
            ("rocks and flowers by the sea in the west", "ivy-farm-1489-acorn-mole-cottage-grass-bay")
        };
    }
}
