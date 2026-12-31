using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// A wire that lets the page know two things the room does not say: that the line could not be had (it is
    /// tried again), and how much of the valley has come.
    /// </summary>
    public sealed class TogetherPageWire : IWire
    {
        private readonly IWire wire;
        private int length, got;
        private bool failed;

        public TogetherPageWire(IWire wire) => this.wire = wire;

        public WireState State => wire.State;

        /// <summary>A try has failed and none has worked since.</summary>
        public bool Offline
        {
            get
            {
                if (wire.State == WireState.Open) failed = false;
                else if (wire.State == WireState.Lost) failed = true;
                return failed;
            }
        }

        /// <summary>How much of the valley is here, 0 to 1.</summary>
        public float Share => length > 0 ? Math.Min(1f, got / (float)length) : 0f;

        public void Open(string address)
        {
            // The one before has failed, if the room asks for another.
            if (wire.State == WireState.Lost) failed = true;
            wire.Open(address);
        }

        public void Send(string text) => wire.Send(text);
        public void Send(ArraySegment<byte> bytes) => wire.Send(bytes);

        public bool Take(out string text, out byte[] bytes)
        {
            if (!wire.Take(out text, out bytes)) return false;
            // From the host: one byte of who, then the kind.
            if (bytes == null || bytes.Length < 2 || bytes[0] != 0) return true;
            var kind = (TogetherKind)bytes[1];
            if (kind == TogetherKind.Welcome)
            {
                var payload = new byte[bytes.Length - 1];
                Array.Copy(bytes, 1, payload, 0, payload.Length);
                if (TogetherMessages.TryWelcome(payload, out TogetherWelcome welcome))
                {
                    length = welcome.Length;
                    got = 0;
                }
            }
            else if (kind == TogetherKind.Piece) got += bytes.Length - 2;
            return true;
        }

        public void Dispose() => wire.Dispose();
    }
}
