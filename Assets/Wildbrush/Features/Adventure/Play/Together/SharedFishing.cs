using System;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One player's line as the others see it, or what was on it (kind 35).</summary>
    public struct SharedLine
    {
        public int Slot;
        /// <summary>A catch; else where the float is.</summary>
        public bool Caught;
        public bool Out;
        public float X, Y, Z;
        public string Fish;
        public float Kg;

        public byte[] Write()
        {
            var bytes = new MemoryStream();
            var to = new BinaryWriter(bytes);
            to.Write(SharedKind.Line);
            to.Write((byte)Slot);
            to.Write(Caught);
            to.Write(Out);
            to.Write(X);
            to.Write(Y);
            to.Write(Z);
            to.Write(Fish ?? "");
            to.Write(Kg);
            to.Flush();
            return bytes.ToArray();
        }

        public static bool TryRead(byte[] payload, out SharedLine line)
        {
            line = default;
            if (payload == null || payload.Length < 2 || payload[0] != SharedKind.Line) return false;
            try
            {
                var from = new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1));
                line = new SharedLine
                {
                    Slot = from.ReadByte(), Caught = from.ReadBoolean(), Out = from.ReadBoolean(), X = from.ReadSingle(),
                    Y = from.ReadSingle(), Z = from.ReadSingle(), Fish = from.ReadString(), Kg = from.ReadSingle(),
                };
                float sum = line.X + line.Y + line.Z + line.Kg;
                return line.Slot < 4 && !float.IsNaN(sum) && !float.IsInfinity(sum);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// Takes a line from the wire. The host sets the sender's place itself and tells the other guests; a
        /// guest is never told of itself.
        /// </summary>
        public static bool Receive(TogetherSession session, int from, byte[] payload, out SharedLine line)
        {
            if (!TryRead(payload, out line)) return false;
            if (!session.IsHost) return line.Slot != session.Slot;
            line.Slot = from;
            byte[] on = line.Write();
            for (int slot = 0; slot < 4; slot++)
                if (slot != from)
                    session.SendPart(slot, on);
            return true;
        }
    }
}
