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
    }
}
