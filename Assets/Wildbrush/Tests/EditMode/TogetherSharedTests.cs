using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Adventure.Play.Wild;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class TogetherSharedTests
    {
        private const float Step = .05f;

        /// <summary>A wire that counts what comes in.</summary>
        private sealed class Counting : IWire
        {
            public readonly TableWire Wire;
            public long Came;
            public Counting(TableWire wire) => Wire = wire;
            public WireState State => Wire.State;
            public void Open(string address) => Wire.Open(address);
            public void Send(string text) => Wire.Send(text);
            public void Send(ArraySegment<byte> bytes) => Wire.Send(bytes);
            public bool Take(out string text, out byte[] bytes)
            {
                bool took = Wire.Take(out text, out bytes);
                if (took && bytes != null) Came += bytes.Length;
                return took;
            }
            public void Dispose() => Wire.Dispose();
        }

        private sealed class Game
        {
            public TogetherSession Session;
            public Counting Wire;
            public readonly Picks Picks = new Picks();
            public readonly List<Dropped> Drops = new List<Dropped>();
            public readonly CraftData Craft = new CraftData();
            public GatherShares Gather;
            public CraftShares Fires;
            /// <summary>Updates only every so many steps: a slow line.</summary>
            public int Every = 1;

            public void Share()
            {
                Gather = new GatherShares(Picks, Drops, () => 1);
                Fires = new CraftShares(Craft, () => 1);
                new SharedThings(Session, Gather, Fires);
            }

            public string Everything()
            {
                var things = new Dictionary<SharedThing, SharedMark>();
                var lines = new List<string>();
                foreach (IShares part in new IShares[] { Gather, Fires })
                {
                    things.Clear();
                    part.Look(things);
                    lines.AddRange(things.Select(p => $"{part.GetType().Name} {p.Key.List} {p.Key.Number} {p.Key.Name} {p.Value.N} {p.Value.Text}"));
                }
                lines.Sort(StringComparer.Ordinal);
                return string.Join("\n", lines);
            }
        }

        private Table table;
        private readonly List<Game> games = new List<Game>();
        private int steps;

        [SetUp]
        public void Open()
        {
            table = new Table();
            games.Clear();
            var state = AdventureState.Begin("x");
            var host = new Game { Wire = new Counting(table.Wire()) };
            host.Session = TogetherSession.Start(host.Wire, "", "Ana", Key('a'), state, new TogetherBags(), () => Task.FromResult(state.Write()));
            games.Add(host);
            host.Share();
            Run(1f);
        }

        private static string Key(char c) => new string(c, 32);

        private void Run(float seconds)
        {
            for (float t = 0; t < seconds; t += Step)
            {
                steps++;
                foreach (Game game in games)
                    if (steps % game.Every == 0)
                        game.Session.Update(Step * game.Every);
            }
        }

        private Game Guest(string name, char key)
        {
            var game = new Game { Wire = new Counting(table.Wire()) };
            game.Session = TogetherSession.Join(game.Wire, "", games[0].Session.Code, name, Key(key));
            games.Add(game);
            Run(2f);
            game.Session.Bind(AdventureState.Read(game.Session.World));
            game.Share();
            Run(1f);
            return game;
        }

        private static Dropped Heap(int id, string item, int count) => new Dropped { Id = id, Item = item, Count = count, At = new Vector3(id, 1f, 2f) };

        [Test]
        public void ThreeEndWithTheSameLandThroughDelaysAndACutLine()
        {
            Game host = games[0];
            host.Picks.Take(100, 1);
            host.Drops.Add(Heap(1, "wood", 3));
            host.Craft.FireAt("a");
            host.Craft.BedAt("yard_1");
            Game ben = Guest("Ben", 'b'), cleo = Guest("Cleo", 'c');
            Assert.That(ben.Everything(), Is.EqualTo(host.Everything()), "all at once for who comes");
            cleo.Every = 17;

            // Two at the same thing, and each something of their own.
            ben.Picks.Take(200, 1);
            cleo.Picks.Take(200, 1);
            ben.Drops.Add(Heap(2, "stone", 2));
            cleo.Drops.RemoveAll(d => d.Id == 1);
            ben.Drops.RemoveAll(d => d.Id == 1);
            ben.Craft.FireAt("a").Feed();
            cleo.Craft.BedAt("yard_1").Sow("seed_carrot");
            Run(4f);
            Assert.That(host.Picks.Used(200, 1), Is.EqualTo(1), "gone once");
            Assert.That(host.Drops.Select(d => d.Id), Is.EquivalentTo(new[] { 2 }));
            Assert.That(host.Craft.FireAt("a").Fuel, Is.EqualTo(Fire.HoursPerWood).Within(.01f));
            Assert.That(ben.Everything(), Is.EqualTo(host.Everything()));
            Assert.That(cleo.Everything(), Is.EqualTo(host.Everything()));

            // Ben's line breaks; what Ben does meanwhile, and what the others do, is there afterwards.
            ben.Wire.Wire.Cut();
            ben.Picks.Take(300, 1);
            ben.Drops.Add(Heap(3, "clay", 1));
            ben.Craft.BedAt("yard_1").Water(1);
            host.Picks.Take(400, 1);
            host.Drops.RemoveAll(d => d.Id == 2);
            cleo.Craft.FireAt("a").Feed();
            Run(8f);
            Assert.That(host.Picks.Used(300, 1), Is.EqualTo(1));
            Assert.That(host.Drops.Select(d => d.Id), Is.EquivalentTo(new[] { 3 }));
            Assert.That(host.Craft.BedAt("yard_1").WateredDay, Is.EqualTo(1));
            Assert.That(host.Craft.BedAt("yard_1").Seed, Is.EqualTo("seed_carrot"));
            Assert.That(host.Craft.FireAt("a").Fuel, Is.EqualTo(2f * Fire.HoursPerWood).Within(.01f));
            Assert.That(ben.Everything(), Is.EqualTo(host.Everything()));
            Assert.That(cleo.Everything(), Is.EqualTo(host.Everything()));
        }

        [Test]
        public void TwoTakingFromOneHeapMakeItLessOnce()
        {
            games[0].Drops.Add(Heap(1, "wood", 3));
            Game ben = Guest("Ben", 'b'), cleo = Guest("Cleo", 'c');
            ben.Drops[0].Count = 2;
            cleo.Drops[0].Count = 2;
            Run(2f);
            Assert.That(games.Select(g => g.Drops[0].Count), Is.All.EqualTo(2));
        }

        [Test]
        public void ManyThingsComeInSeveralPieces()
        {
            for (int i = 0; i < 4000; i++) games[0].Picks.Take(i, 1);
            Game ben = Guest("Ben", 'b');
            Assert.That(ben.Picks.Count, Is.EqualTo(4000));
        }

        [Test]
        public void ALineReachesTheOtherGuestByWayOfTheHost()
        {
            Game ben = Guest("Ben", 'b'), cleo = Guest("Cleo", 'c');
            var heard = new List<string>();
            foreach (Game game in games)
            {
                TogetherSession session = game.Session;
                session.Part += (from, payload) =>
                {
                    if (SharedLine.Receive(session, from, payload, out SharedLine line)) heard.Add($"{session.Slot} of {line.Slot} {line.Fish}");
                };
            }
            ben.Session.SendPart(0, new SharedLine { Slot = 3, Caught = true, Fish = "fish_pike", Kg = 2f }.Write());
            Run(1f);
            Assert.That(heard, Is.EquivalentTo(new[] { "0 of 1 fish_pike", "2 of 1 fish_pike" }), "the host says whose it is");
        }

        // ---- animals ----

        private static Wilds Make()
        {
            var world = new WorldData(5);
            world.Spots.Add(new MapPlace { Type = PlaceType.Cabin, X = 0, Z = -200, Radius = 12 });
            return new Wilds(world, new Friendship(new Dictionary<string, double>()), 3) { Hour = 12f };
        }

        private static Beast Animal(Wilds wilds, int id, Species species, float x, float z)
        {
            var b = new Beast { Id = id, Species = species, Nature = Nature.Of(species), At = new Vector3(x, 1f, z), Yaw = 90f, Speed = 1f, Mood = Mood.Walk };
            wilds.Beasts.Add(b);
            return b;
        }

        [Test]
        public void AGuestSeesTheHostsAnimalsNearSomePlayer()
        {
            Wilds host = Make(), guest = Make();
            Animal(host, 1, Species.Deer, 10, 10);
            Animal(host, 2, Species.Bear, 310, 0);
            Animal(host, 3, Species.Rabbit, 700, 0);
            host.Foods.Add(new Food { Item = "berry_red", At = new Vector3(4, 0, 4) });
            var mirror = new SharedAnimals();
            var players = new[] { Vector3.zero, new Vector3(300, 0, 0) };
            var news = new List<SharedNews>();
            var told = new List<SharedNews> { new SharedNews { What = "growl", Id = 2, With = 1, Species = Species.Bear } };
            Assert.That(mirror.Read(new SharedAnimals().Write(host, players, told), guest, news));
            Assert.That(guest.Beasts.Select(b => b.Id), Is.EquivalentTo(new[] { 1, 2 }), "far from all is not told");
            Assert.That(guest.Foods.Single().Item, Is.EqualTo("berry_red"));
            Assert.That(news.Single().With, Is.EqualTo(1));

            host.Beasts[0].At = new Vector3(12, 1, 10);
            host.Beasts.RemoveAt(1);
            Beast deer = mirror.Of(1);
            mirror.Read(new SharedAnimals().Write(host, players, new List<SharedNews>()), guest, news);
            Assert.That(mirror.Of(1), Is.SameAs(deer), "the same one, so its body stays");
            Assert.That(guest.Beasts, Has.Count.EqualTo(1));
            for (int i = 0; i < 40; i++) mirror.Glide(guest, Vector3.zero, Step);
            Assert.That(deer.At.x, Is.EqualTo(12f).Within(.1f));
            Assert.That(deer.Yaw, Is.EqualTo(90f).Within(.1f));
        }

        [Test]
        public void UnderTwentyKilobytesASecondForEachGuest()
        {
            Game ben = Guest("Ben", 'b'), cleo = Guest("Cleo", 'c'), dan = Guest("Dan", 'd');
            Wilds wilds = Make();
            for (int i = 0; i < 200; i++) Animal(wilds, i + 1, (Species)(i % 7), i % 20, i / 20);
            var shared = new SharedAnimals();
            var players = new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero };
            float wait = 0f, x = 0f;
            games[0].Session.Stepped += step =>
            {
                if ((wait += step) < .25f) return;
                wait = 0f;
                games[0].Session.SendPart(-1, shared.Write(wilds, players, new List<SharedNews>()));
            };
            foreach (Game game in games)
            {
                TogetherSession session = game.Session;
                session.Stepped += _ => session.Pose(new TogetherPose { X = x += .1f, Held = "rod", Deed = "castrod" });
            }
            Run(1f);
            long before = ben.Wire.Came;
            const int seconds = 10;
            for (int i = 0; i < seconds * 5; i++)
            {
                // Everybody has a float out, and something is picked now and then.
                for (int slot = 1; slot < 4; slot++) games[0].Session.SendPart(-1, new SharedLine { Slot = slot, Out = true }.Write());
                games[0].Picks.Take(i, 1);
                Run(.2f);
            }
            float a = (ben.Wire.Came - before) / (float)seconds;
            TestContext.WriteLine($"each guest gets {a / 1024f:0.0} KB a second");
            Assert.That(a, Is.GreaterThan(8000f), "the animals are counted");
            Assert.That(a, Is.LessThan(20 * 1024f));
        }

        [Test]
        public void TheBearMindsWhoeverIsNearest()
        {
            var world = new WorldData(5);
            world.Spots.Add(new MapPlace { Type = PlaceType.BearDen, X = 0, Z = 0, Radius = 6 });
            var wilds = new Wilds(world, new Friendship(new Dictionary<string, double>()), 3) { Hour = 12f };
            foreach (Species species in Enum.GetValues(typeof(Species)))
                if (species != Species.Bear)
                    wilds.Without.Add(species);
            var far = new Walker { At = new Vector3(0, 0, -100) };
            for (int i = 0; i < 40; i++) wilds.Tick(Step, far);
            Beast bear = wilds.Beasts.Single();
            wilds.Others.Add(new Walker { Slot = 2, At = bear.At + new Vector3(0, 0, 8), Speed = 6f });
            var news = new List<(string what, int with)>();
            for (int i = 0; i < 200; i++)
            {
                wilds.Tick(Step, far);
                news.AddRange(wilds.News.Select(n => (n.what, n.who.With)));
                wilds.News.Clear();
            }
            Assert.That(bear.With, Is.EqualTo(2));
            Assert.That(news.Where(n => n.what == "growl" || n.what == "came" || n.what == "stood").Select(n => n.with), Is.Not.Empty.And.All.EqualTo(2));
        }
    }
}
