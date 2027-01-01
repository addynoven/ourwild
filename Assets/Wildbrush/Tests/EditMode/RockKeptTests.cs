using NUnit.Framework;
using Wildbrush.Land;

namespace Wildbrush.Tests
{
    public sealed class RockKeptTests
    {
        [Test]
        public void RockBegunInALargerWorldIsLetGo()
        {
            var held = new object();
            var larger = new object[16];
            larger[12] = held;
            Assert.IsTrue(RockKept.Same(larger, 12, held));
            Assert.IsFalse(RockKept.Same(new object[4], 12, held), "the next world is smaller");
            Assert.IsFalse(RockKept.Same(new object[0], 0, held), "between two worlds");
            Assert.IsFalse(RockKept.Same(new object[16], 12, held), "the same size, another patch");
        }
    }
}
