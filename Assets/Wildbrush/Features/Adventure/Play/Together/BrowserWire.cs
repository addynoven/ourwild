// Playing together in a browser: its own WebSocket, and the valley packed a little a frame (no threads there).
#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The wire over the browser's WebSocket (BrowserWire.jslib); the same rules as SocketWire.</summary>
    public sealed class BrowserWire : IWire
    {
        [DllImport("__Internal")] private static extern int WildWireOpen(string address);
        [DllImport("__Internal")] private static extern int WildWireState(int id);
        [DllImport("__Internal")] private static extern void WildWireSend(int id, byte[] bytes, int offset, int count, int text);
        [DllImport("__Internal")] private static extern int WildWireNext(int id);
        [DllImport("__Internal")] private static extern int WildWireTake(int id, byte[] into);
        [DllImport("__Internal")] private static extern void WildWireClose(int id);

        private int id;

        public WireState State => id == 0 ? WireState.Closed : (WireState)WildWireState(id);

        public void Open(string address)
        {
            Dispose();
            id = WildWireOpen(address);
        }

        public void Send(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            if (id != 0) WildWireSend(id, bytes, 0, bytes.Length, 1);
        }

        public void Send(ArraySegment<byte> bytes)
        {
            if (id != 0 && bytes.Array != null) WildWireSend(id, bytes.Array, bytes.Offset, bytes.Count, 0);
        }

        public bool Take(out string text, out byte[] bytes)
        {
            text = null;
            bytes = null;
            if (id == 0) return false;
            int length = WildWireNext(id);
            if (length < 0) return false;
            var one = new byte[length];
            if (WildWireTake(id, one) != 0) text = Encoding.UTF8.GetString(one);
            else bytes = one;
            return true;
        }

        public void Dispose()
        {
            if (id != 0) WildWireClose(id);
            id = 0;
        }
    }

    /// <summary>A world packed into bytes beside the game: a few milliseconds of it in every frame.</summary>
    public sealed class BrowserPacking : MonoBehaviour
    {
        private const double AFrame = 4; // milliseconds
        private readonly TaskCompletionSource<byte[]> done = new TaskCompletionSource<byte[]>();
        private IEnumerator<bool> writing;
        private string path;

        /// <param name="world">A copy that nobody changes meanwhile (<see cref="WorldData.Beside"/>).</param>
        public static Task<byte[]> Pack(WorldData world, string path)
        {
            var packing = new GameObject("Packing").AddComponent<BrowserPacking>();
            DontDestroyOnLoad(packing.gameObject);
            packing.path = path;
            packing.writing = WorldStore.Writing(world, path).GetEnumerator();
            return packing.done.Task;
        }

        private void Update()
        {
            try
            {
                if (WorldStore.Step(writing, AFrame)) return;
                writing.Dispose();
                byte[] bytes = File.ReadAllBytes(path);
                File.Delete(path);
                done.TrySetResult(bytes);
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Debug.LogWarning("could not pack the valley: " + e.Message);
                done.TrySetException(e);
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            writing?.Dispose();
            done.TrySetCanceled();
        }
    }
}
#endif
