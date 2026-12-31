using System;

namespace Wildbrush.Adventure.Play
{
    public enum WireState
    {
        Closed, Opening, Open, Lost,
    }

    /// <summary>One connection to the play server (docs/adventure-together.md, section 5).</summary>
    public interface IWire : IDisposable
    {
        WireState State { get; }
        void Open(string address);
        void Send(string text);
        void Send(ArraySegment<byte> bytes);
        /// <summary>One message, false when none. Main thread.</summary>
        bool Take(out string text, out byte[] bytes);
    }
}
