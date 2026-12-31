using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Wildbrush.Tests
{
    /// <summary>
    /// One player's line to the play server, on 127.0.0.1. It can cut the line hard (no goodbye), keep it cut for a
    /// while, hold bytes back, halt, and cut in the middle of a message. It counts what goes through.
    /// </summary>
    internal sealed class TogetherRealProxy : IDisposable
    {
        private static readonly Stopwatch time = Stopwatch.StartNew();
        public static double Now => time.Elapsed.TotalSeconds;

        private sealed class Link
        {
            public TcpClient Game, Server;
            public volatile bool Dead;

            /// <summary>A reset, not a close: what a phone in a tunnel does.</summary>
            public void Kill()
            {
                Dead = true;
                foreach (TcpClient one in new[] { Game, Server })
                    try
                    {
                        one.LingerState = new LingerOption(true, 0);
                        one.Close();
                    }
                    catch (Exception) { }
            }
        }

        private readonly TcpListener listener;
        private readonly string host;
        private readonly int port;
        private readonly object gate = new object();
        private readonly List<Link> links = new List<Link>();
        private readonly Random random;
        private double blockedUntil, haltUntil, delay, delayDue;
        private long up, down;
        private volatile bool stopped, cutNext;

        /// <summary>20 to 400 ms of delay, changing twice a second.</summary>
        public volatile bool Unlucky;
        public int Cuts { get; private set; }
        public long Up => Interlocked.Read(ref up);
        public long Down => Interlocked.Read(ref down);
        public string Address { get; }

        public TogetherRealProxy(string host, int port, int seed)
        {
            this.host = host;
            this.port = port;
            random = new Random(seed);
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Address = "ws://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/play";
            Task.Run(Accept);
        }

        /// <summary>Cut now, and let nothing through for so long.</summary>
        public void Drop(double seconds)
        {
            lock (gate) blockedUntil = Now + seconds;
            KillAll();
        }

        public void Halt(double seconds)
        {
            lock (gate) haltUntil = Now + seconds;
        }

        /// <summary>The next piece of some length goes through half, then the line is gone.</summary>
        public void CutInTheMiddle() => cutNext = true;

        public void Calm()
        {
            cutNext = false;
            lock (gate) haltUntil = blockedUntil = 0;
        }

        private void KillAll()
        {
            lock (gate)
            {
                foreach (Link link in links) link.Kill();
                links.Clear();
            }
        }

        private async Task Accept()
        {
            while (!stopped)
            {
                try
                {
                    var link = new Link { Game = await listener.AcceptTcpClientAsync().ConfigureAwait(false) };
                    bool blocked;
                    lock (gate) blocked = Now < blockedUntil;
                    link.Server = new TcpClient();
                    if (blocked)
                    {
                        link.Kill();
                        continue;
                    }
                    await link.Server.ConnectAsync(host, port).ConfigureAwait(false);
                    link.Game.NoDelay = link.Server.NoDelay = true;
                    lock (gate) links.Add(link);
                    Pump(link, link.Game, link.Server, true);
                    Pump(link, link.Server, link.Game, false);
                }
                catch (Exception)
                {
                    if (stopped) return;
                }
            }
        }

        private double Delay()
        {
            if (!Unlucky) return 0;
            lock (gate)
            {
                if (Now >= delayDue)
                {
                    delayDue = Now + .5;
                    delay = .02 + random.NextDouble() * .38;
                }
                return delay;
            }
        }

        private void Pump(Link link, TcpClient from, TcpClient to, bool upward)
        {
            var queue = new ConcurrentQueue<(double due, byte[] bytes)>();
            var there = new SemaphoreSlim(0);
            Task.Run(async () =>
            {
                var buffer = new byte[16 * 1024];
                try
                {
                    int got;
                    while ((got = await from.GetStream().ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                    {
                        var copy = new byte[got];
                        Array.Copy(buffer, copy, got);
                        queue.Enqueue((Now + Delay(), copy));
                        there.Release();
                    }
                }
                catch (Exception) { }
                // What is under way still arrives, then the other end hears the end.
                queue.Enqueue((0, null));
                there.Release();
            });
            Task.Run(async () =>
            {
                try
                {
                    while (!link.Dead)
                    {
                        await there.WaitAsync().ConfigureAwait(false);
                        if (!queue.TryDequeue(out (double due, byte[] bytes) one)) continue;
                        if (one.bytes == null) break;
                        while (!link.Dead)
                        {
                            double wait;
                            lock (gate) wait = Math.Max(one.due, haltUntil) - Now;
                            if (wait <= 0) break;
                            await Task.Delay(Math.Max(1, (int)(Math.Min(wait, .1) * 1000))).ConfigureAwait(false);
                        }
                        if (link.Dead) break;
                        int count = one.bytes.Length;
                        bool cut = cutNext && count > 8;
                        if (cut) count /= 2;
                        await to.GetStream().WriteAsync(one.bytes, 0, count).ConfigureAwait(false);
                        if (upward) Interlocked.Add(ref up, count);
                        else Interlocked.Add(ref down, count);
                        if (!cut) continue;
                        cutNext = false;
                        Cuts++;
                        link.Kill();
                    }
                    if (!link.Dead) to.Client.Shutdown(SocketShutdown.Send);
                }
                catch (Exception)
                {
                    link.Kill();
                }
            });
        }

        public void Dispose()
        {
            stopped = true;
            listener.Stop();
            KillAll();
        }
    }
}
