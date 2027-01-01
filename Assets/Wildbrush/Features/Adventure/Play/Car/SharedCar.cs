using System;
using System.IO;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One player's seat in the car; from the one in seat 0 also where the car is (kind 38).</summary>
    public struct SharedCar
    {
        public const byte NoSeat = 255;
        public int Slot;
        public byte Seat;
        public float X, Z, Yaw, Speed, Steer;

        public byte[] Write()
        {
            var bytes = new MemoryStream();
            var to = new BinaryWriter(bytes);
            to.Write(SharedKind.Car);
            to.Write((byte)Slot);
            to.Write(Seat);
            to.Write(X);
            to.Write(Z);
            to.Write(Yaw);
            to.Write(Speed);
            to.Write(Steer);
            to.Flush();
            return bytes.ToArray();
        }

        public static bool TryRead(byte[] payload, out SharedCar car)
        {
            car = default;
            if (payload == null || payload.Length < 2 || payload[0] != SharedKind.Car) return false;
            try
            {
                var from = new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1));
                car = new SharedCar
                {
                    Slot = from.ReadByte(), Seat = from.ReadByte(), X = from.ReadSingle(), Z = from.ReadSingle(),
                    Yaw = from.ReadSingle(), Speed = from.ReadSingle(), Steer = from.ReadSingle(),
                };
                float sum = car.X + car.Z + car.Yaw + car.Speed + car.Steer;
                return car.Slot < 4 && (car.Seat < 4 || car.Seat == NoSeat) && !float.IsNaN(sum) && !float.IsInfinity(sum);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException)
            {
                return false;
            }
        }

        /// <summary>The host sets the sender's place itself and tells the other guests.</summary>
        public static bool Receive(TogetherSession session, int from, byte[] payload, out SharedCar car)
        {
            if (!TryRead(payload, out car)) return false;
            if (!session.IsHost) return car.Slot != session.Slot;
            car.Slot = from;
            byte[] on = car.Write();
            for (int slot = 0; slot < 4; slot++)
                if (slot != from)
                    session.SendPart(slot, on);
            return true;
        }
    }
}
