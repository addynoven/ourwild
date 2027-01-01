using NUnit.Framework;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public sealed class PcLookTests
    {
        [TestCase(RuntimePlatform.LinuxPlayer, Picture.Auto, false, true)]
        [TestCase(RuntimePlatform.WindowsPlayer, Picture.Fine, false, true)]
        [TestCase(RuntimePlatform.LinuxPlayer, Picture.Light, false, false)]
        [TestCase(RuntimePlatform.WindowsPlayer, Picture.Auto, true, false)]
        [TestCase(RuntimePlatform.Android, Picture.Fine, false, false)]
        [TestCase(RuntimePlatform.WebGLPlayer, Picture.Fine, false, false)]
        [TestCase(RuntimePlatform.OSXPlayer, Picture.Auto, false, false)]
        public void ThePcLookIsOnlyForWindowsAndLinux(RuntimePlatform platform, Picture picture, bool oldLook, bool on) =>
            Assert.AreEqual(on, PcLook.Wanted(platform, picture, oldLook));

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
