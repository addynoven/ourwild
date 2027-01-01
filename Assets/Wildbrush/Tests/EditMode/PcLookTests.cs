using NUnit.Framework;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public sealed class PcLookTests
    {
        // The shader lays a pixel between the two colours of about its brightness.
        [Test]
        public void EveryRowOfTheToneGrowsBrighter()
        {
            foreach (int[] row in new[] { PcTone.Day, PcTone.Evening, PcTone.Night, PcTone.RoomNight })
            {
                Assert.AreEqual(PcTone.Steps, row.Length);
                for (int k = 1; k < row.Length; k++)
                    Assert.Greater(Bright(PcTone.Of(row[k])), Bright(PcTone.Of(row[k - 1])), "row " + row[0] + " step " + k);
            }
        }

        [Test]
        public void TheShaderHoldsEveryStopOfTheRows() => Assert.LessOrEqual(PcRow.Longest(), PcRow.Room);

        private static float Bright(Color c) => .299f * c.r + .587f * c.g + .114f * c.b;
    }
}
