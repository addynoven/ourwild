using System.IO;
using System.Text;
using NUnit.Framework;
using Wildbrush.Core;

namespace Wildbrush.Tests
{
    public sealed class SaveMoveTests
    {
        private string root, old, now;

        [SetUp]
        public void Folders()
        {
            root = Path.Combine(Path.GetTempPath(), "savemove-" + Path.GetRandomFileName());
            old = Path.Combine(root, SaveMove.OldCompany, SaveMove.OldProduct);
            now = Path.Combine(root, SaveMove.NewName, SaveMove.NewName);
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static void Put(string folder, string file, string words)
        {
            string path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, words);
        }

        private string Now(string file) => File.ReadAllText(Path.Combine(now, file));

        [Test]
        public void SavesInTheOldPlaceOnlyAreCopied()
        {
            Put(old, "adventure.wild", "walk");
            Put(old, Path.Combine("cards", "one"), "card");
            Put(old, "Player.log", "log");
            // What the engine writes before anything of the game's runs is no save.
            Put(now, "Player.log", "new log");
            Put(now, "prefs", "new settings");
            int rest = 0;
            Assert.AreEqual(SaveMove.Outcome.Copied, SaveMove.Carry(now, SaveMove.DesktopOld(now), false, () => rest++));
            Assert.AreEqual("walk", Now("adventure.wild"));
            Assert.AreEqual("card", Now(Path.Combine("cards", "one")));
            Assert.AreEqual("new log", Now("Player.log"));
            Assert.AreEqual("walk", File.ReadAllText(Path.Combine(old, "adventure.wild")), "copied, not moved");
            Assert.AreEqual(1, rest);
            // Done once: a save thrown away since does not come back.
            File.Delete(Path.Combine(now, "adventure.wild"));
            Assert.AreEqual(SaveMove.Outcome.Already, SaveMove.Carry(now, old));
            Assert.IsFalse(File.Exists(Path.Combine(now, "adventure.wild")));
        }

        [Test]
        public void SavesInTheNewPlaceOnlyStay()
        {
            Put(now, "adventure.wild", "mine");
            Assert.AreEqual(SaveMove.Outcome.HasOwn, SaveMove.Carry(now, old));
            Assert.AreEqual("mine", Now("adventure.wild"));
        }

        [Test]
        public void WithSavesInBothNothingIsCopied()
        {
            Put(old, "adventure.wild", "old");
            Put(old, "world.wild", "old world");
            Put(now, "adventure.wild", "mine");
            Assert.AreEqual(SaveMove.Outcome.HasOwn, SaveMove.Carry(now, old));
            Assert.AreEqual("mine", Now("adventure.wild"));
            Assert.IsFalse(File.Exists(Path.Combine(now, "world.wild")));
        }

        [Test]
        public void WithSavesInNeitherNothingIsMade()
        {
            Assert.AreEqual(SaveMove.Outcome.Nothing, SaveMove.Carry(now, old));
            Assert.IsFalse(Directory.Exists(now));
        }

        [Test]
        public void ACopyThatBrokeOffIsTakenUpAgain()
        {
            Put(old, "adventure.wild", "walk");
            Put(old, "world.wild", "world");
            Assert.Throws<IOException>(() => SaveMove.Carry(now, old, false, () => throw new IOException("full")));
            Assert.IsFalse(File.Exists(Path.Combine(now, SaveMove.Done)));
            // As if it broke in the middle of the files: one is missing, one has been played on since.
            File.Delete(Path.Combine(now, "world.wild"));
            Put(now, "adventure.wild", "played on");
            Put(now, "world.wild.carrying", "ha");
            Assert.AreEqual(SaveMove.Outcome.Copied, SaveMove.Carry(now, old));
            Assert.AreEqual("world", Now("world.wild"));
            Assert.AreEqual("played on", Now("adventure.wild"), "nothing is written over");
            Assert.IsTrue(File.Exists(Path.Combine(now, SaveMove.Done)));
            Assert.IsFalse(File.Exists(Path.Combine(now, SaveMove.Begun)));
        }

        [Test]
        public void ABrowsersOldFolderIsThatOfTheOldAddress()
        {
            const string page = "https://addynoven.github.io/ourwild/play/?world=lighthouse-bay";
            string here = "/idbfs/" + SaveMove.Md5("https://addynoven.github.io/ourwild/play");
            Assert.AreEqual("/idbfs/" + SaveMove.Md5("https://addynoven.github.io/wildbrush/play"), SaveMove.BrowserOld(here, page));
            Assert.AreEqual("900150983cd24fb0d6963f7d28e17f72", SaveMove.Md5("abc"));
            Assert.IsNull(SaveMove.BrowserOld("/idbfs/something-else", page));
            Assert.IsNull(SaveMove.BrowserOld("/idbfs/" + SaveMove.Md5("http://127.0.0.1:8791"), "http://127.0.0.1:8791/"));
        }

        [Test]
        public void ADesktopsOldFolderLiesBesideTheNewOne()
        {
            Assert.AreEqual(old, SaveMove.DesktopOld(now));
            Assert.IsNull(SaveMove.DesktopOld(Path.Combine(root, "Other", "Game")));
        }

        [Test]
        public void SettingsAreReadFromBothKindsOfFile()
        {
            string xml = "<unity_prefs version_major=\"1\" version_minor=\"1\"><pref name=\"n\" type=\"int\">3</pref>" +
                         "<pref name=\"v\" type=\"float\">0.5</pref><pref name=\"s\" type=\"string\">aGk=</pref></unity_prefs>";
            var read = SaveMove.Prefs(Encoding.UTF8.GetBytes(xml));
            Assert.AreEqual(new object[] { 3, .5f, "hi" }, new[] { read[0].Value, read[1].Value, read[2].Value });

            var binary = new MemoryStream();
            var to = new BinaryWriter(binary);
            to.Write(Encoding.ASCII.GetBytes("UnityPrf"));
            to.Write(0x10000);
            to.Write(0x100000);
            to.Write((byte)1); to.Write((byte)'n'); to.Write((byte)0xFE); to.Write(3);
            to.Write((byte)1); to.Write((byte)'v'); to.Write((byte)0xFD); to.Write(.5f);
            to.Write((byte)1); to.Write((byte)'s'); to.Write((byte)2); to.Write(Encoding.ASCII.GetBytes("hi"));
            to.Write((byte)1); to.Write((byte)'l'); to.Write((byte)0x80); to.Write(200); to.Write(Encoding.ASCII.GetBytes(new string('a', 200)));
            // A file cut short gives what is whole.
            to.Write((byte)9);
            read = SaveMove.Prefs(binary.ToArray());
            Assert.AreEqual(new object[] { 3, .5f, "hi", new string('a', 200) }, new[] { read[0].Value, read[1].Value, read[2].Value, read[3].Value });
            Assert.AreEqual(4, read.Count);
        }
    }
}
