using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Game = Wildbrush.Tests.ValleyGames.Game;

namespace Wildbrush.Tests
{
    /// <summary>
    /// The games against the real server over real sockets and real HTTP. Skipped unless WILDBRUSH_VALLEY says where one
    /// runs: tools/valley-test.sh starts one on 127.0.0.1, runs these and stops it.
    /// </summary>
    public sealed class ValleyRealTests
    {
        private static string Server()
        {
            string at = Environment.GetEnvironmentVariable("WILDBRUSH_VALLEY");
            if (string.IsNullOrEmpty(at)) Assert.Ignore("no server: tools/valley-test.sh");
            return at;
        }

        [Test]
        public void ThirtyChangesOfTheLeadAgainstTheServer([Values(1, 2)] int seed)
        {
            string server = Server();
            var random = new Random(seed);
            UpgradeCard[] cards = ValleyLeadTests.Cards();
            var books = new ValleyLeadTests.Books();
            using var valley = new ValleyGames(state =>
            {
                foreach (UpgradeCard card in cards)
                {
                    if (card.Behind != null) state.Known.Add(card.Behind);
                    foreach (Need need in card.Needs) TogetherRules.PutInStore(state.Store, need.Item, need.Count * 3);
                }
            }, server);
            var counts = new int[ValleyLeadTests.Changes.Length];
            for (int round = 1; round <= 30; round++)
            {
                int what = random.Next(counts.Length);
                counts[what]++;
                ValleyLeadTests.Play(valley, .4f + (float)random.NextDouble(), random, books, cards);
                ValleyLeadTests.Change(valley, random, books, cards, what);
                ValleyLeadTests.Play(valley, .2f + (float)random.NextDouble(), random, books, cards);
                ValleyLeadTests.Check(valley, books, cards, "seed " + seed + ", change " + round + " (" + ValleyLeadTests.Changes[what] + ")");
            }
            File.AppendAllText(Path.Combine(Path.GetDirectoryName(valley.Root), "valley-random.log"),
                "server, seed " + seed + ": " + string.Join(", ", counts.Select((n, i) => n + " " + ValleyLeadTests.Changes[i]))
                + "; made " + books.Made.Sum() + ", picked " + books.Picked.Count + ", built " + books.Built.Count + "\n");
        }

        [Test]
        public void SharingEnteringAndLeavingKeepTheOwnAdventure()
        {
            string server = Server();
            string own = ValleyGames.Scratch() + "-adventure.wild";
            var mine = new byte[5000];
            new Random(5).NextBytes(mine);
            File.WriteAllBytes(own, mine);
            try
            {
                using var valley = new ValleyGames(null, server);
                foreach (Game game in valley.Players)
                    Assert.That(game.Files.Land(valley.Code), Is.EqualTo(valley.Land), game.Name + ": the land over HTTP");
                valley.Players[0].State.Store.Add("resin", 4);
                valley.Settle();
                foreach (Game game in valley.Players) game.Session.Leave();
                valley.Run(4f);
                foreach (Game game in valley.Players) Assert.That(game.Session.Phase, Is.EqualTo(TogetherPhase.Over), game.Name);
                StoreAnswer kept = new HttpStore("http://" + server, valley.Players[0].Key).Ask("GET", "/valley/" + valley.Code + "/state", null).Result;
                Assert.That(kept.Status, Is.EqualTo(200));
                Assert.That(ValleySave.TryUnpack(kept.Body, out ValleySave save));
                Assert.That(save.State().Store.Count("resin"), Is.EqualTo(4), "the state over HTTP");
                Assert.That(File.ReadAllBytes(own), Is.EqualTo(mine));
            }
            finally { File.Delete(own); }
        }
    }
}
