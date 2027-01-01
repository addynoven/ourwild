using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wildbrush.Adventure
{
    /// <summary>The first byte of what games send each other (docs/adventure-together.md, section 3).</summary>
    public enum TogetherKind : byte
    {
        Here = 1, Welcome = 2, Piece = 3, Ready = 4, Wish = 5, Now = 6, Clock = 7, Told = 8, BagIs = 9,
        /// <summary>Guest to host, when in: its key, which the server never tells.</summary>
        Hello = 10,
        /// <summary>To who leads: a <see cref="Now"/> of the lead before, which its copy does not hold.</summary>
        Lost = 11,
        /// <summary>To all, and to who comes: which of the four people one is.</summary>
        Am = 12,
    }

    [Flags]
    public enum TogetherFlags : byte
    {
        None = 0, Lantern = 1, Sitting = 2, Asleep = 4, Boat = 8, Inside = 16,
    }

    /// <summary>Where one is and what one does.</summary>
    public struct TogetherPose
    {
        public float X, Y, Z, Yaw, Pitch;
        public string Held, Deed;
        public TogetherFlags Flags;
    }

    public struct TogetherWelcome
    {
        public int Version;
        /// <summary>How many bytes follow in pieces.</summary>
        public int Length;
        /// <summary>False: the whole world file follows. True: only the shared things, the guest has the world.</summary>
        public bool Again;
        /// <summary>The last wish of this guest that was taken.</summary>
        public int Taken;
        /// <summary>The copy (turn, version) the leader's lead began from: what is above it, it may not hold.</summary>
        public int BaseTurn, BaseVersion;
        /// <summary>The guest's own bag (<see cref="TogetherBags.Pack"/>).</summary>
        public byte[] Bag;
        /// <summary>What was given back for wishes whose answer may have been lost.</summary>
        public List<(int number, List<Need> given)> Given;
    }

    public struct TogetherNow
    {
        /// <summary>Which change of the lead this is from; the server drops one of a leader that no longer leads.</summary>
        public int Turn;
        public int Version, From, Number;
        public TogetherChanges Changes;
        public List<Need> Given;
    }

    public struct TogetherClock
    {
        public int Day, Asleep, Here;
        public float Hour;
    }

    public struct TogetherTold
    {
        public string What, Which;
        public float Amount, X, Y, Z;
    }

    /// <summary>
    /// The payloads, kind first. Reading never throws: a broken or cut message is false. No length that came over
    /// the net is trusted before it is held against what is really there.
    /// </summary>
    public static class TogetherMessages
    {
        public const int LargestFrame = 64 * 1024, LargestPiece = 60 * 1024, LargestWorld = 32 << 20;
        private const int LongestText = 256, LargestBag = 16 * 1024;

        private sealed class In
        {
            private readonly byte[] bytes;
            private int at;

            public In(byte[] bytes, int from)
            {
                this.bytes = bytes;
                at = from;
            }

            public int Left => bytes.Length - at;

            private int Step(int count)
            {
                if (count < 0 || count > Left) throw new InvalidDataException("cut");
                at += count;
                return at - count;
            }

            public byte Byte() => bytes[Step(1)];
            public short Short() => BitConverter.ToInt16(bytes, Step(2));
            public int Int() => BitConverter.ToInt32(bytes, Step(4));

            public float Float()
            {
                float value = BitConverter.ToSingle(bytes, Step(4));
                if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidDataException("no number");
                return value;
            }

            public double Double()
            {
                double value = BitConverter.ToDouble(bytes, Step(8));
                if (double.IsNaN(value) || double.IsInfinity(value)) throw new InvalidDataException("no number");
                return value;
            }

            /// <summary>As BinaryWriter writes a string, but never longer than a name or an id may be.</summary>
            public string Text()
            {
                int length = 0;
                for (int shift = 0; ; shift += 7)
                {
                    byte one = Byte();
                    length |= (one & 0x7f) << shift;
                    if (length > LongestText || shift > 14) throw new InvalidDataException("long text");
                    if (one < 0x80) break;
                }
                return Encoding.UTF8.GetString(bytes, Step(length), length);
            }

            /// <summary>How many of something follow, each at least so long.</summary>
            public int Count(int each)
            {
                int count = Int();
                if (count < 0 || count > Left / each) throw new InvalidDataException("bad count");
                return count;
            }

            public byte[] Bytes(int most)
            {
                int length = Int();
                if (length > most) throw new InvalidDataException("too long");
                int from = Step(length);
                var copy = new byte[length];
                Array.Copy(bytes, from, copy, 0, length);
                return copy;
            }
        }

        private static byte[] Make(TogetherKind kind, Action<BinaryWriter> fill)
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                to.Write((byte)kind);
                fill(to);
            }
            return bytes.ToArray();
        }

        private static bool Read<T>(byte[] payload, TogetherKind kind, Func<In, T> read, out T value)
        {
            value = default;
            if (payload == null || payload.Length < 1 || payload.Length > LargestFrame || payload[0] != (byte)kind) return false;
            try
            {
                value = read(new In(payload, 1));
                return true;
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                return false;
            }
        }

        private static short Angle(float degrees) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(Wrap(degrees) * 100.0)));

        /// <summary>Into -180 to 180.</summary>
        public static float Wrap(float degrees)
        {
            float turned = degrees % 360f;
            return turned > 180f ? turned - 360f : turned < -180f ? turned + 360f : turned;
        }

        public static byte[] Here(in TogetherPose pose)
        {
            TogetherPose p = pose;
            return Make(TogetherKind.Here, to =>
            {
                to.Write(p.X);
                to.Write(p.Y);
                to.Write(p.Z);
                to.Write(Angle(p.Yaw));
                to.Write(Angle(p.Pitch));
                to.Write(p.Held ?? "");
                to.Write(p.Deed ?? "");
                to.Write((byte)p.Flags);
            });
        }

        public static bool TryHere(byte[] payload, out TogetherPose pose) => Read(payload, TogetherKind.Here, from => new TogetherPose
        {
            X = from.Float(), Y = from.Float(), Z = from.Float(), Yaw = from.Short() / 100f, Pitch = from.Short() / 100f,
            Held = from.Text(), Deed = from.Text(), Flags = (TogetherFlags)from.Byte(),
        }, out pose);

        /// <summary>
        /// To who leads: whether the world is here, and which copy of it. <paramref name="whole"/>: no message of
        /// the valley was missed since, so nothing needs sending.
        /// </summary>
        public static byte[] Hello(bool have, bool whole, int turn, int version) => Make(TogetherKind.Hello, to =>
        {
            to.Write(have);
            to.Write(whole);
            to.Write(turn);
            to.Write(version);
        });

        public static bool TryHello(byte[] payload, out (bool have, bool whole, int turn, int version) hello) =>
            Read(payload, TogetherKind.Hello, from => (from.Byte() != 0, from.Byte() != 0, from.Int(), from.Int()), out hello);

        public static byte[] Welcome(TogetherWelcome welcome) => Make(TogetherKind.Welcome, to =>
        {
            to.Write(welcome.Version);
            to.Write(welcome.Length);
            to.Write(welcome.Again);
            to.Write(welcome.Taken);
            to.Write(welcome.BaseTurn);
            to.Write(welcome.BaseVersion);
            to.Write(welcome.Bag.Length);
            to.Write(welcome.Bag);
            to.Write(welcome.Given?.Count ?? 0);
            if (welcome.Given != null)
                foreach ((int number, List<Need> given) in welcome.Given)
                {
                    to.Write(number);
                    Write(to, given);
                }
        });

        public static bool TryWelcome(byte[] payload, out TogetherWelcome welcome) => Read(payload, TogetherKind.Welcome, from =>
        {
            var read = new TogetherWelcome
            {
                Version = from.Int(), Length = from.Int(), Again = from.Byte() != 0, Taken = from.Int(), BaseTurn = from.Int(), BaseVersion = from.Int(), Bag = from.Bytes(LargestBag),
                Given = new List<(int, List<Need>)>(),
            };
            if (read.Length < 0 || read.Length == 0 && !read.Again || read.Length > LargestWorld) throw new InvalidDataException("bad length");
            for (int i = from.Count(8); i > 0; i--) read.Given.Add((from.Int(), Needs(from)));
            return read;
        }, out welcome);

        public static byte[] Piece(byte[] all, int at, int count) => Make(TogetherKind.Piece, to => to.Write(all, at, count));

        /// <summary>The part itself begins at byte 1.</summary>
        public static bool TryPiece(byte[] payload, out int count)
        {
            count = payload != null ? payload.Length - 1 : 0;
            return count > 0 && count <= LargestPiece && payload[0] == (byte)TogetherKind.Piece;
        }

        public static byte[] Ready() => Make(TogetherKind.Ready, to => { });

        public static byte[] Wish(TogetherWish wish) => Make(TogetherKind.Wish, to =>
        {
            to.Write(wish.Number);
            to.Write((byte)wish.Players);
            Write(to, wish.Changes);
        });

        public static bool TryWish(byte[] payload, out TogetherWish wish) => Read(payload, TogetherKind.Wish, from =>
        {
            var read = new TogetherWish { Number = from.Int(), Players = from.Byte() };
            if (read.Number <= 0 || read.Players < 1 || read.Players > 4) throw new InvalidDataException("bad wish");
            read.Changes = Changes(from);
            return read;
        }, out wish);

        public static byte[] Lost(in TogetherNow now)
        {
            byte[] bytes = Now(now);
            bytes[0] = (byte)TogetherKind.Lost;
            return bytes;
        }

        public static bool TryLost(byte[] payload, out TogetherNow now) => TryChange(payload, TogetherKind.Lost, out now);

        public static byte[] Now(in TogetherNow now)
        {
            TogetherNow n = now;
            return Make(TogetherKind.Now, to =>
            {
                to.Write(n.Turn);
                to.Write(n.Version);
                to.Write((byte)n.From);
                to.Write(n.Number);
                Write(to, n.Changes);
                Write(to, n.Given ?? new List<Need>());
            });
        }

        public static bool TryNow(byte[] payload, out TogetherNow now) => TryChange(payload, TogetherKind.Now, out now);

        private static bool TryChange(byte[] payload, TogetherKind kind, out TogetherNow now) => Read(payload, kind,
            from => new TogetherNow { Turn = from.Int(), Version = from.Int(), From = from.Byte(), Number = from.Int(), Changes = Changes(from), Given = Needs(from) }, out now);

        public static byte[] Clock(TogetherClock clock) => Make(TogetherKind.Clock, to =>
        {
            to.Write(clock.Day);
            to.Write(clock.Hour);
            to.Write((byte)clock.Asleep);
            to.Write((byte)clock.Here);
        });

        public static bool TryClock(byte[] payload, out TogetherClock clock) => Read(payload, TogetherKind.Clock, from =>
        {
            var read = new TogetherClock { Day = from.Int(), Hour = from.Float(), Asleep = from.Byte(), Here = from.Byte() };
            if (read.Day < 1 || read.Hour < 0f || read.Hour >= 24f) throw new InvalidDataException("bad time");
            return read;
        }, out clock);

        public static byte[] Told(TogetherTold told) => Make(TogetherKind.Told, to =>
        {
            to.Write(told.What ?? "");
            to.Write(told.Which ?? "");
            to.Write(told.Amount);
            to.Write(told.X);
            to.Write(told.Y);
            to.Write(told.Z);
        });

        public static bool TryTold(byte[] payload, out TogetherTold told) => Read(payload, TogetherKind.Told,
            from => new TogetherTold { What = from.Text(), Which = from.Text(), Amount = from.Float(), X = from.Float(), Y = from.Float(), Z = from.Float() }, out told);

        public static byte[] BagIs(int answered, byte[] bag) => Make(TogetherKind.BagIs, to =>
        {
            to.Write(answered);
            to.Write(bag.Length);
            to.Write(bag);
        });

        public static bool TryBagIs(byte[] payload, out (int answered, byte[] bag) value) =>
            Read(payload, TogetherKind.BagIs, from => (from.Int(), from.Bytes(LargestBag)), out value);

        public static byte[] Am(int person) => Make(TogetherKind.Am, to => to.Write((byte)person));

        public static bool TryAm(byte[] payload, out int person) =>
            Read(payload, TogetherKind.Am, from => (int)from.Byte(), out person) && person < 4;

        private static void Write(BinaryWriter to, List<Need> needs)
        {
            to.Write(needs.Count);
            foreach (Need need in needs)
            {
                to.Write(need.Item);
                to.Write(need.Count);
            }
        }

        private static int Many(In from)
        {
            int count = from.Int();
            if (count < -100000 || count > 100000) throw new InvalidDataException("too many");
            return count;
        }

        private static List<Need> Needs(In from)
        {
            var needs = new List<Need>();
            for (int i = from.Count(5); i > 0; i--) needs.Add(new Need(from.Text(), Many(from)));
            return needs;
        }

        private static void Write(BinaryWriter to, TogetherChanges changes)
        {
            Write(to, changes.Store);
            to.Write(changes.Places);
            foreach (List<string> all in new[] { changes.Built, changes.Known })
            {
                to.Write(all.Count);
                foreach (string one in all) to.Write(one);
            }
            to.Write(changes.Found.Count);
            foreach (Entry entry in changes.Found)
            {
                to.Write(entry.Id);
                to.Write(entry.Day);
                to.Write(entry.Count);
            }
            to.Write(changes.Numbers.Count);
            foreach (NumberChange number in changes.Numbers)
            {
                to.Write(number.Name);
                to.Write(number.Add);
                to.Write(number.Value);
            }
        }

        private static TogetherChanges Changes(In from)
        {
            var changes = new TogetherChanges();
            changes.Store.AddRange(Needs(from));
            changes.Places = Many(from);
            foreach (List<string> all in new[] { changes.Built, changes.Known })
                for (int i = from.Count(1); i > 0; i--)
                    all.Add(from.Text());
            for (int i = from.Count(9); i > 0; i--) changes.Found.Add(new Entry { Id = from.Text(), Day = from.Int(), Count = Many(from) });
            for (int i = from.Count(10); i > 0; i--) changes.Numbers.Add(new NumberChange(from.Text(), from.Byte() != 0, from.Double()));
            return changes;
        }
    }

    /// <summary>The bags of all who were ever here, by key: the host's block "part.together".</summary>
    public sealed class TogetherBags
    {
        private const byte Version = 1;
        private const int Most = 64;
        private readonly Dictionary<string, (string name, byte[] bag)> all = new Dictionary<string, (string, byte[])>(StringComparer.Ordinal);

        public int Count => all.Count;

        public static byte[] Pack(Bag bag)
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes)) bag.Write(to);
            return bytes.ToArray();
        }

        /// <summary>False, and the bag as it was, for bytes that are no bag.</summary>
        public static bool Unpack(byte[] bytes, Bag bag)
        {
            try
            {
                var fresh = new Bag(1);
                using (var from = new BinaryReader(new MemoryStream(bytes))) fresh.Read(from);
                using (var again = new BinaryReader(new MemoryStream(bytes))) bag.Read(again);
                return true;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }

        /// <summary>The bag kept for this key, or what everyone begins with.</summary>
        public byte[] Of(string key)
        {
            if (all.TryGetValue(key, out (string name, byte[] bag) kept)) return kept.bag;
            return Pack(AdventureState.Begin("").Me.Bag);
        }

        public void Keep(string key, string name, byte[] bag)
        {
            if (all.Count >= Most && !all.ContainsKey(key)) return;
            if (Unpack(bag, new Bag(1))) all[key] = (name, bag);
        }

        public void Write(BinaryWriter to)
        {
            to.Write(Version);
            to.Write(all.Count);
            foreach (KeyValuePair<string, (string name, byte[] bag)> pair in all)
            {
                to.Write(pair.Key);
                to.Write(pair.Value.name ?? "");
                to.Write(pair.Value.bag.Length);
                to.Write(pair.Value.bag);
            }
        }

        public void Read(BinaryReader from)
        {
            all.Clear();
            if (from.ReadByte() != Version) throw new InvalidDataException("Bags of another version");
            int count = from.ReadInt32();
            if (count < 0 || count > Most) throw new InvalidDataException("Bad count");
            for (int i = 0; i < count; i++)
            {
                string key = from.ReadString(), name = from.ReadString();
                int length = from.ReadInt32();
                if (length < 0 || length > 1 << 16) throw new InvalidDataException("Bad bag");
                all[key] = (name, from.ReadBytes(length));
            }
        }
    }
}
