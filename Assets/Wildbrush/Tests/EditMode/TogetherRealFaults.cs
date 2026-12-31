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
    }
}
