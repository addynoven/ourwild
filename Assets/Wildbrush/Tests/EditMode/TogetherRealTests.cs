#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;

namespace Wildbrush.Tests
{
    /// <summary>
    /// Players made of code against the real play server: tools/together/run.sh. Left out when no server answers at
    /// WILDBRUSH_SERVER. WILDBRUSH_SEED runs those rounds again ("105,111"), WILDBRUSH_ROUNDS says how many, WILDBRUSH_LOG
    /// takes the figures.
    /// </summary>
    public sealed class TogetherRealTests
    {
        private const int AtOnce = 4;

        private static string Asked(string name) => Environment.GetEnvironmentVariable(name) ?? "";

        private static (string host, int port) Server()
        {
            if (!Uri.TryCreate(Asked("WILDBRUSH_SERVER"), UriKind.Absolute, out Uri at)) Assert.Ignore("no WILDBRUSH_SERVER");
            try
            {
                using (new TcpClient(at.Host, at.Port)) { }
            }
            catch (SocketException)
            {
                Assert.Ignore("no server answers at WILDBRUSH_SERVER");
            }
            return (at.Host, at.Port);
        }

        private static void Say(string line)
        {
            string log = Asked("WILDBRUSH_LOG");
            if (log.Length > 0) File.AppendAllText(log, line + "\n");
        }

        /// <summary>A few side by side: the server takes 20 connections from one address.</summary>
        private static void Play(IEnumerable<(int seed, bool unlucky)> evenings, double length)
        {
            (string host, int port) = Server();
            var failed = new List<string>();
            (int seed, bool unlucky)[] all = evenings.ToArray();
            for (int at = 0; at < all.Length; at += AtOnce)
            {
                TogetherRealRound[] rounds = all.Skip(at).Take(AtOnce)
                    .Select(e => new TogetherRealRound(host, port, e.seed, e.unlucky, length)).ToArray();
                try
                {
                    while (rounds.Any(r => !r.Done))
                    {
                        foreach (TogetherRealRound round in rounds) round.Step();
                        Thread.Sleep(16);
                    }
                }
                finally
                {
                    foreach (TogetherRealRound round in rounds) round.Dispose();
                }
                foreach (TogetherRealRound round in rounds)
                {
                    Say(round.Report);
                    if (round.Failure != null) failed.Add(round.Report);
                }
            }
            Assert.That(failed, Is.Empty, string.Join("\n", failed));
        }

        [Test]
        public void ACalmEvening() => Play(new[] { (1, false) }, 60);

        [Test]
        public void AnEveningOnAnUnluckyNet() => Play(new[] { (2, true) }, 60);

        [Test]
        public void ManyEvenings()
        {
            int rounds = int.TryParse(Asked("WILDBRUSH_ROUNDS"), out int r) ? r : 20;
            string again = Asked("WILDBRUSH_SEED");
            IEnumerable<int> seeds = again.Length > 0 ? again.Split(',').Select(int.Parse) : Enumerable.Range(101, rounds);
            // Odd seeds have the unlucky net.
            Play(seeds.Select(s => (s, s % 2 == 1)), 26);
        }

        [Test]
        public void TheBooksSeeWhatIsLostOrDoubled()
        {
            var books = new TogetherRealBooks();
            books.Made("wood", 30);
            books.Made(TogetherRealBooks.Contested, 1);
            books.Paid("kitchen_1", new Dictionary<string, int> { { "wood", 12 } });
            books.Paid("kitchen_1", new Dictionary<string, int> { { "wood", 18 } });
            Dictionary<string, int> There(int wood, int crystals) =>
                new Dictionary<string, int> { { "wood", wood }, { TogetherRealBooks.Contested, crystals } };
            Assert.That(books.Check(There(18, 1)), Is.Null, "one paid");
            Assert.That(books.Check(There(12, 2)), Is.Null, "the other paid; the last one taken twice");
            Assert.That(books.Check(There(0, 1)), Does.Contain("wood lost"), "both paid");
            Assert.That(books.Check(There(30, 1)), Does.Contain("wood doubled"), "nobody paid");
            Assert.That(books.Check(There(18, 0)), Does.Contain("crystal lost"));
        }
    }
}
#endif
