using System;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>
    /// Faults the players made of code came upon, shown without a server. Marked Explicit while they are not mended:
    /// tools/check.sh --only AFriendWhoLeftWhileTheHostWasAwayIsForgotten
    /// </summary>
    public sealed class TogetherRealFaults
    {
        [Test, Explicit("fault: TogetherSession keeps who left while its line was down")]
        public void AFriendWhoLeftWhileTheHostWasAwayIsForgotten()
        {
            var table = new Table();
            AdventureState state = AdventureState.Begin("x");
            TableWire line = table.Wire();
            TogetherSession host = TogetherSession.Start(line, "", "Ana", new string('a', 32), state, null, null);
            host.Update(.1f);
            TogetherSession ben = TogetherSession.Join(table.Wire(), "", host.Code, "Ben", new string('b', 32));
            ben.Update(.1f);
            host.Update(.1f);
            Assert.That(host.Friends.Count, Is.EqualTo(1), "Ben is in");

            line.Cut();
            ben.Leave(); // the server's "left" finds no host to tell
            for (int i = 0; i < 40; i++) host.Update(.1f);

            Assert.That(host.Phase, Is.EqualTo(TogetherPhase.Playing), "the host is back");
            // "in" lists who has a place; who is not on the list is gone.
            Assert.That(host.Friends, Is.Empty);
        }

        /// <summary>As <see cref="SocketWire"/> when the line breaks: lost, and what had arrived can still be taken.</summary>
        private sealed class Breaking : IWire
        {
            private readonly TableWire inner;
            public bool Broken;

            public Breaking(TableWire inner) => this.inner = inner;

            public WireState State => Broken ? WireState.Lost : inner.State;
            public void Open(string address)
            {
                if (!Broken) inner.Open(address);
            }

            public void Send(string text)
            {
                if (!Broken) inner.Send(text);
            }

            public void Send(ArraySegment<byte> bytes)
            {
                if (!Broken) inner.Send(bytes);
            }

            public bool Take(out string text, out byte[] bytes) => inner.Take(out text, out bytes);
            public void Dispose() => inner.Dispose();
        }

        [Test, Explicit("fault: news read after the line broke overwrites what was just done")]
        public void WhatAGuestDidJustBeforeTheLineBrokeIsKept()
        {
            var table = new Table();
            AdventureState state = AdventureState.Begin("x");
            byte[] world = null;
            TogetherSession host = TogetherSession.Start(table.Wire(), "", "Ana", new string('a', 32), state, null,
                () => System.Threading.Tasks.Task.FromResult(world = state.Write()));
            host.Update(.1f);
            var line = new Breaking(table.Wire());
            TogetherSession ben = TogetherSession.Join(line, "", host.Code, "Ben", new string('b', 32));
            for (int i = 0; i < 10; i++)
            {
                ben.Update(.1f);
                host.Update(.1f);
            }
            ben.Bind(AdventureState.Read(ben.World));
            host.Update(.1f);

            state.Store.Add("stone", 1);
            host.Update(.3f); // the news is on its way to Ben
            ben.State.Numbers["did.saw"] = 1; // done since his last look
            line.Broken = true;
            ben.Update(.01f);

            Assert.That(ben.State.Store.Count("stone"), Is.EqualTo(1), "the news was read");
            Assert.That(ben.State.Number("did.saw"), Is.EqualTo(1), "and his deed is still there");
        }

        [Test, Explicit("fault: a wish carries how many play now, not how many the card was paid for")]
        public void ACardPaidTwiceComesBackInFullWhenSomebodyJustLeft()
        {
            var table = new Table();
            UpgradeCard card = Book.Cards[0];
            AdventureState state = AdventureState.Begin("x");
            state.Known.Add(card.Behind);
            foreach (Need need in card.Needs) state.Store.Add(need.Item, 60);
            TogetherSession host = TogetherSession.Start(table.Wire(), "", "Ana", new string('a', 32), state, null,
                () => System.Threading.Tasks.Task.FromResult(state.Write()));
            host.Update(.1f);
            var all = new System.Collections.Generic.List<TogetherSession> { host };
            void Run()
            {
                for (int i = 0; i < 20; i++)
                    foreach (TogetherSession one in all)
                        one.Update(.1f);
            }
            foreach (char key in "bc")
            {
                TogetherSession guest = TogetherSession.Join(table.Wire(), "", host.Code, "Guest " + key, new string(key, 32));
                all.Add(guest);
                Run();
                guest.Bind(AdventureState.Read(guest.World));
                Run();
            }
            TogetherSession ben = all[1], cleo = all[2];

            // Ana and Ben build it at the same moment, for three; then Cleo goes before Ben's next look.
            Assert.That(state.Build(state.Me, card));
            Assert.That(ben.State.Build(ben.State.Me, card));
            cleo.Leave();
            all.Remove(cleo);
            ben.Update(.3f);
            Run();

            foreach (Need need in card.Needs)
                Assert.That(state.Store.Count(need.Item) + ben.State.Me.Bag.Count(need.Item),
                    Is.EqualTo(60 - AdventureState.Cost(need, 3)), need.Item + " paid once");
        }

        [Test, Explicit("limit: the server keeps nothing for a host who is away")]
        public void WhatALeaverDidWhileTheHostWasAwayArrives()
        {
            var table = new Table();
            AdventureState state = AdventureState.Begin("x");
            TableWire line = table.Wire();
            TogetherSession host = TogetherSession.Start(line, "", "Ana", new string('a', 32), state, null,
                () => System.Threading.Tasks.Task.FromResult(state.Write()));
            host.Update(.1f);
            TogetherSession ben = TogetherSession.Join(table.Wire(), "", host.Code, "Ben", new string('b', 32));
            for (int i = 0; i < 10; i++)
            {
                ben.Update(.1f);
                host.Update(.1f);
            }
            ben.Bind(AdventureState.Read(ben.World));
            host.Update(.1f);

            line.Cut();
            ben.State.Numbers["did.saw"] = 1;
            ben.Leave();
            for (int i = 0; i < 40; i++) host.Update(.1f);

            Assert.That(state.Number("did.saw"), Is.EqualTo(1));
        }

        /// <summary>A slow way up: while <see cref="Hold"/>, what is sent between games waits for <see cref="Release"/>.</summary>
        private sealed class Slow : IWire
        {
            public readonly TableWire Inner;
            public bool Hold;
            private readonly System.Collections.Generic.List<byte[]> held = new System.Collections.Generic.List<byte[]>();

            public Slow(TableWire inner) => Inner = inner;

            public WireState State => Inner.State;
            public void Open(string address) => Inner.Open(address);
            public void Send(string text) => Inner.Send(text);
            public void Send(ArraySegment<byte> bytes)
            {
                if (!Hold) Inner.Send(bytes);
                else held.Add(new System.Collections.Generic.List<byte>(bytes).ToArray());
            }

            /// <summary>The oldest held message of this kind goes now; byte 0 is for whom.</summary>
            public void Release(TogetherKind kind)
            {
                int at = held.FindIndex(frame => frame[1] == (byte)kind);
                Assert.That(at, Is.GreaterThanOrEqualTo(0), "no " + kind + " was sent");
                Inner.Send(new ArraySegment<byte>(held[at]));
                held.RemoveAt(at);
            }
            public bool Take(out string text, out byte[] bytes) => Inner.Take(out text, out bytes);
            public void Dispose() => Inner.Dispose();
        }

        [Test, Explicit("fault: a guest who asked twice takes the first answer, the host counts from the second")]
        public void AGuestWhoAskedTwiceMissesNothing()
        {
            var table = new Table();
            AdventureState state = AdventureState.Begin("x");
            TableWire line = table.Wire();
            TogetherSession host = TogetherSession.Start(line, "", "Ana", new string('a', 32), state, null,
                () => System.Threading.Tasks.Task.FromResult(state.Write()));
            host.Update(.1f);
            var slow = new Slow(table.Wire());
            TogetherSession ben = TogetherSession.Join(slow, "", host.Code, "Ben", new string('b', 32));
            void Run(TogetherSession one)
            {
                for (int i = 0; i < 20; i++) one.Update(.1f);
            }
            Run(ben);
            Run(host);
            Run(ben);
            ben.Bind(AdventureState.Read(ben.World));
            Run(host);

            // Both lines break; Ben is back first and asks, the host is back before the question arrives.
            line.Cut();
            slow.Inner.Cut();
            slow.Hold = true;
            ben.Update(1.1f);
            ben.Update(.1f); // "in": asks
            Run(host);
            ben.Update(.1f); // "came": asks again
            slow.Release(TogetherKind.Hello); // the first question
            Run(host);
            Run(ben); // takes the answer and says ready
            state.Store.Add("resin", 3);
            Run(host);
            slow.Release(TogetherKind.Hello); // the second question
            Run(host);
            slow.Hold = false;
            slow.Release(TogetherKind.Ready);
            Run(host);
            Run(ben);

            Assert.That(ben.State.Store.Count("resin"), Is.EqualTo(3));
        }
    }
}
