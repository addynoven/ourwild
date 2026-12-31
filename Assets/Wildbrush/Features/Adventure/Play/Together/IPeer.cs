using System;

namespace Wildbrush.Adventure.Play
{
    public enum PeerState
    {
        Linking, Open, Failed,
    }

    /// <summary>
    /// A straight line to one friend's game (docs/adventure-direct.md). Main thread only; what happens on
    /// others is queued. Failed is for good: a new try is a new peer.
    /// </summary>
    public interface IPeer : IDisposable
    {
        PeerState State { get; }
        /// <summary>Once, first. One of the two offers, the other waits for the offer.</summary>
        void Start(bool offers, string[] stun);
        /// <summary>A text for the other side's <see cref="Signal"/> (description or candidate), false when none.</summary>
        bool TakeSignal(out string signal);
        void Signal(string signal);
        /// <summary>One whole message, at most 16 KB. Loose: may get lost and is never sent again.</summary>
        void Send(ArraySegment<byte> frame, bool loose);
        /// <summary>One message that came, false when none.</summary>
        bool Take(out byte[] frame);
    }

    /// <summary>What there is for straight lines on this machine, and how it goes.</summary>
    public static class Direct
    {
        /// <summary>Set by the platform's part before the first scene; null: everything goes over the server.</summary>
        public static Func<IPeer> Make;
        /// <summary>One line for the log about how the straight lines go; never an address or a description.</summary>
        public static Action<string> Say;
        public static readonly string[] Stun = { "stun:stun.cloudflare.com:3478" };

        /// <summary>Friends with an open straight line now, and messages sent either way since coming in.</summary>
        public static int Lines;
        public static long SentStraight, SentOverServer;
    }
}
