using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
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
            public TableWire Wire;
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
        public readonly Game[] Players = new Game[4];
        public readonly string Root, Code;
        public float Longest;

        public static string Scratch()
        {
            string under = Directory.Exists("/storage/tmp-wildbrush") ? "/storage/tmp-wildbrush" : Path.GetTempPath();
            return Path.Combine(under, "valley-test-" + Guid.NewGuid().ToString("N"));
        }

        private static string Address(string code) => "table/valley/" + code + "/play";

        /// <summary>Four players; the first shares an adventure, the others come in.</summary>
        public ValleyGames(Action<AdventureState> setUp = null)
        {
            Root = Scratch();
            for (int i = 0; i < 4; i++)
                Players[i] = new Game { Slot = i, Name = new[] { "Ana", "Ben", "Cleo", "Dan" }[i], Key = new string((char)('a' + i), 32), Files = new ValleyFiles(Path.Combine(Root, "p" + i)) };
            Game first = Players[0];
            IStore store = Table.Store(first.Key);
            Code = (string)WireText.Read(Encoding.UTF8.GetString(store.Ask("POST", "/valley?name=Ana&title=t", null).Result.Body))["code"];
            byte[] land = { 1, 2, 3 };
            store.Ask("PUT", "/valley/" + Code + "/land", land);
            first.Files.PutLand(Code, land);
            AdventureState state = AdventureState.Begin("x");
            setUp?.Invoke(state);
            first.Wire = Table.Wire();
            first.Session = TogetherSession.Share(first.Wire, Address(Code), store, first.Files, Code, first.Name, first.Key, state);
            first.Session.Aside = false;
            first.Session.Snapshot = first.Snapshot;
            // As a game that was already being played: bound at once.
            first.Join();
            Run(1f);
            for (int i = 1; i < 4; i++) Enter(Players[i]);
            Run(3f);
        }

        public void Enter(Game game)
        {
            game.Begin();
            game.Silent = false;
            game.Wire = Table.Wire();
            game.Session = TogetherSession.Enter(game.Wire, Address(Code), Table.Store(game.Key), game.Files, Code, game.Name, game.Key);
            game.Session.Aside = false;
        }

        public void Run(float seconds)
        {
            for (float t = 0; t < seconds; t += Step)
            {
                Table.Pass(Step);
                foreach (Game game in Players) game.Run();
            }
        }

        /// <summary>Everybody back and quiet for a while.</summary>
        public void Settle()
        {
            foreach (Game game in Players)
            {
                game.Silent = false;
                if (game.Session == null || game.Session.Phase == TogetherPhase.Over) Enter(game);
            }
            Run(40f);
        }

        public Game Leader => Players.FirstOrDefault(p => p.Playing && p.Session.IsHost && Table.LeadOf(Code) == p.Slot);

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
