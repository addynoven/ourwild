using System;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What one player is doing that others can join (kind 39). Where they stand comes with their pose.</summary>
    public struct SharedDeed
    {
        public const byte None = 0, Boat = 1, Rope = 2, Log = 3, Wave = 4, Point = 5;

        public int Slot;
        public byte Doing;
        /// <summary>Boat: its number among the world's things. Gestures: a count, so that each is played once.</summary>
        public int Thing;
        /// <summary>Rope: its lower end. Point: the spot pointed at, with <see cref="Y"/>.</summary>
        public float X, Y, Z;

        public byte[] Write()
        {
            var bytes = new MemoryStream();
            var to = new BinaryWriter(bytes);
            to.Write(SharedKind.Deed);
            to.Write((byte)Slot);
            to.Write(Doing);
            to.Write(Thing);
            to.Write(X);
            to.Write(Y);
            to.Write(Z);
            to.Flush();
            return bytes.ToArray();
        }

        public static bool TryRead(byte[] payload, out SharedDeed deed)
        {
            deed = default;
            if (payload == null || payload.Length < 2 || payload[0] != SharedKind.Deed) return false;
            try
            {
                var from = new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1));
                deed = new SharedDeed { Slot = from.ReadByte(), Doing = from.ReadByte(), Thing = from.ReadInt32(), X = from.ReadSingle(), Y = from.ReadSingle(), Z = from.ReadSingle() };
                float sum = deed.X + deed.Y + deed.Z;
                return deed.Slot < 4 && deed.Doing <= Point && !float.IsNaN(sum) && !float.IsInfinity(sum);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException)
            {
                return false;
            }
        }

        /// <summary>The host sets the sender's place itself and tells the other guests.</summary>
        public static bool Receive(TogetherSession session, int from, byte[] payload, out SharedDeed deed)
        {
            if (!TryRead(payload, out deed)) return false;
            if (!session.IsHost) return deed.Slot != session.Slot;
            deed.Slot = from;
            byte[] on = deed.Write();
            for (int slot = 0; slot < 4; slot++)
                if (slot != from)
                    session.SendPart(slot, on);
            return true;
        }
    }
}
