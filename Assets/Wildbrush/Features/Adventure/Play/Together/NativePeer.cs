#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// <see cref="IPeer"/> for PC, Windows and Android over the C interface of libdatachannel
    /// (Assets/Plugins/DataChannel, made by tools/native/datachannel.sh).
    /// The library calls back on its own threads: those only fill queues and flags, under a lock, and a
    /// callback finds its peer by a number, so one that comes late finds nothing.
    /// </summary>
    public sealed class NativePeer : IPeer
    {
        const string Lib = "datachannel";
        const int LongestFrame = 16 * 1024;
        const int Waiting = 1024;
        const int RtcFailed = 4, RtcClosed = 5;

        static readonly Dictionary<int, NativePeer> Living = new Dictionary<int, NativePeer>();
        static int lastNumber;

        readonly object gate = new object();
        readonly Queue<string> signals = new Queue<string>();
        readonly Queue<byte[]> frames = new Queue<byte[]>();
        readonly List<string> early = new List<string>();
        readonly int number;
        int pc = -1, whole = -1, loose = -1;
        bool offering, remoteSet, disposed;
        volatile bool failed, wholeOpen, looseOpen;

        public PeerState State =>
            disposed || failed ? PeerState.Failed : wholeOpen && looseOpen ? PeerState.Open : PeerState.Linking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Offer()
        {
            if (!Loads(out var why))
            {
                Debug.Log("No straight lines here, everything goes over the server: " + why);
                return;
            }
            Direct.Make = () => new NativePeer();
            Direct.Say = Debug.Log;
            // No callback may come while the runtime goes down.
            Application.quitting += DisposeAll;
        }

        /// <summary>Whether the library is there and answers.</summary>
        public static bool Loads(out string why)
        {
            why = null;
            try
            {
                rtcIsOpen(-1);
                return true;
            }
            catch (Exception e)
            {
                why = e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        public NativePeer()
        {
            lock (Living)
            {
                number = ++lastNumber;
                Living.Add(number, this);
            }
        }

        public void Start(bool offers, string[] stun)
        {
            if (disposed || pc >= 0 || failed) return;
            offering = offers;
            var texts = new List<IntPtr>();
            var list = IntPtr.Zero;
            try
            {
                var count = stun?.Length ?? 0;
                if (count > 0) list = Marshal.AllocHGlobal(IntPtr.Size * count);
                for (var i = 0; i < count; i++)
                {
                    texts.Add(Marshal.StringToHGlobalAnsi(stun[i]));
                    Marshal.WriteIntPtr(list, IntPtr.Size * i, texts[i]);
                }
                // Without this a channel made here would start an offer of its own, also on the waiting side.
                var config = new Configuration { iceServers = list, iceServersCount = count, disableAutoNegotiation = 1 };
                pc = rtcCreatePeerConnection(ref config);
                if (pc < 0)
                {
                    failed = true;
                    return;
                }
                // Before the channels: they take the pointer over from their connection.
                rtcSetUserPointer(pc, (IntPtr)number);
                Check(rtcSetLocalDescriptionCallback(pc, DescriptionMade));
                Check(rtcSetLocalCandidateCallback(pc, CandidateFound));
                Check(rtcSetStateChangeCallback(pc, StateChanged));
                whole = Channel("whole", 0, false);
                loose = Channel("loose", 1, true);
                if (offers && !failed) Check(rtcSetLocalDescription(pc, "offer"));
            }
            finally
            {
                foreach (var text in texts) Marshal.FreeHGlobal(text);
                if (list != IntPtr.Zero) Marshal.FreeHGlobal(list);
            }
        }

        int Channel(string label, ushort stream, bool lossy)
        {
            var init = new ChannelInit { negotiated = 1, manualStream = 1, stream = stream };
            if (lossy)
            {
                init.unordered = 1;
                init.unreliable = 1;  // with maxRetransmits 0
            }
            var channel = rtcCreateDataChannelEx(pc, label, ref init);
            if (channel < 0)
            {
                failed = true;
                return -1;
            }
            rtcSetUserPointer(channel, (IntPtr)number);
            Check(rtcSetOpenCallback(channel, Opened));
            Check(rtcSetClosedCallback(channel, Closed));
            Check(rtcSetMessageCallback(channel, Came));
            return channel;
        }

        void Check(int result)
        {
            if (result < 0) failed = true;
        }

        public bool TakeSignal(out string signal)
        {
            lock (gate)
            {
                signal = signals.Count > 0 ? signals.Dequeue() : null;
                return signal != null;
            }
        }

        public void Signal(string signal)
        {
            if (disposed || failed || pc < 0 || string.IsNullOrEmpty(signal)) return;
            var rest = signal.Substring(1);
            switch (signal[0])
            {
                case 'o' when !offering && !remoteSet:
                    Remote(rest, "offer");
                    if (!failed) Check(rtcSetLocalDescription(pc, "answer"));
                    break;
                case 'a' when offering && !remoteSet:
                    Remote(rest, "answer");
                    break;
                case 'c':
                    if (remoteSet) Candidate(rest);
                    else if (early.Count < 64) early.Add(rest);
                    break;
            }
        }

        void Remote(string sdp, string type)
        {
            Check(rtcSetRemoteDescription(pc, sdp, type));
            if (failed) return;
            remoteSet = true;
            foreach (var candidate in early) Candidate(candidate);
            early.Clear();
        }

        void Candidate(string text)
        {
            var cut = text.IndexOf('\n');
            // One that cannot be read is left out; the others may still do.
            if (cut >= 0 && cut + 1 < text.Length)
                rtcAddRemoteCandidate(pc, text.Substring(cut + 1), text.Substring(0, cut));
        }

        public void Send(ArraySegment<byte> frame, bool lossy)
        {
            if (State != PeerState.Open || frame.Array == null || frame.Count == 0 || frame.Count > LongestFrame) return;
            var pin = GCHandle.Alloc(frame.Array, GCHandleType.Pinned);
            try
            {
                // A refused message is like a lost one; a line that is gone says so by its callbacks.
                rtcSendMessage(lossy ? loose : whole, IntPtr.Add(pin.AddrOfPinnedObject(), frame.Offset), frame.Count);
            }
            finally
            {
                pin.Free();
            }
        }

        public bool Take(out byte[] frame)
        {
            lock (gate)
            {
                frame = frames.Count > 0 ? frames.Dequeue() : null;
                return frame != null;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            lock (Living) Living.Remove(number);
            // Outside every lock: taking a callback away waits for one that is running now.
            Drop(whole);
            Drop(loose);
            if (pc >= 0)
            {
                rtcSetLocalDescriptionCallback(pc, null);
                rtcSetLocalCandidateCallback(pc, null);
                rtcSetStateChangeCallback(pc, null);
                rtcDeletePeerConnection(pc);
            }
            pc = whole = loose = -1;
            lock (gate)
            {
                signals.Clear();
                frames.Clear();
            }
        }

        static void Drop(int channel)
        {
            if (channel < 0) return;
            rtcSetOpenCallback(channel, null);
            rtcSetClosedCallback(channel, null);
            rtcSetMessageCallback(channel, null);
            rtcDeleteDataChannel(channel);
        }

        static void DisposeAll()
        {
            List<NativePeer> all;
            lock (Living) all = new List<NativePeer>(Living.Values);
            foreach (var peer in all) peer.Dispose();
        }

        // Callbacks: on the library's threads. Nothing of Unity's here, and no exception may get out.

        static NativePeer Of(IntPtr pointer)
        {
            lock (Living) return Living.TryGetValue((int)pointer, out var peer) ? peer : null;
        }

        void Queue(string signal)
        {
            lock (gate) signals.Enqueue(signal);
        }

        [MonoPInvokeCallback(typeof(TextPair))]
        static void OnDescription(int id, IntPtr sdp, IntPtr type, IntPtr pointer)
        {
            try
            {
                var kind = Marshal.PtrToStringAnsi(type);
                if (kind == "offer" || kind == "answer")
                    Of(pointer)?.Queue((kind == "offer" ? "o" : "a") + Marshal.PtrToStringAnsi(sdp));
            }
            catch (Exception)
            {
                // Would take the game down with it.
            }
        }

        [MonoPInvokeCallback(typeof(TextPair))]
        static void OnCandidate(int id, IntPtr candidate, IntPtr mid, IntPtr pointer)
        {
            try
            {
                Of(pointer)?.Queue("c" + Marshal.PtrToStringAnsi(mid) + "\n" + Marshal.PtrToStringAnsi(candidate));
            }
            catch (Exception)
            {
            }
        }

        [MonoPInvokeCallback(typeof(StateCallback))]
        static void OnState(int id, int state, IntPtr pointer)
        {
            try
            {
                var peer = Of(pointer);
                // Disconnected is not the end: the line may find itself again.
                if (peer != null && (state == RtcFailed || state == RtcClosed)) peer.failed = true;
            }
            catch (Exception)
            {
            }
        }

        [MonoPInvokeCallback(typeof(ChannelCallback))]
        static void OnOpen(int id, IntPtr pointer)
        {
            try
            {
                var peer = Of(pointer);
                if (peer == null) return;
                // By stream, not by id: the callback may come before the id is back from creating.
                if (rtcGetDataChannelStream(id) == 0) peer.wholeOpen = true;
                else peer.looseOpen = true;
            }
            catch (Exception)
            {
            }
        }

        [MonoPInvokeCallback(typeof(ChannelCallback))]
        static void OnClosed(int id, IntPtr pointer)
        {
            try
            {
                var peer = Of(pointer);
                if (peer != null) peer.failed = true;
            }
            catch (Exception)
            {
            }
        }

        [MonoPInvokeCallback(typeof(MessageCallback))]
        static void OnMessage(int id, IntPtr message, int size, IntPtr pointer)
        {
            try
            {
                // A negative size is a text: not ours.
                if (size <= 0 || size > LongestFrame) return;
                var peer = Of(pointer);
                if (peer == null) return;
                var frame = new byte[size];
                Marshal.Copy(message, frame, 0, size);
                lock (peer.gate)
                {
                    if (peer.frames.Count >= Waiting) peer.frames.Dequeue();
                    peer.frames.Enqueue(frame);
                }
            }
            catch (Exception)
            {
            }
        }

        // include/rtc/rtc.h of v0.25.1.

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void TextPair(int id, IntPtr first, IntPtr second, IntPtr pointer);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void StateCallback(int id, int state, IntPtr pointer);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void ChannelCallback(int id, IntPtr pointer);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void MessageCallback(int id, IntPtr message, int size, IntPtr pointer);

        static readonly TextPair DescriptionMade = OnDescription, CandidateFound = OnCandidate;
        static readonly StateCallback StateChanged = OnState;
        static readonly ChannelCallback Opened = OnOpen, Closed = OnClosed;
        static readonly MessageCallback Came = OnMessage;

        /// <summary>rtcConfiguration; a C bool is a byte.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct Configuration
        {
            public IntPtr iceServers;
            public int iceServersCount;
            public IntPtr proxyServer, bindAddress;
            public int certificateType;
            public IntPtr certificatePemFile, keyPemFile, keyPemPass;
            public int iceTransportPolicy;
            public byte enableIceTcp, enableIceUdpMux, disableAutoNegotiation, forceMediaTransport;
            public ushort portRangeBegin, portRangeEnd;
            public int mtu, maxMessageSize;
            public byte disableFingerprintVerification;
        }

        /// <summary>rtcDataChannelInit with its rtcReliability laid flat.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct ChannelInit
        {
            public byte unordered, unreliable;
            public uint maxPacketLifeTime, maxRetransmits;
            public IntPtr protocol;
            public byte negotiated, manualStream;
            public ushort stream;
        }

        const CallingConvention C = CallingConvention.Cdecl;

        [DllImport(Lib, CallingConvention = C)] static extern int rtcCreatePeerConnection(ref Configuration config);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcDeletePeerConnection(int pc);
        [DllImport(Lib, CallingConvention = C)] static extern void rtcSetUserPointer(int id, IntPtr pointer);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetLocalDescriptionCallback(int pc, TextPair cb);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetLocalCandidateCallback(int pc, TextPair cb);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetStateChangeCallback(int pc, StateCallback cb);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetLocalDescription(int pc, string type);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetRemoteDescription(int pc, string sdp, string type);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcAddRemoteCandidate(int pc, string candidate, string mid);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcCreateDataChannelEx(int pc, string label, ref ChannelInit init);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcDeleteDataChannel(int dc);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcGetDataChannelStream(int dc);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetOpenCallback(int id, ChannelCallback cb);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetClosedCallback(int id, ChannelCallback cb);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSetMessageCallback(int id, MessageCallback cb);
        [DllImport(Lib, CallingConvention = C)] static extern int rtcSendMessage(int id, IntPtr data, int size);
        [DllImport(Lib, CallingConvention = C)]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool rtcIsOpen(int id);
    }
}
#endif
