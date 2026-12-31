using System.Linq;
using NUnit.Framework;
using Wildbrush.Adventure;

namespace Wildbrush.Tests
{
    /// <summary>Who everybody is, as everybody hears it.</summary>
    public sealed class ValleyPersonTests
    {
        private static int Seen(ValleyGames.Game by, ValleyGames.Game of) =>
            by.Session.Friends.Single(f => f.Slot == of.Session.Slot).Person;

        private static void Everybody(ValleyGames valley, string when, params int[] persons)
        {
            foreach (ValleyGames.Game by in valley.Players.Where(p => p.Playing))
            foreach (ValleyGames.Game of in valley.Players.Where(p => p.Playing))
                Assert.That(by == of ? by.Session.Person : Seen(by, of), Is.EqualTo(persons[of.Slot]), when + ": " + of.Name + " as " + by.Name + " sees it");
        }

        [Test]
        public void WhoHasNotSaidIsTheSeat()
        {
            using var valley = new ValleyGames();
            Everybody(valley, "nobody chose", 0, 1, 2, 3);
        }

        [Test]
        public void AChangeWhilePlayingIsSeenWithinASecond()
        {
            using var valley = new ValleyGames();
            foreach (ValleyGames.Game game in valley.Players) game.Session.Person = 3 - game.Slot;
            valley.Run(1f);
            Everybody(valley, "chosen", 3, 2, 1, 0);
            // The leader and a guest, one of them to what another already is.
            valley.Players[0].Session.Person = 1;
            valley.Players[2].Session.Person = 2;
            valley.Run(1f);
            Everybody(valley, "changed", 1, 2, 2, 0);
        }

        [Test]
        public void WhoComesLaterHearsAllAndIsHeard()
        {
            using var valley = new ValleyGames();
            ValleyGames.Game cleo = valley.Players[2];
            cleo.Session.Leave();
            valley.Run(3f);
            foreach (ValleyGames.Game game in valley.Players)
                if (game != cleo)
                    game.Session.Person = 2;
            valley.Run(1f);
            valley.Enter(cleo);
            // As the game does it: before the server has answered.
            cleo.Session.Person = 3;
            valley.Run(10f);
            Everybody(valley, "Cleo came", 2, 2, 3, 2);
        }

        [Test]
        public void WhoIsStillKnownAfterTheLeaderDiesAndComesBack()
        {
            using var valley = new ValleyGames();
            foreach (ValleyGames.Game game in valley.Players) game.Session.Person = 3 - game.Slot;
            valley.Run(1f);
            ValleyGames.Game ana = valley.Players[0];
            ana.Cut();
            ana.Session = null;
            valley.Run(10f);
            Assert.That(valley.Leader, Is.Not.Null);
            Everybody(valley, "Ana is gone", 3, 2, 1, 0);
            valley.Players[1].Session.Person = 0;
            valley.Enter(ana);
            ana.Session.Person = 1;
            valley.Run(20f);
            Everybody(valley, "Ana is back", 1, 0, 1, 0);
        }

        [Test]
        public void ALineThatWasGoneHearsWhatChangedMeanwhile()
        {
            using var valley = new ValleyGames();
            ValleyGames.Game ben = valley.Players[1], cleo = valley.Players[2];
            ben.Offline(() => ben.Session.Person = 3, 2f);
            cleo.Session.Person = 0;
            valley.Run(1f);
            ((Adventure.Play.TableWire)ben.Wire).Down = false;
            valley.Run(20f);
            Everybody(valley, "Ben is back", 0, 3, 0, 3);
        }

        [Test]
        public void OnlyOneOfTheFourIsSaid()
        {
            Assert.That(TogetherMessages.TryAm(TogetherMessages.Am(3), out int person) && person == 3);
            Assert.That(TogetherMessages.TryAm(TogetherMessages.Am(4), out _), Is.False);
            Assert.That(TogetherMessages.TryAm(new[] { (byte)TogetherKind.Am }, out _), Is.False);
        }
    }
}
