#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>
    /// One evening of a host and guests who are code, over the real wire and server. <see cref="Step"/> it until it
    /// is <see cref="Done"/>; several run side by side. The seed fixes what they decide, not how fast the net is.
    /// </summary>
    internal sealed class TogetherRealRound : IDisposable
    {
        private const int WorldSize = 3_000_000;
        private const double JoinWithin = 45, SettleWithin = 25;
        /// <summary>Player i alone takes item i out of the store, so that only the contested one can double.</summary>
        private static readonly string[] Items_ = { "reed", "resin", "iron", "berry_red", "herb_mint" };
        private static readonly string[] Materials = { "wood", "stone", "clay", "rope", "moss", "feather" };
        private static readonly string[] Names = { "Ana", "Ben", "Cleo", "Dan", "Eve" };

        private sealed class One
        {
            public int Index;
            public string Name, Key;
            public TogetherRealProxy Proxy;
            public IWire Wire;
            public TogetherSession Session;
            public bool Left;
            public double NextAct, NextCut, NextHalt, IdleFrom = double.MaxValue;
            public long UpAt, DownAt;
            public double Since, Till;
            public float X, Z;
            public int Deeds;
            public AdventureState State => Session?.State;
        }

        private readonly int seed;
        private readonly bool unlucky;
        private readonly double length;
        private readonly string host;
        private readonly int port;
        private readonly Random random;
        private readonly TogetherRealBooks books = new TogetherRealBooks();
        private readonly List<One> players = new List<One>();
        private readonly Dictionary<string, int> noted = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<double> delays = new List<double>();
        private readonly List<(double at, Func<bool> what)> plan = new List<(double, Func<bool>)>();
        private readonly byte[] padding = new byte[WorldSize];
        private readonly double begun;
        private double last, from = -1, settling = -1, stable = -1;
        private int deeds, drops, worlds;
        private string traffic = "";

        public bool Done { get; private set; }
        /// <summary>Null when all was well.</summary>
        public string Failure { get; private set; }
        public string Report { get; private set; }

        public TogetherRealRound(string host, int port, int seed, bool unlucky, double length)
        {
            this.host = host;
            this.port = port;
            this.seed = seed;
            this.unlucky = unlucky;
            this.length = length;
            random = new Random(seed);
            random.NextBytes(padding);
            begun = last = TogetherRealProxy.Now;

            One ana = Add(0);
            AdventureState state = AdventureState.Begin("x");
            foreach (string material in Materials)
            {
                state.Store.Add(material, 140);
                books.Made(material, 140);
            }
            foreach (string tool in state.Me.Bag.Order) books.Made(tool, state.Me.Bag.Count(tool));
            foreach (string card in new[] { "plan_kitchen", "plan_reading" }) state.Known.Add(card);
            ana.Session = TogetherSession.Start(ana.Wire = new SocketWire(), ana.Proxy.Address, ana.Name, ana.Key, state, new TogetherBags(), () =>
            {
                var world = (byte[])padding.Clone();
                ana.State.Write().CopyTo(world, 0);
                worlds++;
                return Task.FromResult(world);
            });
            ana.Session.Hour = 12f;
            Listen(ana);
        }

        private One Add(int index)
        {
            var one = new One
            {
                Index = index, Name = Names[index], Key = new string((char)('a' + index), 32),
                Proxy = new TogetherRealProxy(host, port, seed * 31 + index) { Unlucky = unlucky },
            };
            one.Since = TogetherRealProxy.Now;
            players.Add(one);
            return one;
        }

        private void Join(int index)
        {
            One one = Add(index);
            one.Session = TogetherSession.Join(one.Wire = new SocketWire(), one.Proxy.Address, players[0].Session.Code, one.Name, one.Key);
            // What everyone begins with.
            foreach (string tool in new[] { "axe", "lantern", "mug" }) books.Made(tool, 1);
            Listen(one);
        }

        private void Listen(One one) => one.Session.Told += told =>
        {
            if (told.What == "lit") delays.Add(TogetherRealProxy.Now - begun - told.X);
        };

        private double Between(double a, double b) => a + random.NextDouble() * (b - a);

        private void Plan()
        {
            void At(double share, Func<bool> what) => plan.Add((from + share * length + Between(0, .02 * length), what));
            void Drop(double share, int who, double low, double high) => At(share, () =>
            {
                if (players.Count <= who || players[who].Left) return true;
                players[who].Proxy.Drop(Between(low, high));
                drops++;
                return true;
            });
            void Build(double share, string id, params int[] who) => At(share, () =>
            {
                foreach (int index in who) TryBuild(players[index], id);
                return true;
            });

            Drop(.08, 3, .3, 2.9);
            Drop(.15, 1, .3, 2.9);
            Drop(.22, 2, .3, 2.9);
            Build(.28, "kitchen_1", 1, 2);
            // One leaves for good: idle first, so that what is under way arrives.
            At(.30, () =>
            {
                players[3].IdleFrom = TogetherRealProxy.Now;
                players[3].Proxy.Calm();
                // The host's line too: what a leaver sends while the host is away is lost (TogetherRealFaults).
                players[0].Proxy.Calm();
                players[0].NextCut = players[0].NextHalt = TogetherRealProxy.Now + 12;
                return true;
            });
            At(.40, () =>
            {
                One dan = players[3];
                // Only over an open line: else the goodbye is never sent and the place stays taken for ten minutes.
                if (TogetherRealProxy.Now - dan.IdleFrom < 4 || players[0].Wire.State != WireState.Open || dan.Session.Phase != TogetherPhase.Playing || dan.Wire.State != WireState.Open) return false;
                dan.Session.Leave();
                dan.Left = true;
                dan.Till = TogetherRealProxy.Now;
                return true;
            });
            At(.46, () =>
            {
                // A moment for the server to have heard the goodbye.
                if (!players[3].Left || TogetherRealProxy.Now - players[3].Till < 1.5) return false;
                Join(4);
                return true;
            });
            // The host is gone for five seconds (and whatever the wait before the next try adds).
            Drop(.52, 0, 5, 5);
            Build(.56, "reading_1", 0, 1);
            Drop(.70, 1, .3, 2.9);
            Drop(.78, 2, .3, 2.9);
            Build(.84, "pier_1", 1, 2);
        }

        private void TryBuild(One one, string id)
        {
            if (one.State == null || one.Left) return;
            UpgradeCard card = Book.Cards.First(c => c.Id == id);
            if (!one.State.Open(card)) return;
            // Some of it from the own bag, the rest from the store.
            foreach (Need need in card.Needs) Gather(one, need.Item, random.Next(need.Count));
            var cost = card.Needs.ToDictionary(n => n.Item, n => AdventureState.Cost(n, one.State.Players.Count));
            if (one.State.Build(one.State.Me, card)) books.Paid(id, cost);
        }

        private void Gather(One one, string item, int count) => books.Made(item, one.State.Me.Bag.Add(item, count));

        private void Act(One one)
        {
            AdventureState state = one.State;
            string own = Items_[one.Index];
            string any = random.Next(4) == 0 ? TogetherRealBooks.Contested : Items_[random.Next(Items_.Length)];
            switch (random.Next(8))
            {
                case 0:
                case 1:
                    if (state.Me.Bag.Count(any) < 30) Gather(one, any, 1 + random.Next(3));
                    break;
                case 2:
                case 3:
                    int put = state.Me.Bag.Take(any, 1 + random.Next(4));
                    int over = put - state.Store.Add(any, put);
                    state.Me.Bag.Add(any, over);
                    break;
                case 4:
                case 5:
                    string take = random.Next(3) == 0 ? TogetherRealBooks.Contested : own;
                    int got = state.Store.Take(take, 1 + random.Next(4));
                    int left = got - state.Me.Bag.Add(take, got);
                    state.Store.Add(take, left);
                    break;
                case 6:
                    string thing = "thing_" + random.Next(6);
                    state.Note(thing);
                    noted[thing] = noted.TryGetValue(thing, out int n) ? n + 1 : 1;
                    // A counter of their own, so that a failure says whose were lost.
                    state.Numbers["did." + one.Name] = state.Number("did." + one.Name) + 1;
                    one.Deeds++;
                    deeds++;
                    state.Known.Add("been_" + random.Next(20));
                    break;
                default:
                    one.Session.Tell(new TogetherTold { What = "lit", Which = "campfire", X = (float)(TogetherRealProxy.Now - begun) });
                    break;
            }
        }

        public void Step()
        {
            if (Done) return;
            double now = TogetherRealProxy.Now;
            float step = (float)Math.Min(now - last, .25);
            last = now;

            foreach (One one in players.Where(p => !p.Left).ToList())
            {
                TogetherSession session = one.Session;
                session.Update(step);
                if (session.Phase == TogetherPhase.Over)
                {
                    Finish(one.Name + " was put out: " + session.Why);
                    return;
                }
                if (session.World != null)
                {
                    byte[] world = session.World;
                    if (world.Length != WorldSize || !world.Skip(WorldSize - 4096).SequenceEqual(padding.Skip(WorldSize - 4096)))
                    {
                        Finish("the world of " + one.Name + " did not come whole");
                        return;
                    }
                    session.Bind(AdventureState.Read(world));
                }
                if (session.State == null || settling >= 0 || from < 0 || now > one.IdleFrom) continue;
                one.X += (float)Between(-.1, .1);
                one.Z += (float)Between(-.1, .1);
                session.Pose(new TogetherPose { X = one.X, Z = one.Z, Held = "axe" });
                if (now >= one.NextAct)
                {
                    one.NextAct = now + Between(.1, .6);
                    Act(one);
                }
                if (!unlucky) continue;
                if (one.NextCut == 0)
                {
                    one.NextCut = now + Between(6, 25);
                    one.NextHalt = now + Between(3, 15);
                }
                if (now >= one.NextCut)
                {
                    one.NextCut = now + Between(8, 25);
                    one.Proxy.CutInTheMiddle();
                }
                if (now >= one.NextHalt)
                {
                    one.NextHalt = now + Between(8, 18);
                    one.Proxy.Halt(2);
                }
            }

            if (from < 0) Beginning(now);
            else if (settling < 0) Playing(now);
            else Settling(now);
        }

        private void Beginning(double now)
        {
            if (players.Count == 1 && players[0].Session.Phase == TogetherPhase.Playing)
                for (int i = 1; i <= 3; i++)
                    Join(i);
            if (players.Count == 4 && players.All(p => p.State != null))
            {
                from = now;
                foreach (One one in players)
                {
                    one.UpAt = one.Proxy.Up;
                    one.DownAt = one.Proxy.Down;
                    one.Since = now;
                }
                Plan();
            }
            else if (now - begun > JoinWithin) Finish("not all were in after " + JoinWithin + " s: " + Where());
        }

        private void Playing(double now)
        {
            for (int i = 0; i < plan.Count; i++)
                if (now >= plan[i].at && plan[i].what())
                    plan.RemoveAt(i--);
            // Who came late plays a while too.
            One late = players.Count > 4 ? players[4] : null;
            if (late != null && late.State != null && late.Till == 0) late.Till = now + 6;
            if (now - from < length || plan.Count > 0 || late == null || late.Till == 0 || now < late.Till)
            {
                if (now - from > length + 30) Finish("the plan of the evening got stuck: " + Where());
                return;
            }
            settling = now;
            foreach (One one in players) one.Proxy.Calm();
            // The late one's figure holds the world it was sent, the host's what it sent after the evening began.
            traffic = string.Join(", ", players.Select(p =>
            {
                double seconds = (p.Left ? p.Till : now) - p.Since;
                return $"{p.Name} {(p.Proxy.Up - p.UpAt) / seconds:0}/{(p.Proxy.Down - p.DownAt) / seconds:0}";
            }));
        }

        private void Settling(double now)
        {
            string wrong = Differs();
            if (wrong != null) stable = -1;
            else if (stable < 0) stable = now;
            else if (now - stable > 2) Finish(null);
            if (!Done && now - settling > SettleWithin) Finish(wrong ?? "never stayed the same");
        }

        private string Where() => string.Join(", ", players.Select(p => p.Name + " " + (p.Left ? "left" : p.Session.Phase.ToString())));

        private static string Table<T>(IEnumerable<KeyValuePair<string, T>> all) => string.Join(" ",
            all.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + Convert.ToString(p.Value, CultureInfo.InvariantCulture)));

        private static string Shared(AdventureState s)
        {
            TogetherShared all = TogetherShared.Of(s);
            return "store " + Table(all.Store) + "\nbuilt " + string.Join(" ", all.Built.OrderBy(x => x, StringComparer.Ordinal))
                + "\nknown " + string.Join(" ", all.Known.OrderBy(x => x, StringComparer.Ordinal))
                + "\nfound " + Table(all.Found.ToDictionary(p => p.Key, p => p.Value.count))
                + "\nnumbers " + Table(all.Numbers) + "\nplaces " + all.Places;
        }

        private static string Bagged(Bag bag) => Table(bag.Order.ToDictionary(i => i, bag.Count));

        private static Bag Kept(One ana, One one)
        {
            var bag = new Bag(1);
            TogetherBags.Unpack(ana.Session.Bags.Of(one.Key), bag);
            return bag;
        }

        /// <summary>Null when all see the same and the books are right.</summary>
        private string Differs()
        {
            One ana = players[0];
            One[] here = players.Where(p => !p.Left).ToArray();
            if (here.Any(p => p.Session.Phase != TogetherPhase.Playing || p.State == null)) return "not all are back: " + Where();
            string theirs = Shared(ana.State);
            var there = new Dictionary<string, int>(StringComparer.Ordinal);
            void Count(Bag bag)
            {
                foreach (string item in bag.Order) there[item] = (there.TryGetValue(item, out int n) ? n : 0) + bag.Count(item);
            }
            Count(ana.State.Store);
            Count(ana.State.Me.Bag);
            foreach (One one in players.Skip(1))
            {
                if (one.Left)
                {
                    Count(Kept(ana, one));
                    continue;
                }
                string mine = Shared(one.State);
                if (mine != theirs)
                    return one.Name + " sees other things than the host:\n" + string.Join("\n", mine.Split('\n')
                        .Zip(theirs.Split('\n'), (a, b) => a == b ? null : "  " + one.Name + ": " + a + "\n  host: " + b).Where(x => x != null));
                if (Bagged(one.State.Me.Bag) != Bagged(Kept(ana, one)))
                    return "the host keeps another bag for " + one.Name + ": " + Bagged(Kept(ana, one)) + " | own: " + Bagged(one.State.Me.Bag);
                Count(one.State.Me.Bag);
            }
            foreach (string card in books.Payments.Keys)
                if (!ana.State.Built.Contains(card))
                    return "paid but not built: " + card;
            string lost = string.Join(", ", players.Where(p => ana.State.Number("did." + p.Name) != p.Deeds)
                .Select(p => $"{p.Name}{(p.Left ? " (left)" : "")} {ana.State.Number("did." + p.Name)} of {p.Deeds}"));
            if (lost.Length > 0) return "deeds counted: " + lost;
            foreach (KeyValuePair<string, int> pair in noted)
                if ((ana.State.Find(pair.Key)?.Count ?? 0) != pair.Value)
                    return $"{pair.Key} noted {ana.State.Find(pair.Key)?.Count ?? 0} of {pair.Value}";
            return books.Check(there);
        }

        private void Finish(string failure)
        {
            Done = true;
            Failure = failure;
            delays.Sort();
            string delay = delays.Count == 0 ? "-" : $"middle {delays[delays.Count / 2] * 1000:0} ms, worst {delays[delays.Count - 1] * 1000:0} ms";
            Report = $"seed {seed} {(unlucky ? "unlucky" : "calm")}: {(failure == null ? "ok" : "FAILED")} in {TogetherRealProxy.Now - begun:0} s, "
                + $"{drops} drops, {players.Sum(p => p.Proxy.Cuts)} cuts mid-message, {worlds} worlds sent, {books.Payments.Values.Sum(p => p.Count)} payments for {books.Payments.Count} cards, "
                + $"{deeds} deeds; told delay {delay} ({delays.Count}); bytes/s up/down {traffic}"
                + (failure == null ? "" : "\n  " + failure.Replace("\n", "\n  "));
        }

        public void Dispose()
        {
            foreach (One one in players) one.Proxy.Calm();
            if (players.Count > 0 && !players[0].Left) players[0].Session.Leave();
            foreach (One one in players) one.Session?.Dispose();
            // Let the goodbyes through before the lines go.
            System.Threading.Thread.Sleep(600);
            foreach (One one in players) one.Proxy.Dispose();
        }
    }
}
#endif
