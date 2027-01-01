using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class TogetherPageTests
    {
        [Test]
        public void ANameIsSixteenAtMost()
        {
            Assert.AreEqual("Ana", TogetherPageRules.Name("  Ana \n"));
            Assert.AreEqual(16, TogetherPageRules.Name(new string('a', 30)).Length);
            Assert.AreEqual("Ana ", TogetherPageRules.Typed("Ana "), "a space stays while typing");
            Assert.AreEqual("", TogetherPageRules.Name("   "));
            Assert.AreEqual(15, TogetherPageRules.Typed(new string('a', 15) + "\U0001F600").Length);
        }

        [Test]
        public void TheServerIsAWebSocket()
        {
            Assert.IsTrue(TogetherPageRules.Address(TogetherPageRules.Home));
            Assert.IsTrue(TogetherPageRules.Address("wss://example.invalid/play"));
            Assert.IsFalse(TogetherPageRules.Address("http://example.invalid"));
            Assert.IsFalse(TogetherPageRules.Address("play"));
            Assert.AreEqual("ws://10.0.0.2:9/play", TogetherPageRules.Argument(new[] { "game", "-server", "ws://10.0.0.2:9/play" }));
            Assert.IsNull(TogetherPageRules.Argument(new[] { "game", "-server" }));
            Assert.IsNull(TogetherPageRules.Argument(new[] { "-server", "nonsense" }));
        }

        [Test]
        public void TheStartPageKeepsItsWordsAndGainsOne()
        {
            CollectionAssert.AreEqual(new[] { TitleWord.NewAdventure, TitleWord.Friends, TitleWord.BuildWorld, TitleWord.Leave }, TitleRules.Words(false, true));
            Assert.AreEqual(5, TitleRules.Words(true, true).Count);
            Assert.AreEqual(TitleWord.GoOn, TitleRules.Words(true, true)[0]);
            Assert.AreEqual("Play with friends", TitleRules.Text(TitleWord.Friends));
        }
    }
}
