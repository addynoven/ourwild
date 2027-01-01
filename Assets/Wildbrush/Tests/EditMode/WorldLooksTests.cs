using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class WorldLooksTests
    {
        private string path;

        [SetUp]
        public void Make() => path = Path.Combine(Path.GetTempPath(), "wildbrush-look-" + Guid.NewGuid().ToString("N") + ".wild");

        [TearDown]
        public void Drop() => File.Delete(path);

        private WorldData Again(WorldData world)
        {
            WorldStore.Save(world, path);
            return WorldStore.Load(path);
        }

        [TestCase(RuntimePlatform.LinuxPlayer, false, true)]
        [TestCase(RuntimePlatform.WindowsPlayer, false, true)]
        [TestCase(RuntimePlatform.WindowsPlayer, true, false)]
        [TestCase(RuntimePlatform.Android, false, false)]
        [TestCase(RuntimePlatform.WebGLPlayer, false, false)]
        [TestCase(RuntimePlatform.OSXPlayer, false, false)]
        public void OnlyWindowsAndLinuxShowMoreThanClassic(RuntimePlatform platform, bool oldLook, bool able) =>
            Assert.AreEqual(able, WorldLooks.Able(platform, oldLook));

        [Test]
        public void AWorldThatSaysNothingIsClassic()
        {
            var world = new WorldData(7);
            Assert.AreSame(WorldLooks.Classic, WorldLooks.Of(Again(world).Look));
            Assert.AreSame(WorldLooks.Classic, WorldLooks.Of("a look of a later game"));
        }

        [Test]
        public void TheLookIsSavedWithTheWorld([Values(WorldData.SmallSize, WorldData.BigSize)] int size)
        {
            var world = new WorldData(7, size) { Look = WorldLooks.Dreamy.Id };
            Assert.AreSame(WorldLooks.Dreamy, WorldLooks.Of(Again(world).Look));
            world.Look = WorldLooks.Classic.Id;
            Assert.IsFalse(world.Blocks.ContainsKey(WorldData.LookBlock));
        }

        [Test]
        public void TheLandSentToAFriendHasTheLookAndTheHostKeepsIt()
        {
            var host = new WorldData(7, WorldData.BigSize) { Look = WorldLooks.Dreamy.Id };
            host.Blocks["part.made up"] = new byte[] { 1 };
            // The land alone, as a valley sends it.
            WorldData land = host.Beside();
            land.ForgetBlocks();
            WorldData came = Again(land);
            Assert.AreEqual(WorldLooks.Dreamy.Id, came.Look);
            Assert.AreEqual(1, came.Blocks.Count);
            Assert.AreEqual(2, host.Blocks.Count, "the host's own world stays as it was");
        }

        [Test]
        public void ClassicToDreamyAndBackLeavesTheSwitchesRight()
        {
            var off = (false, false, false, false);
            Assert.AreEqual(off, WorldLooks.Switches(WorldLooks.Classic, true, false));
            Assert.AreEqual((true, true, true, false), WorldLooks.Switches(WorldLooks.Dreamy, true, false));
            Assert.AreEqual(off, WorldLooks.Switches(WorldLooks.Classic, true, false));
        }

        [Test]
        public void LightKeepsTheLightAndDropsWhatCosts()
        {
            Assert.AreEqual((true, false, true, true), WorldLooks.Switches(WorldLooks.Dreamy, true, true));
            Assert.AreEqual((false, false, false, false), WorldLooks.Switches(WorldLooks.Classic, true, true));
        }

        [Test]
        public void WhereOnlyClassicCanBeShownEveryWorldIsClassic()
        {
            foreach (WorldLook look in WorldLooks.All)
                Assert.AreEqual((false, false, false, false), WorldLooks.Switches(look, false, false), look.Name);
        }

        [Test]
        public void EveryLookHasItsOwnNameAndItsCardsPicture()
        {
            foreach (WorldLook look in WorldLooks.All)
            {
                Assert.AreSame(look, WorldLooks.Of(look.Id));
                Assert.IsTrue(File.Exists("Assets/Wildbrush/Features/Adventure/Play/Start/Resources/Looks/" + look.Card + ".jpg"), look.Name);
            }
        }
    }
}
