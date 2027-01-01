// Straight line to a friend in a browser: its own RTCPeerConnection (no threads there).
#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One straight WebRTC line over the browser's RTCPeerConnection (BrowserPeer.jslib).</summary>
    public sealed class BrowserPeer : IPeer
    {
        [DllImport("__Internal")] private static extern int WildPeerCan();
        [DllImport("__Internal")] private static extern int WildPeerStart(int offers, string stun);
        [DllImport("__Internal")] private static extern int WildPeerState(int id);
        [DllImport("__Internal")] private static extern void WildPeerSignal(int id, string signal);
        [DllImport("__Internal")] private static extern int WildPeerNextSignal(int id);
        [DllImport("__Internal")] private static extern void WildPeerTakeSignal(int id, byte[] into);
        [DllImport("__Internal")] private static extern void WildPeerSend(int id, byte[] bytes, int offset, int count, int loose);
        [DllImport("__Internal")] private static extern int WildPeerNext(int id);
        [DllImport("__Internal")] private static extern void WildPeerTake(int id, byte[] into);
        [DllImport("__Internal")] private static extern void WildPeerClose(int id);

        private int id;
        private bool dead;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (WildPeerCan() == 0) return;
            Direct.Make = () => new BrowserPeer();
            Direct.Say = Debug.Log;
        }

        public PeerState State => dead ? PeerState.Failed : id == 0 ? PeerState.Linking : (PeerState)WildPeerState(id);

        public void Start(bool offers, string[] stun)
        {
            if (id != 0 || dead) return;
            string servers = stun == null || stun.Length == 0 ? "" : string.Join("\n", stun);
            id = WildPeerStart(offers ? 1 : 0, servers);
            if (id == 0) dead = true;
        }

        public bool TakeSignal(out string signal)
        {
            signal = null;
            if (id == 0 || dead) return false;
            int length = WildPeerNextSignal(id);
            if (length < 0) return false;
            var one = new byte[length];
            WildPeerTakeSignal(id, one);
            signal = Encoding.UTF8.GetString(one);
            return true;
        }

        public void Signal(string signal)
        {
            if (id != 0 && !dead && signal != null) WildPeerSignal(id, signal);
        }

        public void Send(ArraySegment<byte> frame, bool loose)
        {
            if (id != 0 && !dead && frame.Array != null)
                WildPeerSend(id, frame.Array, frame.Offset, frame.Count, loose ? 1 : 0);
        }

        public bool Take(out byte[] frame)
        {
            frame = null;
            if (id == 0 || dead) return false;
            int length = WildPeerNext(id);
            if (length < 0) return false;
            var one = new byte[length];
            WildPeerTake(id, one);
            frame = one;
            return true;
        }

        public void Dispose()
        {
            dead = true;
            if (id != 0) WildPeerClose(id);
            id = 0;
        }
    }
}
#endif
