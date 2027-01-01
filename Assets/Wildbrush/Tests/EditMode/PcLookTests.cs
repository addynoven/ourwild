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
    }
}
