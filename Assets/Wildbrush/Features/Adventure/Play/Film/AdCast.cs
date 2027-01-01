#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Three friends who are no other games: a wire in memory says to a real <see cref="TogetherSession"/> what the
    /// server and their games would say, so that poses and deeds come in the way they always do. We lead, in seat 0.
    /// </summary>
    internal sealed class AdCast : IWire, IStore
    {
        public const int Friends = 3;
        private static readonly string[] Names = { "Ada", "Ben", "Cleo" };

        private readonly Queue<(string text, byte[] bytes)> coming = new Queue<(string, byte[])>();
        private readonly TogetherSession session;
        private readonly SharedDeed[] deeds = new SharedDeed[4];

        public WireState State { get; private set; }
        /// <summary>Where each seat was last put.</summary>
        public readonly Vector3[] Stands = new Vector3[Friends + 1];

        public AdCast(AdventurePlay play, string folder, string code)
        {
            session = TogetherSession.Share(this, "adfilm", this, new ValleyFiles(Path.Combine(folder, "valley")), code, "Film", "film", play.State);
            Valley.Stage(session);
            play.Get<Together>().Stage(session);
            Step(0f);
            Step(0f);
            if (session.Phase != TogetherPhase.Playing) throw new InvalidOperationException("the friends did not come");
            for (int slot = 1; slot <= Friends; slot++)
            {
                From(slot, TogetherMessages.Am(slot));
                From(slot, TogetherMessages.Ready());
                Away(slot);
            }
            Step(0f);
        }

        public void Step(float seconds) => session.Update(seconds);

        /// <summary>Where one of the friends (seat 1 to 3) is in this frame.</summary>
        public void Pose(int slot, Vector3 at, float yaw, TogetherFlags flags = TogetherFlags.None, string held = "", string deed = "")
        {
            Stands[slot] = at;
            From(slot, TogetherMessages.Here(new TogetherPose
            {
                X = at.x, Y = at.y, Z = at.z, Yaw = Mathf.DeltaAngle(0f, yaw), Pitch = 0f, Held = held, Deed = deed, Flags = flags,
            }));
        }

        /// <summary>Out of the picture: far under the land.</summary>
        public void Away(int slot) => Pose(slot, new Vector3(slot * 20f, -500f, 900f), 0f);

        /// <summary>A gesture or a hand on the boat, as the friend's game tells it.</summary>
        public void Does(int slot, byte doing, int thing = 0, Vector3 at = default)
        {
            deeds[slot] = new SharedDeed { Slot = slot, Doing = doing, Thing = doing >= SharedDeed.Wave ? deeds[slot].Thing + 1 : thing, X = at.x, Y = at.y, Z = at.z };
            From(slot, deeds[slot].Write());
        }

        /// <summary>The friend's part of the old car, as its game tells it.</summary>
        public void Car(in SharedCar car) => From(car.Slot, car.Write());

        /// <summary>What a friend did that others hear of: a fire stoked, and its sparks.</summary>
        public void Told(int slot, string what, Vector3 at) =>
            From(slot, TogetherMessages.Told(new TogetherTold { What = what, Which = "", Amount = 1f, X = at.x, Y = at.y, Z = at.z }));

        private void From(int slot, byte[] payload)
        {
            var frame = new byte[payload.Length + 1];
            frame[0] = (byte)slot;
            Array.Copy(payload, 0, frame, 1, payload.Length);
            coming.Enqueue((null, frame));
        }

        // ---- the server, as far as the session asks it ----

        void IWire.Open(string address) => State = WireState.Open;

        void IWire.Send(string text)
        {
            if (!text.Contains("\"enter\"")) return;
            var said = new StringBuilder("{\"is\":\"in\",\"slot\":0,\"lead\":0,\"turn\":1,\"passed\":0,\"away\":0,\"players\":[");
            for (int slot = 1; slot <= Friends; slot++)
                said.Append(slot > 1 ? "," : "").Append("{\"slot\":").Append(slot).Append(",\"name\":\"").Append(Names[slot - 1]).Append("\",\"here\":true}");
            coming.Enqueue((said.Append("]}").ToString(), null));
        }

        void IWire.Send(ArraySegment<byte> bytes) { }

        bool IWire.Take(out string text, out byte[] bytes)
        {
            (text, bytes) = coming.Count > 0 ? coming.Dequeue() : (null, null);
            return text != null || bytes != null;
        }

        void IDisposable.Dispose() => State = WireState.Closed;

        Task<StoreAnswer> IStore.Ask(string method, string path, byte[] body) => Task.FromResult(new StoreAnswer { Status = 200 });
    }
}
#endif
