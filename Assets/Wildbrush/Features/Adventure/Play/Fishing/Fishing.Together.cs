using System.Globalization;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    // Playing together: each fishes for themselves; the others see the float and hear of the catch.
    public sealed partial class Fishing : IJoinsRoom
    {
        private const float TellEvery = .2f, StillEvery = 2f;

        private sealed class Theirs
        {
            public GameObject Root;
            public FishingLine Line;
            public Vector3 At, To;
            public bool Out;
        }

        private TogetherSession room;
        private readonly Theirs[] theirs = new Theirs[4];
        private float tellIn, toldAgo;
        private bool toldOut;
        private Vector3 toldAt;

        void IJoinsRoom.Join(TogetherSession session)
        {
            room = session;
            session.Stepped += Stepped;
            session.Part += Received;
        }

        private void Stepped(float step)
        {
            if (line == null) return;
            Show(step);
            toldAgo += step;
            if ((tellIn += step) < TellEvery || room.HereCount < 2) return;
            tellIn = 0f;
            // Also now and then while it lies still: somebody may just have come.
            if (Out == toldOut && (!Out || (floatAt - toldAt).sqrMagnitude < .0025f && toldAgo < StillEvery)) return;
            toldOut = Out;
            toldAt = floatAt;
            toldAgo = 0f;
            room.SendPart(room.IsHost ? -1 : 0, new SharedLine { Slot = room.Slot, Out = Out, X = floatAt.x, Y = floatAt.y, Z = floatAt.z }.Write());
        }

        private void TellCatch()
        {
            if (room != null && room.Phase == TogetherPhase.Playing)
                room.SendPart(room.IsHost ? -1 : 0, new SharedLine { Slot = room.Slot, Caught = true, Fish = kind.Id, Kg = (float)kg }.Write());
        }

        private void Received(int from, byte[] payload)
        {
            if (payload[0] == SharedKind.Hole) ReceivedHole(payload);
            if (payload[0] != SharedKind.Line || !SharedLine.Receive(room, from, payload, out SharedLine said)) return;
            Friend friend = FriendAt(said.Slot);
            if (friend == null) return;
            if (said.Caught)
            {
                Play.Say(friend.Name + " caught a " + Items.Of(said.Fish).Name.ToLowerInvariant() + ", "
                    + said.Kg.ToString("0.0", CultureInfo.InvariantCulture) + " kg", 3f);
                return;
            }
            Theirs one = theirs[said.Slot] ??= new Theirs();
            var at = new Vector3(said.X, said.Y, said.Z);
            if (!one.Out) one.At = at;
            one.To = at;
            one.Out = said.Out;
        }

        private Friend FriendAt(int slot)
        {
            foreach (Friend friend in room.Friends)
                if (friend.Slot == slot)
                    return friend;
            return null;
        }

        /// <summary>The floats of the others, also under a page.</summary>
        private void Show(float step)
        {
            if (Play.Camera == null) return;
            Vector3 eye = Play.Camera.transform.position;
            for (int slot = 0; slot < 4; slot++)
            {
                Theirs one = theirs[slot];
                if (one == null) continue;
                Friend friend = FriendAt(slot);
                bool on = one.Out && friend != null && friend.Here && friend.Seen && (one.At - eye).sqrMagnitude < 120f * 120f;
                if (one.Line == null)
                {
                    if (!on) continue;
                    one.Root = new GameObject("Line of a friend");
                    one.Root.transform.SetParent(Play.Root, false);
                    one.Line = new FishingLine(one.Root.transform);
                }
                one.Line.Show(on);
                if (!on) continue;
                one.At = Vector3.Lerp(one.At, one.To, 1f - Mathf.Exp(-8f * step));
                one.Line.Draw(new Vector3(friend.X, friend.Y + 1.6f, friend.Z), one.At, .4f, 0f, one.At.y, eye, step);
                one.Line.Float(one.At, Vector3.zero, eye);
            }
        }

        private void EndShared()
        {
            if (room != null)
            {
                room.Stepped -= Stepped;
                room.Part -= Received;
                room = null;
            }
            for (int slot = 0; slot < 4; slot++)
            {
                if (theirs[slot]?.Line != null)
                {
                    theirs[slot].Line.End();
                    Object.Destroy(theirs[slot].Root);
                }
                theirs[slot] = null;
            }
        }
    }
}
