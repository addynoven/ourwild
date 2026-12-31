using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The server's wire with straight lines to the friends beside it (docs/adventure-direct.md): what moves goes
    /// straight where a line is open, all else as before. Who uses the wire does not notice. Main thread only.
    /// </summary>
    public sealed class DirectWire : IWire
    {
        private const byte All = 255;
        private const int Seats = 4, LargestStraight = 16 * 1024, LongestSignal = 8000, MostEarly = 64;
        private const double TryFor = 10, Beat = .15, StillBeat = .4, Crossing = .6, DeadAfter = 4, ServerFresh = 1, Never = -1000;
        private static readonly double[] Waits = { 5, 20, 60 };

        /// <summary>One friend who is in.</summary>
        private sealed class Link
        {
            public IPeer Peer;
            public int Line, Tries, EarlyLine, Got = -1, CandidatesOut, CandidatesIn;
            /// <summary>This side's description has gone to the server.</summary>
            public bool Told;
            /// <summary>The other side's description has been given to the peer; the line has been open.</summary>
            public bool Described, Opened;
            public double Since, Due = -1, HereAt = Never, AnimalsAt = Never, HeardAt = Never, ServerHereAt = Never, DeadSince = -1;
            public ushort Sent;
            /// <summary>Candidates that came before their description.</summary>
            public readonly List<string> Early = new List<string>();

            public bool Open => Peer != null && Peer.State == PeerState.Open;
        }

        private readonly IWire server;
        private readonly Func<IPeer> make;
        private readonly Func<double> now;
        private readonly Link[] links = new Link[Seats];
        private int me = -1, lead = -1, lines;
        private double beatAt = Never;
        private byte[] here;

        public DirectWire(IWire server) : this(server, Direct.Make, Clock()) { }

        internal DirectWire(IWire server, Func<IPeer> make, Func<double> now)
        {
            this.server = server;
            this.make = make;
            this.now = now;
            // Not from 1 each time: who was here before with these numbers must not be taken for this one.
            lines = new Random().Next(1, 1 << 24);
        }

        private static Func<double> Clock()
        {
            var watch = Stopwatch.StartNew();
            return () => watch.Elapsed.TotalSeconds;
        }

        public WireState State => server.State;

        /// <summary>The straight lines stay: the next "in" says who is who.</summary>
        public void Open(string address) => server.Open(address);

        public void Send(string text) => server.Send(text);

        public void Dispose()
        {
            Clear();
            Direct.Lines = 0;
            server.Dispose();
        }

        // ---- out ----

        public void Send(ArraySegment<byte> bytes)
        {
            if (bytes.Count < 2 || !Loose(bytes.Array[bytes.Offset + 1]) || bytes.Count + 1 > LargestStraight)
            {
                Server(bytes);
                return;
            }
            byte to = bytes.Array[bytes.Offset], kind = bytes.Array[bytes.Offset + 1];
            if (to != All)
            {
                if (to < Seats && links[to] != null && links[to].Open) Straight(links[to], bytes);
                else Server(bytes);
                return;
            }
            if (kind == (byte)TogetherKind.Here) Array.Copy(bytes.Array, bytes.Offset, here = new byte[bytes.Count], 0, bytes.Count);
            int open = 0, without = 0;
            foreach (Link link in links)
                if (link == null) continue;
                else if (link.Open) open++;
                else without++;
            if (open == 0)
            {
                if (kind == (byte)TogetherKind.Here) beatAt = now();
                Server(bytes);
                return;
            }
            foreach (Link link in links)
                if (link != null && link.Open)
                    Straight(link, bytes);
            // The server moves the lead from who it does not hear. Only "Here": it says how it is and nothing that happened.
            if (me == lead && kind == (byte)TogetherKind.Here && now() - beatAt >= Beat)
            {
                beatAt = now();
                Server(bytes);
                return;
            }
            // Who leads and stands still sends only animals: then its last "Here" once more.
            if (me == lead && here != null && now() - beatAt >= StillBeat)
            {
                beatAt = now();
                Server(new ArraySegment<byte>((byte[])here.Clone()));
            }
            if (without == 0) return;
            for (int seat = 0; seat < Seats; seat++)
            {
                if (links[seat] == null || links[seat].Open) continue;
                var one = new byte[bytes.Count];
                Array.Copy(bytes.Array, bytes.Offset, one, 0, bytes.Count);
                one[0] = (byte)seat;
                Server(new ArraySegment<byte>(one));
            }
        }

        private void Server(ArraySegment<byte> bytes)
        {
            Direct.SentOverServer++;
            server.Send(bytes);
        }

        private static void Straight(Link link, ArraySegment<byte> bytes)
        {
            var frame = new byte[bytes.Count + 1];
            ushort number = ++link.Sent;
            frame[0] = (byte)number;
            frame[1] = (byte)(number >> 8);
            Array.Copy(bytes.Array, bytes.Offset + 1, frame, 2, bytes.Count - 1);
            Direct.SentStraight++;
            link.Peer.Send(new ArraySegment<byte>(frame), true);
        }

        private static bool Loose(byte kind) => kind == (byte)TogetherKind.Here || kind == SharedKind.Animals;

        // ---- in ----

        public bool Take(out string text, out byte[] bytes)
        {
            Tick();
            while (server.Take(out text, out bytes))
                if (text != null)
                {
                    if (Read(text)) return true;
                }
                else if (!Crossed(bytes)) return true;
            text = null;
            for (int seat = 0; seat < Seats; seat++)
            {
                Link link = links[seat];
                while (link?.Peer != null && link.Peer.Take(out byte[] frame))
                {
                    bytes = Came(seat, link, frame);
                    if (bytes != null) return true;
                }
            }
            WatchDead(now());
            bytes = null;
            return false;
        }

        /// <summary>A straight frame as the server would give it, or null for one to be dropped.</summary>
        private byte[] Came(int seat, Link link, byte[] frame)
        {
            if (frame == null || frame.Length < 3 || frame.Length > LargestStraight) return null;
            int number = frame[0] | frame[1] << 8;
            if (link.Got >= 0 && (short)(number - link.Got) <= 0) return null;
            byte kind = frame[2];
            if (!Loose(kind) || kind == SharedKind.Animals && seat != lead) return null;
            link.Got = number;
            link.DeadSince = -1;
            link.HeardAt = now();
            if (kind == SharedKind.Animals) link.AnimalsAt = link.HeardAt;
            else link.HereAt = link.HeardAt;
            var whole = new byte[frame.Length - 1];
            whole[0] = (byte)seat;
            Array.Copy(frame, 2, whole, 1, frame.Length - 2);
            return whole;
        }

        /// <summary>
        /// The server is the slower way: while the straight line brings a kind, the server's frames of that kind from
        /// the same friend are older, and would pull them back.
        /// </summary>
        private bool Crossed(byte[] frame)
        {
            if (frame == null || frame.Length < 2 || frame[0] >= Seats || !Loose(frame[1])) return false;
            Link link = links[frame[0]];
            if (link == null || !link.Open) return false;
            if (frame[1] == (byte)TogetherKind.Here) link.ServerHereAt = now();
            return frame.Length + 1 <= LargestStraight && now() - (frame[1] == SharedKind.Animals ? link.AnimalsAt : link.HereAt) < Crossing;
        }

        /// <summary>The server's words on their way through; false for one that is kept here.</summary>
        private bool Read(string text)
        {
            Dictionary<string, object> said = WireText.Read(text);
            if (said == null) return true;
            int slot = WireText.Number(said, "slot");
            bool known = slot >= 0 && slot < Seats;
            switch (WireText.Text(said, "is"))
            {
                case "signal":
                    Signal(WireText.Number(said, "from"), WireText.Number(said, "line"), WireText.Text(said, "s"));
                    return false;
                case "in" when known:
                    // Every line anew: the others hear "came" and drop theirs, so no two sides can differ.
                    Clear();
                    me = slot;
                    lead = WireText.Number(said, "lead");
                    Direct.SentStraight = Direct.SentOverServer = 0;
                    if (said.TryGetValue("players", out object list) && list is List<object> players)
                        foreach (object one in players)
                            if (one is Dictionary<string, object> p && p.TryGetValue("here", out object here) && here is true)
                                Meet(WireText.Number(p, "slot"));
                    break;
                case "came" when known:
                    Meet(slot);
                    break;
                case "gone" when known:
                    Drop(slot);
                    break;
                case "leads" when known:
                    lead = slot;
                    break;
            }
            return true;
        }

        // ---- the lines ----

        private void Meet(int seat)
        {
            if (me < 0 || seat < 0 || seat >= Seats || seat == me) return;
            Drop(seat);
            Link link = links[seat] = new Link();
            if (me < seat) Fresh(seat, link, ++lines, true);
            else Say(seat, "waits for its offer");
        }

        private static void Say(int seat, string what) => Direct.Say?.Invoke("Straight line to seat " + WireText.Of(seat) + ": " + what);

        private void Fresh(int seat, Link link, int line, bool offers)
        {
            link.Peer?.Dispose();
            link.Peer = make();
            link.Line = line;
            link.Since = now();
            link.Due = -1;
            link.Sent = 0;
            link.Got = -1;
            link.Described = link.Opened = link.Told = false;
            link.CandidatesOut = link.CandidatesIn = 0;
            Say(seat, offers ? "a try begins, this side offers" : "a try begins, this side answers");
            link.HereAt = link.AnimalsAt = link.HeardAt = link.ServerHereAt = Never;
            link.DeadSince = -1;
            link.Peer?.Start(offers, Direct.Stun);
        }

        private void Drop(int seat)
        {
            links[seat]?.Peer?.Dispose();
            links[seat] = null;
        }

        private void Clear()
        {
            for (int seat = 0; seat < Seats; seat++) Drop(seat);
        }

        private void Signal(int from, int line, string signal)
        {
            if (from < 0 || from >= Seats || links[from] == null || string.IsNullOrEmpty(signal) || signal.Length > LongestSignal) return;
            Link link = links[from];
            bool current = link.Peer != null && link.Line == line;
            switch (signal[0])
            {
                case 'o' when from < me && !(current && link.Described):
                    Fresh(from, link, line, false);
                    Describe(link, signal);
                    break;
                case 'a' when me < from && current && !link.Described:
                    Describe(link, signal);
                    break;
                case 'c' when current && link.Described:
                    link.CandidatesIn++;
                    link.Peer.Signal(signal);
                    break;
                case 'c':
                    if (link.EarlyLine != line) link.Early.Clear();
                    link.EarlyLine = line;
                    if (link.Early.Count < MostEarly) link.Early.Add(signal);
                    break;
            }
        }

        private static void Describe(Link link, string description)
        {
            if (link.Peer == null) return;
            link.Described = true;
            link.Peer.Signal(description);
            if (link.EarlyLine == link.Line)
                foreach (string candidate in link.Early)
                {
                    link.CandidatesIn++;
                    link.Peer.Signal(candidate);
                }
            link.Early.Clear();
        }

        private static string Seconds(double time) => time.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        /// <summary>Tries, waits, and what the peers have to say to the other side.</summary>
        private void Tick()
        {
            double time = now();
            int open = 0;
            for (int seat = 0; seat < Seats; seat++)
            {
                Link link = links[seat];
                if (link == null) continue;
                if (link.Peer == null)
                {
                    if (link.Due >= 0 && time >= link.Due && server.State == WireState.Open) Fresh(seat, link, ++lines, true);
                    continue;
                }
                PeerState state = link.Peer.State;
                if (state == PeerState.Open)
                {
                    if (!link.Opened)
                    {
                        Say(seat, "open after " + Seconds(time - link.Since));
                        link.HeardAt = time;
                        link.ServerHereAt = Never;
                        link.DeadSince = -1;
                    }
                    link.Opened = true;
                    link.Tries = 0;
                    open++;
                }
                else if (state == PeerState.Failed || !link.Opened && time - link.Since >= TryFor)
                {
                    Say(seat, "thrown away, " + (state == PeerState.Failed ? "failed after " : "not open after ") + Seconds(time - link.Since)
                        + "; description sent " + (link.Told ? "yes" : "no") + ", came " + (link.Described ? "yes" : "no")
                        + "; candidates sent " + WireText.Of(link.CandidatesOut) + ", came " + WireText.Of(link.CandidatesIn));
                    link.Peer.Dispose();
                    link.Peer = null;
                    // Only who offers tries again; the other waits for the offer.
                    link.Due = me < seat && link.Tries < Waits.Length ? time + Waits[link.Tries++] : -1;
                    continue;
                }
                while (server.State == WireState.Open && link.Peer.TakeSignal(out string signal))
                    if (!string.IsNullOrEmpty(signal) && signal.Length <= LongestSignal)
                    {
                        if (signal[0] == 'c') link.CandidatesOut++;
                        else link.Told = true;
                        server.Send("{\"do\":\"signal\",\"to\":" + WireText.Of(seat) + ",\"line\":" + WireText.Of(link.Line) + ",\"s\":" + WireText.Quote(signal) + "}");
                    }
            }
            Direct.Lines = open;
        }

        /// <summary>Throws away an open line that brings nothing while the server keeps bringing Here from the same friend.</summary>
        private void WatchDead(double time)
        {
            for (int seat = 0; seat < Seats; seat++)
            {
                Link link = links[seat];
                if (link == null || !link.Open || !link.Opened) continue;
                if (link.ServerHereAt <= link.HeardAt || time - link.ServerHereAt > ServerFresh)
                {
                    link.DeadSince = -1;
                    continue;
                }
                if (link.DeadSince < 0)
                {
                    link.DeadSince = time;
                    continue;
                }
                if (time - link.DeadSince < DeadAfter) continue;
                Say(seat, "thrown away, silent while the server brings it after " + Seconds(time - link.Since));
                link.Peer.Dispose();
                link.Peer = null;
                link.Due = me < seat && link.Tries < Waits.Length ? time + Waits[link.Tries++] : -1;
            }
        }
    }
}
