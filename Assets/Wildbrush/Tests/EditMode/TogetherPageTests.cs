using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class TogetherPageTests
    {
        [Test]
        public void EveryPhaseHasItsView()
        {
            Assert.AreEqual(TogetherView.Form, TogetherPageRules.View(null, false, false, false));
            Assert.AreEqual(TogetherView.Start, TogetherPageRules.View(null, false, false, true));
            Assert.AreEqual(TogetherView.Looking, TogetherPageRules.View(TogetherPhase.Connecting, false, false, false));
            Assert.AreEqual(TogetherView.NoLine, TogetherPageRules.View(TogetherPhase.Connecting, false, true, false));
            Assert.AreEqual(TogetherView.Coming, TogetherPageRules.View(TogetherPhase.Loading, false, false, false));
            Assert.AreEqual(TogetherView.NoLine, TogetherPageRules.View(TogetherPhase.Loading, false, true, false));
            Assert.AreEqual(TogetherView.Visiting, TogetherPageRules.View(TogetherPhase.Playing, false, true, true));
            Assert.AreEqual(TogetherView.Looking, TogetherPageRules.View(TogetherPhase.Connecting, true, false, true));
            Assert.AreEqual(TogetherView.Room, TogetherPageRules.View(TogetherPhase.Playing, true, true, true));
            Assert.AreEqual(TogetherView.Start, TogetherPageRules.View(TogetherPhase.Over, true, false, true));
            Assert.AreEqual(TogetherView.Form, TogetherPageRules.View(TogetherPhase.Over, false, false, false));
        }

        [Test]
        public void FromEveryViewOneGetsBack()
        {
            foreach (TogetherView view in (TogetherView[])Enum.GetValues(typeof(TogetherView)))
            {
                var buttons = new List<TogetherButton>(TogetherPageRules.Buttons(view));
                Assert.IsTrue(buttons.Contains(TogetherButton.Back) || buttons.Contains(TogetherButton.Cancel), view.ToString());
            }
            Assert.AreEqual(TogetherButton.Join, TogetherPageRules.Buttons(TogetherView.Form)[0]);
            Assert.AreEqual(TogetherButton.Open, TogetherPageRules.Buttons(TogetherView.Start)[0]);
        }

        [Test]
        public void TheStatesArePlainWords()
        {
            Assert.AreEqual("The valley is coming: 40 %", TogetherPageRules.Said(TogetherView.Coming, false, .4f));
            Assert.AreEqual("The valley is coming: 100 %", TogetherPageRules.Said(TogetherView.Coming, false, 3f));
            StringAssert.Contains("Trying again", TogetherPageRules.Said(TogetherView.Room, true, 0f));
            Assert.AreEqual("No room has these letters.", TogetherPageRules.Why("code"));
            Assert.AreEqual("That room is full.", TogetherPageRules.Why("full"));
            Assert.AreEqual("The host has left.", TogetherPageRules.Why("host left"));
            Assert.AreEqual("", TogetherPageRules.Why(""));
            Assert.Greater(TogetherPageRules.Why("something new").Length, 0);
        }

        [Test]
        public void OnlyTheServersLettersStayInACode()
        {
            Assert.AreEqual("KFMRT", TogetherPageRules.Code(" kf-mr t "));
            Assert.AreEqual("KFMRT", TogetherPageRules.Code("kfmrtzz"));
            Assert.AreEqual("AB", TogetherPageRules.Code("a1oilb"));
            Assert.AreEqual("", TogetherPageRules.Code(null));
        }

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
            CollectionAssert.AreEqual(new[] { TitleWord.NewAdventure, TitleWord.JoinFriend, TitleWord.BuildWorld, TitleWord.Leave }, TitleRules.Words(false, true));
            Assert.AreEqual(5, TitleRules.Words(true, true).Count);
            Assert.AreEqual(TitleWord.GoOn, TitleRules.Words(true, true)[0]);
            Assert.AreEqual("Join a friend", TitleRules.Text(TitleWord.JoinFriend));
        }

        [Test]
        public void TheWireCountsWhatHasComeOfTheValley()
        {
            var table = new FakeWire();
            var wire = new TogetherPageWire(table);
            Assert.AreEqual(0f, wire.Share);
            table.Put(TogetherMessages.Welcome(new TogetherWelcome { Version = 1, Length = 10, Bag = new byte[0] }));
            table.Put(TogetherMessages.Piece(new byte[10], 0, 4));
            while (wire.Take(out _, out _)) { }
            Assert.AreEqual(.4f, wire.Share, 1e-5f);

            table.State = WireState.Lost;
            Assert.IsTrue(wire.Offline);
            wire.Open("x");
            table.State = WireState.Opening;
            Assert.IsTrue(wire.Offline, "still no line while trying again");
            table.State = WireState.Open;
            Assert.IsFalse(wire.Offline);
        }

        private sealed class FakeWire : IWire
        {
            private readonly Queue<byte[]> waiting = new Queue<byte[]>();
            public WireState State { get; set; }

            /// <summary>As from the host.</summary>
            public void Put(byte[] payload)
            {
                var frame = new byte[payload.Length + 1];
                payload.CopyTo(frame, 1);
                waiting.Enqueue(frame);
            }

            public void Open(string address) { }
            public void Send(string text) { }
            public void Send(ArraySegment<byte> bytes) { }
            public void Dispose() { }

            public bool Take(out string text, out byte[] bytes)
            {
                text = null;
                bytes = waiting.Count > 0 ? waiting.Dequeue() : null;
                return bytes != null;
            }
        }
    }
}
