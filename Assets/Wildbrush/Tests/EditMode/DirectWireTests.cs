using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>Straight lines beside the server's wire, with false peers and a false server.</summary>
    public sealed class DirectWireTests
    {
        private const byte Here = 1, Now = 6, Animals = 33;

        private sealed class Server : IWire
        {
            public readonly Queue<(string, byte[])> In = new Queue<(string, byte[])>();
            public readonly List<string> Texts = new List<string>();
            public readonly List<byte[]> Frames = new List<byte[]>();
            public WireState State { get; set; } = WireState.Open;
            public bool Disposed;
            public void Open(string address) => State = WireState.Open;
            public void Send(string text) => Texts.Add(text);
            public void Send(ArraySegment<byte> bytes) => Frames.Add(bytes.ToArray());
            public void Dispose() => Disposed = true;

            public bool Take(out string text, out byte[] bytes)
            {
                text = null;
                bytes = null;
                if (In.Count == 0) return false;
                (text, bytes) = In.Dequeue();
                return true;
            }
        }

        private sealed class Peer : IPeer
        {
            public PeerState State { get; set; }
            public bool Offers, Disposed;
            public readonly Queue<string> Says = new Queue<string>();
            public readonly List<string> Heard = new List<string>();
            public readonly Queue<byte[]> In = new Queue<byte[]>();
            public readonly List<byte[]> Out = new List<byte[]>();
            public void Start(bool offers, string[] stun) => Offers = offers;
            public void Signal(string signal) => Heard.Add(signal);
            public void Send(ArraySegment<byte> frame, bool loose) => Out.Add(frame.ToArray());
            public void Dispose() => Disposed = true;

            public bool TakeSignal(out string signal)
            {
                signal = Says.Count > 0 ? Says.Dequeue() : null;
                return signal != null;
            }

            public bool Take(out byte[] frame)
            {
                frame = In.Count > 0 ? In.Dequeue() : null;
                return frame != null;
            }
        }

        private Server server;
        private List<Peer> peers;
        private DirectWire wire;
        private double time;

        [SetUp]
        public void Begin()
        {
            server = new Server();
            peers = new List<Peer>();
            time = 100;
            wire = new DirectWire(server, () =>
            {
                var peer = new Peer();
                peers.Add(peer);
                return peer;
            }, () => time);
        }

        private List<(string text, byte[] bytes)> Takes()
        {
            var all = new List<(string, byte[])>();
            while (wire.Take(out string text, out byte[] bytes)) all.Add((text, bytes));
            return all;
        }

        private void Says(string text)
        {
            server.In.Enqueue((text, null));
            Takes();
        }

        /// <summary>In as this seat, the seats 0 to 2 here.</summary>
        private void In(int slot, int lead) => Says("{\"is\":\"in\",\"slot\":" + slot + ",\"lead\":" + lead +
            ",\"players\":[{\"slot\":0,\"here\":true},{\"slot\":1,\"here\":true},{\"slot\":2,\"here\":true}]}");

        private void Send(byte to, byte kind) => wire.Send(new ArraySegment<byte>(new byte[] { to, kind, 7 }));

        private static byte[] Frame(int number, byte kind, byte value = 7) => new[] { (byte)number, (byte)(number >> 8), kind, value };

        [Test]
        public void TheLowerSeatOffersAndSignalsGoBothWays()
        {
            In(1, 0);
            Assert.AreEqual(1, peers.Count, "only to seat 2");
            Assert.IsTrue(peers[0].Offers);
            peers[0].Says.Enqueue("offer");
            Takes();
            StringAssert.Contains("\"to\":2", server.Texts.Single());
            server.In.Enqueue(("{\"is\":\"signal\",\"from\":0,\"line\":5,\"s\":\"cmid\"}", null));
            server.In.Enqueue(("{\"is\":\"signal\",\"from\":0,\"line\":5,\"s\":\"osdp\"}", null));
            Assert.IsEmpty(Takes(), "signals are kept here");
            Assert.IsFalse(peers[1].Offers);
            CollectionAssert.AreEqual(new[] { "osdp", "cmid" }, peers[1].Heard, "the candidate waited");
        }

        [Test]
        public void ADescriptionKeepsItsLineEndsThroughTheServer()
        {
            In(1, 0);
            // As the server writes it: JSON.stringify, with \r and \n.
            Says("{\"is\":\"signal\",\"from\":0,\"line\":5,\"s\":\"ov=0\\r\\na=x\\r\\n\"}");
            CollectionAssert.AreEqual(new[] { "ov=0\r\na=x\r\n" }, peers[1].Heard);
        }

        [Test]
        public void GoesStraightWhereALineIsOpenAndElseOverTheServer()
        {
            In(1, 0);
            Says("{\"is\":\"signal\",\"from\":0,\"line\":5,\"s\":\"o\"}");
            Send(255, Here);
            Assert.AreEqual(255, server.Frames.Single()[0], "no line: as before");
            server.Frames.Clear();
            peers[1].State = PeerState.Open;
            Send(255, Here);
            CollectionAssert.AreEqual(new byte[] { 1, 0, Here, 7 }, peers[1].Out.Single());
            Assert.AreEqual(2, server.Frames.Single()[0], "only to who has none");
            server.Frames.Clear();
            Send(255, Now);
            Assert.AreEqual(Now, server.Frames.Single()[1]);
            Assert.AreEqual(1, peers[1].Out.Count);
            peers[0].State = PeerState.Open;
            server.Frames.Clear();
            Send(255, Here);
            Assert.IsEmpty(server.Frames);
            peers[1].State = PeerState.Failed;
            Takes();
            Send(0, Here);
            Assert.AreEqual(0, server.Frames.Single()[0], "the way back");
        }

        [Test]
        public void WhoLeadsKeepsTheBeat()
        {
            In(0, 0);
            foreach (Peer peer in peers) peer.State = PeerState.Open;
            for (int i = 0; i < 20; i++, time += .1) Send(255, Here);
            Assert.That(server.Frames.Count, Is.InRange(5, 10), "two seconds, at least every 400 ms");
            server.Frames.Clear();
            time += 1;
            Send(255, Animals);
            Assert.AreEqual(Here, server.Frames.Single()[1], "standing still: the last Here again, never the animals");
        }

        [Test]
        public void DropsOldAndForbiddenFrames()
        {
            In(2, 0);
            Says("{\"is\":\"signal\",\"from\":1,\"line\":5,\"s\":\"o\"}");
            Peer friend = peers.Single();
            friend.State = PeerState.Open;
            friend.In.Enqueue(Frame(65535, Here, 1));
            friend.In.Enqueue(Frame(65534, Here, 2));
            friend.In.Enqueue(Frame(0, Here, 3));
            friend.In.Enqueue(Frame(1, Now));
            friend.In.Enqueue(Frame(2, Animals));
            friend.In.Enqueue(new byte[20000]);
            var got = Takes();
            CollectionAssert.AreEqual(new byte[] { 1, 3 }, got.Select(g => g.bytes[2]).ToArray());
            Assert.AreEqual(1, got[0].bytes[0], "from the line, not the frame");
        }

        [Test]
        public void AnOlderFrameOverTheServerDoesNotPullBack()
        {
            In(1, 0);
            Says("{\"is\":\"signal\",\"from\":0,\"line\":5,\"s\":\"o\"}");
            peers[1].State = PeerState.Open;
            peers[1].In.Enqueue(Frame(1, Here));
            Takes();
            server.In.Enqueue((null, new byte[] { 0, Here, 1 }));
            Assert.IsEmpty(Takes());
            time += 1;
            server.In.Enqueue((null, new byte[] { 0, Here, 1 }));
            Assert.AreEqual(1, Takes().Count, "the straight line fell silent");
        }

        [Test]
        public void TriesThreeTimesMoreAndThenWaitsForComingAnew()
        {
            Says("{\"is\":\"in\",\"slot\":0,\"lead\":0,\"players\":[{\"slot\":1,\"here\":true}]}");
            foreach (int wait in new[] { 5, 20, 60 })
            {
                time += 10;
                Takes();
                Assert.IsTrue(peers.Last().Disposed);
                int had = peers.Count;
                time += wait - 1;
                Takes();
                Assert.AreEqual(had, peers.Count);
                time += 1;
                Takes();
                Assert.AreEqual(had + 1, peers.Count);
            }
            time += 10;
            Takes();
            time += 1000;
            Takes();
            Assert.AreEqual(4, peers.Count);
            Says("{\"is\":\"came\",\"slot\":1}");
            Assert.AreEqual(5, peers.Count);
        }

        [Test]
        public void ABrokenServerLineClosesNothingAndInBeginsAnew()
        {
            In(1, 0);
            peers[0].State = PeerState.Open;
            server.State = WireState.Lost;
            Takes();
            Assert.AreEqual(WireState.Lost, wire.State);
            Assert.IsFalse(peers[0].Disposed);
            server.State = WireState.Open;
            In(1, 0);
            Assert.IsTrue(peers[0].Disposed);
            Says("{\"is\":\"gone\",\"slot\":2}");
            Assert.IsTrue(peers[1].Disposed);
            wire.Dispose();
            Assert.IsTrue(server.Disposed);
            Assert.AreEqual(0, Direct.Lines);
        }
    }
}
