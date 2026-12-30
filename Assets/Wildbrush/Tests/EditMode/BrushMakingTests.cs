using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class BrushMakingTests
    {
        private static BrushRecipe Read(string text)
        {
            var mistakes = new List<string>();
            BrushRecipe recipe = BrushFile.Read(text, mistakes);
            Assert.That(mistakes, Is.Empty);
            return recipe;
        }

        private static WorldData Painted(BrushRecipe recipe)
        {
            var world = new WorldData(7);
            var brush = new Painting(world);
            brush.Begin(Tool.Grow(recipe), 16f, 0f, 0f);
            brush.End();
            return world;
        }

        private static string Grown(WorldData world)
        {
            var plants = new List<Plant>();
            var rocks = new List<Rock>();
            Scatter.Trees(world, -20, -20, 40, plants);
            Scatter.Plants(world, -20, -20, 40, plants);
            Scatter.Grass(world, -20, -20, 40, plants);
            Scatter.Rocks(world, -20, -20, 40, rocks);
            var to = new System.Text.StringBuilder();
            foreach (Plant p in plants) to.Append($"{p.Kind} {p.Look} {p.X:F2} {p.Z:F2} {p.Height:F2};");
            foreach (Rock r in rocks) to.Append($"rock {r.X:F2} {r.Z:F2} {r.Sx:F2};");
            return to.ToString();
        }

        private static string Folder() => Path.Combine(Path.GetTempPath(), "wildbrush-brushes-" + System.Guid.NewGuid());

        [Test]
        public void TheOldBrushesAreWrittenAsBefore()
        {
            foreach (BrushRecipe recipe in BrushRecipe.Shelf)
            {
                string text = BrushFile.Write(recipe);
                Assert.That(text, Does.Not.Contain("tint").And.Not.Contain("after"));
                Assert.That(BrushFile.Write(Read(text)), Is.EqualTo(text));
            }
        }

        [Test]
        public void WeHaveTwelveBrushesThatReadBackAndDiffer()
        {
            Assert.That(OurBrushes.All.Count, Is.EqualTo(12));
            var ids = new HashSet<string>();
            var looks = new HashSet<string>();
            foreach (BrushRecipe recipe in OurBrushes.All)
            {
                string text = BrushFile.Write(recipe);
                Assert.That(BrushFile.Write(Read(text)), Is.EqualTo(text), recipe.Id);
                Assert.That(ids.Add(recipe.Id), recipe.Id);
                Assert.That(looks.Add(Grown(Painted(recipe))), recipe.Id + " looks like another");
            }
        }

        [Test]
        public void TheSlidersComeBackFromARecipe()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                BrushDraft draft = BrushDraft.Surprise(seed);
                draft.Close = seed % 5;
                draft.Tall = seed / 5 % 5;
                draft.Wild = seed / 25 % 5;
                string text = BrushFile.Write(draft.Recipe("my-a"));
                Assert.That(BrushFile.Write(BrushDraft.From(Read(text)).Recipe("my-a")), Is.EqualTo(text), "seed " + seed);
            }
        }

        [Test]
        public void EverySubjectAtEveryStepIsARecipe()
        {
            foreach (Subject subject in (Subject[])System.Enum.GetValues(typeof(Subject)))
            for (int step = 0; step < BrushDraft.Steps; step++)
            {
                var draft = new BrushDraft { Close = step, Tall = step, Wild = step };
                draft.Toggle(subject);
                Read(BrushFile.Write(draft.Recipe("my-a")));
                Assert.That(BrushDraft.From(draft.Recipe("my-a")).Picks[0].Subject, Is.EqualTo(subject));
            }
        }

        [Test]
        public void NoMoreThanFourThings()
        {
            var draft = new BrushDraft();
            foreach (Subject s in new[] { Subject.Pines, Subject.Ferns, Subject.Stones, Subject.Flowers })
                Assert.That(draft.Toggle(s));
            Assert.That(draft.Toggle(Subject.Bushes), Is.False);
            Assert.That(draft.Toggle(Subject.Pines));
            Assert.That(draft.Picks.Count, Is.EqualTo(3));
        }

        [Test]
        public void AWorldKeepsItsBrushWhenTheBrushIsChangedOrDeleted()
        {
            string folder = Folder(), file = folder + ".world";
            try
            {
                var mine = new MyBrushes(folder);
                var draft = new BrushDraft { Name = "Mine" };
                draft.Toggle(Subject.Flowers);
                BrushRecipe first = mine.Save(draft.Recipe(MyBrushes.NewId()));
                WorldData world = Painted(first);
                string before = Grown(world);
                WorldStore.Save(world, file);

                draft.Toggle(Subject.Pines);
                BrushRecipe second = mine.Save(draft.Recipe(MyBrushes.NewId()), first.Id);
                Assert.That(mine.All().Count, Is.EqualTo(1));
                Assert.That(mine.All()[0].Id, Is.EqualTo(second.Id));
                mine.Delete(second.Id);
                Assert.That(mine.All(), Is.Empty);

                WorldData loaded = WorldStore.Load(file);
                Assert.That(loaded.Painted[0].Recipe, Is.Not.Null);
                Assert.That(Grown(loaded), Is.EqualTo(before));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                if (File.Exists(file)) File.Delete(file);
            }
        }

        [Test]
        public void ACopyIsItsOwnBrush()
        {
            string folder = Folder();
            try
            {
                var mine = new MyBrushes(folder);
                BrushRecipe copy = mine.Copy(OurBrushes.All[0]);
                Assert.That(copy.Id, Is.Not.EqualTo(OurBrushes.All[0].Id));
                Assert.That(copy.Name, Is.EqualTo("Birch grove copy"));
                Assert.That(mine.All().Count, Is.EqualTo(1));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void APaintedWorldHasTheBrushsColour()
        {
            if (!BrushColors.ScatterPaints) Assert.Ignore("Scatter does not lay the tints yet: docs/requests/brush-scatter.patch");
            var draft = new BrushDraft();
            draft.Picks.Add(new Pick(Subject.Flowers, 2, BrushTint.Lavender));
            var plants = new List<Plant>();
            Scatter.Plants(Painted(draft.Recipe("my-a")), -10, -10, 20, plants);
            Assert.That(plants.FindAll(p => p.Kind == PlantKind.Flower), Is.Not.Empty.And.All.Matches<Plant>(p => p.B > p.R));
        }

        [Test]
        public void AColourTurnsTheCardAndLeavesGrass()
        {
            var flower = Plant.At(PlantKind.Flower, 0, 0, 0, 0, 1, 1);
            var grass = Plant.At(PlantKind.Grass, 0, 0, 0, 0, 1, 1);
            BrushColors.Paint(ref flower, BrushTint.Lavender);
            BrushColors.Paint(ref grass, BrushTint.Lavender);
            Assert.That(flower.B, Is.GreaterThan(flower.R));
            Assert.That(grass.B, Is.EqualTo(1f));
        }
    }
}
