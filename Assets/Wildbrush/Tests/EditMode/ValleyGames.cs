using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>The server's HTTP side, without Unity.</summary>
    public sealed class HttpStore : IStore
    {
        private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        private readonly string server, key;

        public HttpStore(string server, string key)
        {
            this.server = server;
            this.key = key;
        }

        public async Task<StoreAnswer> Ask(string method, string path, byte[] body)
        {
            try
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), server + path);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                if (body != null) request.Content = new ByteArrayContent(body);
                using HttpResponseMessage answer = await client.SendAsync(request).ConfigureAwait(false);
                return new StoreAnswer { Status = (int)answer.StatusCode, Body = await answer.Content.ReadAsByteArrayAsync().ConfigureAwait(false) };
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
            {
                return new StoreAnswer();
            }
        }
    }

    /// <summary>A valley on a <see cref="Table"/> and up to four games of code in it.</summary>
    public sealed class ValleyGames : IDisposable
    {
        public const float Step = .05f;
        /// <summary>One kind of thing each, so that no two ever want the last one and every piece can be counted.</summary>
        public static readonly string[] Items = { "resin", "reed", "moss", "feather" };

        public sealed class Game : IShares
        {
            public int Slot;
            public string Name, Key;
            public ValleyFiles Files;
            public TogetherSession Session;
            public IWire Wire;
            public void Cut()
            {
                if (Wire is TableWire table) table.Cut();
                else ((SocketWire)Wire).Cut();
            }
            /// <summary>Its line stays open, but it does not run.</summary>
            public bool Silent;
            public float Longest;
            public readonly HashSet<int> Picked = new HashSet<int>();
            private SharedThings shared;
            /// <summary>The beds and fires of this world.</summary>
            public CraftData Craft = new CraftData();

            public void Join()
            {
                shared?.Dispose();
                shared = new SharedThings(Session, this, new CraftShares(Craft, () => 1));
            }

            public AdventureState State => Session?.State;
            public bool Playing => Session != null && Session.Phase == TogetherPhase.Playing && !Silent && Wire.State == WireState.Open && !Session.Leaving;

            public void Look(Dictionary<SharedThing, SharedMark> into)
            {
                foreach (int one in Picked) into[new SharedThing(0, one)] = new SharedMark(1);
            }

            public void Set(in SharedThing thing, SharedMark? now)
            {
                if (now.HasValue) Picked.Add(thing.Number);
                else Picked.Remove(thing.Number);
            }

            public void Take(in SharedThing thing, SharedMark? before, SharedMark? now)
            {
                if (now.HasValue) Picked.Add(thing.Number);
            }

            public void Done(bool all) { }

            /// <summary>Plays on without a line: the session runs, nothing arrives.</summary>
            public void Offline(Action deeds, float seconds)
            {
                ((TableWire)Wire).Down = true;
                deeds();
                for (float t = 0; t < seconds; t += Step) Session.Update(Step);
            }

            public ValleySave Snapshot()
            {
                var save = new ValleySave();
                var bytes = new MemoryStream();
                using (var to = new BinaryWriter(bytes))
                    foreach (int one in Picked)
                        to.Write(one);
                save.Blocks["part.picked"] = bytes.ToArray();
                var craft = new MemoryStream();
                using (var to = new BinaryWriter(craft)) Craft.Write(to);
                save.Blocks["part.craft"] = craft.ToArray();
                return save;
            }

            public void Begin()
            {
                shared?.Dispose();
                shared = null;
                Picked.Clear();
                Craft = new CraftData();
            }

            public void Run()
            {
                if (Session == null || Silent) return;
                Session.Update(Step);
                ValleyWorld world = Session.World;
                if (world == null) return;
                Picked.Clear();
                Craft = new CraftData();
                if (world.Save.Blocks.TryGetValue("part.craft", out byte[] fires)) Craft.Read(new BinaryReader(new MemoryStream(fires)));
                if (world.Save.Blocks.TryGetValue("part.picked", out byte[] block))
                    for (var from = new BinaryReader(new MemoryStream(block)); from.BaseStream.Position < from.BaseStream.Length;)
                        Picked.Add(from.ReadInt32());
                AdventureState state = world.Save.State();
                Session.Snapshot = Snapshot;
                Join();
                Session.Bind(state);
            }
        }

        public readonly Table Table = new Table();
        /// <summary>A real server ("127.0.0.1:port") in place of the table, or null.</summary>
        public readonly string Real;
        public readonly byte[] Land = { 1, 2, 3 };

        private IStore Store(string key) => Real == null ? Table.Store(key) : (IStore)new HttpStore("http://" + Real, key);
        private IWire Line() => Real == null ? (IWire)Table.Wire() : new SocketWire();
        private string Address(string code) => (Real == null ? "table" : "ws://" + Real) + "/valley/" + code + "/play";
        public readonly Game[] Players = new Game[4];
        public readonly string Root, Code;
        public float Longest;

        public static string Scratch()
        {
            string under = Directory.Exists("/storage/tmp-wildbrush") ? "/storage/tmp-wildbrush" : Path.GetTempPath();
            return Path.Combine(under, "valley-test-" + Guid.NewGuid().ToString("N"));
        }

        /// <summary>Four players; the first shares an adventure, the others come in.</summary>
        public ValleyGames(Action<AdventureState> setUp = null, string real = null)
        {
            Real = real;
            Root = Scratch();
            for (int i = 0; i < 4; i++)
                Players[i] = new Game { Slot = i, Name = new[] { "Ana", "Ben", "Cleo", "Dan" }[i], Key = new string((char)('a' + i), 32), Files = new ValleyFiles(Path.Combine(Root, "p" + i)) };
            Game first = Players[0];
            IStore store = Store(first.Key);
            Code = (string)WireText.Read(Encoding.UTF8.GetString(store.Ask("POST", "/valley?name=Ana&title=t", null).Result.Body))["code"];
            Assert.That(store.Ask("PUT", "/valley/" + Code + "/land", Land).Result.Status, Is.InRange(200, 299));
            first.Files.PutLand(Code, Land);
            AdventureState state = AdventureState.Begin("x");
            setUp?.Invoke(state);
            first.Wire = Line();
            first.Session = TogetherSession.Share(first.Wire, Address(Code), store, first.Files, Code, first.Name, first.Key, state);
            first.Session.Aside = false;
            first.Session.Snapshot = first.Snapshot;
            // As a game that was already being played: bound at once.
            first.Join();
            Run(1f);
            // One after the other: the slots go by who is heard first, and here each is its player's number.
            for (int i = 1; i < 4; i++)
            {
                Enter(Players[i]);
                for (int n = 0; Real != null && n < 200 && !Players[i].Playing; n++) Run(Step);
            }
            Run(3f);
            Settle();
        }

        public void Enter(Game game)
        {
            game.Begin();
            game.Silent = false;
            game.Wire = Line();
            game.Session = TogetherSession.Enter(game.Wire, Address(Code), Store(game.Key), game.Files, Code, game.Name, game.Key);
            game.Session.Aside = false;
        }

        public void Run(float seconds)
        {
            for (float t = 0; t < seconds; t += Step)
            {
                if (Real == null) Table.Pass(Step);
                else Thread.Sleep((int)(Step * 1000));
                foreach (Game game in Players) game.Run();
            }
        }

        /// <summary>Everybody back and quiet for a while.</summary>
        public void Settle()
        {
            // Who is on the way out (two seconds at most) is out before asking who is missing.
            if (Players.Any(p => p.Session != null && p.Session.Leaving && p.Session.Phase != TogetherPhase.Over)) Run(2.5f);
            foreach (Game game in Players)
            {
                game.Silent = false;
                if (game.Session == null || game.Session.Phase == TogetherPhase.Over) Enter(game);
            }
            if (Real == null)
            {
                Run(40f);
                return;
            }
            // In real time: until all are alike and have been for a moment, half a minute at most.
            for (float t = 0f, alike = 0f; t < 30f && alike < 1.5f; t += .25f)
            {
                Run(.25f);
                alike = Alike() ? alike + .25f : 0f;
            }
        }

        public Game Leader => Players.FirstOrDefault(p => p.Playing && p.Session.IsHost && (Real == null ? Table.LeadOf(Code) == p.Slot : p.Session.Lead == p.Session.Slot));

        private bool Alike() => Players.All(p => p.Playing && p.Session.Open == 0) && Players.Count(p => p.Session.IsHost) == 1
            && Players.All(p => Text(TogetherShared.Of(p.State)) == Text(TogetherShared.Of(Players[0].State))
                && p.Picked.SetEquals(Players[0].Picked) && Text(p.Craft) == Text(Players[0].Craft));

        private static string Text(TogetherShared s) =>
            string.Join(",", s.Store.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value))
            + " | " + string.Join(",", s.Built.OrderBy(x => x, StringComparer.Ordinal))
            + " | " + string.Join(",", s.Known.OrderBy(x => x, StringComparer.Ordinal))
            + " | " + string.Join(",", s.Found.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.count))
            + " | " + string.Join(",", s.Numbers.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value));

        private static string Text(CraftData c) =>
            string.Join(",", c.Beds.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.Seed))
            + " | " + string.Join(",", c.Fires.Where(p => p.Value.Fuel > 0f).Select(p => p.Key).OrderBy(x => x, StringComparer.Ordinal));

        public void AssertSame(string when)
        {
            foreach (Game game in Players)
                Assert.That(game.Playing, when + ": " + game.Name + " plays, " + game.Session?.Phase + " " + game.Session?.Why);
            Assert.That(Players.Count(p => p.Session.IsHost), Is.EqualTo(1), when + ": one leads");
            string first = Text(TogetherShared.Of(Players[0].State));
            when += " [" + string.Join("; ", Players.Select(p => p.Name + (p.Session.IsHost ? "*" : "") + " turn " + p.Session.Turn + " v" + p.Session.Version + " open " + p.Session.Open)) + "]";
            foreach (Game game in Players)
            {
                Assert.That(Text(TogetherShared.Of(game.State)), Is.EqualTo(first), when + ": " + game.Name + "'s state");
                Assert.That(game.Picked, Is.EquivalentTo(Players[0].Picked), when + ": " + game.Name + "'s things of the parts");
                Assert.That(Text(game.Craft), Is.EqualTo(Text(Players[0].Craft)), when + ": " + game.Name + "'s beds and fires");
            }
        }

        public void Dispose()
        {
            foreach (Game game in Players) game.Session?.Dispose();
            try { Directory.Delete(Root, true); }
            catch (IOException) { }
        }
    }
}
