#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The wire over a WebSocket. Connecting, sending and receiving happen off the main thread: no call here
    /// waits. <see cref="Open"/> may be called again after <see cref="WireState.Lost"/>.
    /// </summary>
    public sealed class SocketWire : IWire
    {
        private const int LargestMessage = 128 * 1024;

        /// <summary>One connection; a new one for every try, so that an old one never speaks into the new.</summary>
        private sealed class Line
        {
            public readonly ClientWebSocket Socket = new ClientWebSocket();
            public readonly CancellationTokenSource Stop = new CancellationTokenSource();
            public readonly ConcurrentQueue<(byte[] bytes, bool text)> Out = new ConcurrentQueue<(byte[], bool)>();
            public readonly ConcurrentQueue<(string text, byte[] bytes)> In = new ConcurrentQueue<(string, byte[])>();
            public readonly SemaphoreSlim Due = new SemaphoreSlim(0);
            public volatile WireState State = WireState.Opening;
        }

        private Line line;

        public WireState State => line?.State ?? WireState.Closed;

        public void Open(string address)
        {
            Dispose();
            var fresh = line = new Line();
            Task.Run(() => Run(fresh, address));
        }

        public void Send(string text) => Put(Encoding.UTF8.GetBytes(text), true);

        public void Send(ArraySegment<byte> bytes)
        {
            var copy = new byte[bytes.Count];
            Array.Copy(bytes.Array, bytes.Offset, copy, 0, bytes.Count);
            Put(copy, false);
        }

        private void Put(byte[] bytes, bool text)
        {
            Line now = line;
            if (now == null || now.State != WireState.Open) return;
            now.Out.Enqueue((bytes, text));
            now.Due.Release();
        }

        public bool Take(out string text, out byte[] bytes)
        {
            text = null;
            bytes = null;
            if (line == null || !line.In.TryDequeue(out (string text, byte[] bytes) one)) return false;
            text = one.text;
            bytes = one.bytes;
            return true;
        }

        /// <summary>For tests: the line is cut as a lost one is. Nothing more goes out and nothing is said.</summary>
        internal void Cut()
        {
            Line old = line;
            if (old == null) return;
            old.State = WireState.Lost;
            old.Stop.Cancel();
            try { old.Socket.Abort(); }
            catch (Exception) { }
        }

        /// <summary>Says goodbye behind our back and returns at once.</summary>
        public void Dispose()
        {
            Line old = line;
            line = null;
            if (old == null) return;
            old.State = WireState.Closed;
            // What was sent last (a "leave", the bag) still goes out; a dead line is cut after a second.
            old.Stop.CancelAfter(1000);
            old.Out.Enqueue((null, false));
            old.Due.Release();
        }

        private static async Task Run(Line line, string address)
        {
            try
            {
                await line.Socket.ConnectAsync(new Uri(address), line.Stop.Token).ConfigureAwait(false);
                if (line.State != WireState.Opening) return;
                line.State = WireState.Open;
                Task sending = Sending(line);
                await Receiving(line).ConfigureAwait(false);
                // The sender waits for work: wake it so that it ends too.
                if (line.State != WireState.Closed) line.Stop.Cancel();
                await sending.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // A wrong address, no net, a cut line: all the same to the game, which sees Lost and tries again.
            }
            finally
            {
                if (line.State != WireState.Closed) line.State = WireState.Lost;
                try { line.Socket.Dispose(); }
                catch (Exception) { }
            }
        }

        private static async Task Sending(Line line)
        {
            try
            {
                while (!line.Stop.IsCancellationRequested)
                {
                    await line.Due.WaitAsync(line.Stop.Token).ConfigureAwait(false);
                    if (!line.Out.TryDequeue(out (byte[] bytes, bool text) one)) continue;
                    if (one.bytes == null)
                    {
                        await line.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", line.Stop.Token).ConfigureAwait(false);
                        return;
                    }
                    await line.Socket.SendAsync(new ArraySegment<byte>(one.bytes), one.text ? WebSocketMessageType.Text : WebSocketMessageType.Binary,
                        true, line.Stop.Token).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                if (line.State != WireState.Closed) line.State = WireState.Lost;
                line.Stop.Cancel();
            }
        }

        private static async Task Receiving(Line line)
        {
            var piece = new byte[16 * 1024];
            var whole = new MemoryStream();
            while (!line.Stop.IsCancellationRequested)
            {
                WebSocketReceiveResult got = await line.Socket.ReceiveAsync(new ArraySegment<byte>(piece), line.Stop.Token).ConfigureAwait(false);
                if (got.MessageType == WebSocketMessageType.Close || whole.Length + got.Count > LargestMessage) return;
                whole.Write(piece, 0, got.Count);
                if (!got.EndOfMessage) continue;
                if (got.MessageType == WebSocketMessageType.Text) line.In.Enqueue((Encoding.UTF8.GetString(whole.ToArray()), null));
                else line.In.Enqueue((null, whole.ToArray()));
                whole.SetLength(0);
            }
        }
    }
}
#endif
