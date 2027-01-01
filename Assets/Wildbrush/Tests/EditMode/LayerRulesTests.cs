using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class LayerRulesTests
    {
        [Test]
        public void CutsLieInTheGaps()
        {
            // Four groups of things with nothing between them.
            var distance = new float[40000];
            float[] groups = { 2f, 10f, 50f, 300f };
            for (int i = 0; i < distance.Length; i++) distance[i] = groups[i / 10000] * (1f + i % 100 * .001f);
            float[] cuts = LayerRules.Cuts(distance);
            Assert.AreEqual(3, cuts.Length);
            for (int i = 0; i < 3; i++)
            {
                Assert.Greater(cuts[i], groups[i] * 1.1f);
                Assert.Less(cuts[i], groups[i + 1]);
            }
        }

        [Test]
        public void EvenGroundStillGivesFourLayers()
        {
            var distance = Enumerable.Range(0, 40000).Select(i => 1f + i * .01f).ToArray();
            Assert.GreaterOrEqual(LayerRules.Cuts(distance).Length, 2);
            Assert.IsEmpty(LayerRules.Cuts(Enumerable.Repeat(LayerRules.Sky, 5000).ToArray()));
        }

        [Test]
        public void TheStackGivesThePictureAgain()
        {
            // A near red post before a far green wall, under a blue sky: 4 by 4, drawn at double size.
            var red = new Color32(200, 0, 0, 255);
            var green = new Color32(0, 200, 0, 255);
            var blue = new Color32(0, 0, 200, 255);
            const int size = 8;
            var full = new Color32[size * size];
            var far = new Color32[size * size];
            var sky = new Color32[size * size];
            var near = new float[size * size];
            var behind = new float[size * size];
            var none = new float[size * size];
            for (int i = 0; i < full.Length; i++)
            {
                bool post = i % size >= 2 && i % size < 4, wall = i / size < 4;
                near[i] = post ? 2f : wall ? 20f : LayerRules.Sky;
                behind[i] = wall ? 20f : LayerRules.Sky;
                none[i] = LayerRules.Sky;
                full[i] = post ? red : wall ? green : blue;
                far[i] = wall ? green : blue;
                sky[i] = blue;
            }
            Color32[] stack = LayerRules.Layer(full, near, sky, none, size, size, LayerRules.Sky, LayerRules.Sky, true);
            Assert.IsTrue(stack.All(c => c.a == 255));
            Color32[] wallLayer = LayerRules.Layer(full, near, far, behind, size, size, 10f, LayerRules.Sky, false);
            // Behind the post the wall is there too.
            Assert.AreEqual(255, wallLayer[1].a);
            Assert.AreEqual(200, wallLayer[1].g);
            Assert.AreEqual(0, wallLayer[3 * 4].a);
            LayerRules.Over(stack, wallLayer);
            LayerRules.Over(stack, LayerRules.Layer(full, near, full, near, size, size, 0f, 10f, false));
            LayerRules.Differ(stack, LayerRules.Half(full, size, size), out int most, out _);
            Assert.AreEqual(0, most);
        }

        [Test]
        public void CutsByThingsPartTheTreesAndKeepOffTheTrunks()
        {
            var standing = Enumerable.Range(0, 30000).Select(i => 15f + i * .004f).ToArray();
            float[] trunks = { 15f, 27f, 30f, 55f };
            float[] cuts = LayerRules.CutsByThings(standing, trunks);
            Assert.GreaterOrEqual(cuts.Length, 3);
            Assert.Less(cuts[0], 15.5f);
            for (int i = 1; i < cuts.Length; i++) Assert.Greater(cuts[i], cuts[i - 1] * 1.2f);
            foreach (float cut in cuts)
                foreach (float trunk in trunks) Assert.Greater(Mathf.Abs(cut - trunk), 1f);
            Assert.IsEmpty(LayerRules.CutsByThings(new float[10], trunks));
        }

        [Test]
        public void BurntOutIsFlatPaleAndNear()
        {
            const int size = 40;
            var yellow = Enumerable.Repeat(new Color32(255, 235, 150, 255), size * size).ToArray();
            var near = Enumerable.Repeat(5f, size * size).ToArray();
            Assert.AreEqual(1f, LayerRules.Burnt(yellow, near, size, size));
            // The sky may be white.
            Assert.AreEqual(0f, LayerRules.Burnt(yellow, Enumerable.Repeat(LayerRules.Sky, size * size).ToArray(), size, size));
            // A flame is bright but not flat.
            var flame = Enumerable.Range(0, size * size).Select(i => new Color32(255, (byte)(i % 2 == 0 ? 235 : 255), 150, 255)).ToArray();
            Assert.Less(LayerRules.Burnt(flame, near, size, size), LayerRules.MostBurnt);
            var orange = Enumerable.Repeat(new Color32(255, 150, 60, 255), size * size).ToArray();
            Assert.AreEqual(0f, LayerRules.Burnt(orange, near, size, size));
        }

        [Test]
        public void TheScrollFindsAHole()
        {
            const int size = 60;
            var grass = Enumerable.Repeat(new Color32(20, 120, 20, 255), size * size).ToArray();
            var pale = Enumerable.Repeat(new Color32(200, 210, 220, 255), size * size).ToArray();
            var holed = (Color32[])grass.Clone();
            for (int i = 0; i < size * 30; i++) holed[i].a = 0;
            var ground = Enumerable.Repeat(true, size * size).ToArray();
            var distance = Enumerable.Repeat(5f, size * size).ToArray();
            float[] from = { LayerRules.Sky, 0f };
            Assert.AreEqual(0, LayerRules.Holes(new[] { pale, grass }, from, grass, distance, ground, size, size, out int looked));
            Assert.Greater(looked, 0);
            Assert.Greater(LayerRules.Holes(new[] { pale, holed }, from, grass, distance, ground, size, size, out _), 0);
            // A patch as large as all the pixels round one: nothing is.
            Assert.AreEqual(0, LayerRules.Holes(new[] { pale, holed }, from, grass, distance, ground, size, size, out _, 26));
            // Grass showing through grass is not seen.
            Assert.AreEqual(0, LayerRules.Holes(new[] { grass, holed }, from, grass, distance, ground, size, size, out _));
        }
    }
}
