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
        public void EveryLookHasTheSameGraphics()
        {
            // The switches do not ask for a look at all: what is drawn is decided by the PC and "Graphics".
            Assert.AreEqual((true, true, true, false), WorldLooks.Switches(true, false));
            Assert.IsFalse(WorldLooks.Dreams(WorldLooks.Classic, true));
            Assert.IsTrue(WorldLooks.Dreams(WorldLooks.Dreamy, true));
        }

        [Test]
        public void LightIsTheSameForEveryLookAndDropsWhatCosts() =>
            Assert.AreEqual((true, false, false, true), WorldLooks.Switches(true, true));

        [Test]
        public void ThePhoneAndTheBrowserGetNothing([Values] bool light)
        {
            Assert.AreEqual((false, false, false, false), WorldLooks.Switches(false, light));
            foreach (WorldLook look in WorldLooks.All)
                Assert.IsFalse(WorldLooks.Dreams(look, false), look.Name);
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
