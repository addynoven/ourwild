using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The map page for fingers: a phone on its side, in canvas pixels at 1.5 to a page pixel.</summary>
    public sealed class TouchMapTests
    {
        [TestCase(870f, 400f)]
        [TestCase(870f, 360f)]
        [TestCase(720f, 360f)]
        public void EveryButtonIsBigEnoughWholeAndClear(float wide, float high)
        {
            const float ratio = 1.5f;
            MapLayout page = MapLayout.Of(wide * ratio, high * ratio, false, true);
            var all = new List<PageRect> { page.Undo, page.Redo, page.NewWorld, page.Explore };
            foreach ((MapTool _, string _, string _, PageRect at) in page.Tools) all.Add(at);
            float least = 34f * ratio * (wide < 800f ? .9f : 1f);
            for (int i = 0; i < all.Count; i++)
            {
                PageRect a = all[i];
                Assert.That(a.W, Is.GreaterThanOrEqualTo(least), "button " + i + " wide");
                Assert.That(a.H, Is.GreaterThanOrEqualTo(least), "button " + i + " high");
                Assert.That(a.X >= 0f && a.Y >= 0f && a.X + a.W <= wide * ratio && a.Y + a.H <= high * ratio, "button " + i + " cut");
                Assert.That(!Meet(a, page.Sheet), "button " + i + " on the sheet");
                for (int j = i + 1; j < all.Count; j++) Assert.That(!Meet(a, all[j]), "buttons " + i + " and " + j);
            }
        }

        [Test]
        public void TheFullSizeOfAPhoneGivesFingerRoom()
        {
            MapLayout page = MapLayout.Of(870f, 400f, false, true);
            foreach ((MapTool _, string _, string _, PageRect at) in page.Tools) Assert.That(at.W >= 44f && at.H >= 44f);
            Assert.That(page.Undo.H >= 44f && page.Explore.H >= 44f && page.NewWorld.H >= 44f);
        }

        private static bool Meet(PageRect a, PageRect b) => a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;
    }
}
