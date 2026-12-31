using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What goes between a game and the server as JSON.</summary>
    public static class WireText
    {
        public static string Quote(string text)
        {
            var quoted = new StringBuilder("\"");
            foreach (char c in text ?? "")
                if (c == '"' || c == '\\') quoted.Append('\\').Append(c);
                else if (c < ' ') quoted.Append("\\u").Append(((int)c).ToString("x4"));
                else quoted.Append(c);
            return quoted.Append('"').ToString();
        }

        /// <summary>The fields of an object, or null for anything else.</summary>
        public static Dictionary<string, object> Read(string text)
        {
            try { return Json.Read(text) as Dictionary<string, object>; }
            catch (FormatException) { return null; }
        }

        public static string Text(Dictionary<string, object> from, string field) => from.TryGetValue(field, out object v) ? v as string : null;

        public static int Number(Dictionary<string, object> from, string field, int otherwise = -1) =>
            from.TryGetValue(field, out object v) && v is double n && n >= int.MinValue && n <= int.MaxValue ? (int)n : otherwise;

        public static string Of(int number) => number.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A play server in memory with the real one's rules, for tests (docs/adventure-together.md, section 2).</summary>
    public sealed class Table
    {
        private const double GuestKept = 600, HostKept = 180;

        private sealed class Seat
        {
            public string Name, Key;
            public TableWire Wire;
            public double Away;
        }

        private sealed class Room
        {
            public string Code;
            public readonly Seat[] Seats = new Seat[4];
        }

        private readonly List<Room> rooms = new List<Room>();
        private int made;

        public int Rooms => rooms.Count;

        public TableWire Wire() => new TableWire(this);

        /// <summary>Time passes: who stayed away too long is gone.</summary>
        public void Pass(double seconds)
        {
            foreach (Room room in rooms.ToArray())
                for (int slot = 0; slot < 4; slot++)
                {
                    Seat seat = room.Seats[slot];
                    if (seat == null || seat.Wire != null || (seat.Away += seconds) < (slot == 0 ? HostKept : GuestKept)) continue;
                    if (slot == 0)
                    {
                        Close(room, "host left");
                        break;
                    }
                    room.Seats[slot] = null;
                    All(room, "{\"is\":\"left\",\"slot\":" + WireText.Of(slot) + "}", null);
                }
        }

        private static void All(Room room, string text, TableWire but)
        {
            foreach (Seat seat in room.Seats)
                if (seat?.Wire != null && seat.Wire != but)
                    seat.Wire.Get(text, null);
        }

        private void Close(Room room, string why)
        {
            All(room, "{\"is\":\"closed\",\"why\":" + WireText.Quote(why) + "}", null);
            rooms.Remove(room);
        }

        private bool Find(TableWire wire, out Room room, out int slot)
        {
            foreach (Room one in rooms)
                for (int i = 0; i < 4; i++)
                    if (one.Seats[i]?.Wire == wire)
                    {
                        room = one;
                        slot = i;
                        return true;
                    }
            room = null;
            slot = -1;
            return false;
        }

        internal void Lost(TableWire wire)
        {
            if (!Find(wire, out Room room, out int slot)) return;
            room.Seats[slot].Wire = null;
            room.Seats[slot].Away = 0;
            All(room, "{\"is\":\"away\",\"slot\":" + WireText.Of(slot) + "}", null);
        }

        private static void No(TableWire wire, string why) => wire.Get("{\"is\":\"no\",\"why\":" + WireText.Quote(why) + "}", null);

        internal void Hear(TableWire wire, string text)
        {
            Dictionary<string, object> said = WireText.Read(text);
            string deed = said == null ? null : WireText.Text(said, "do");
            if (deed == "ping") wire.Get("{\"is\":\"pong\",\"t\":" + WireText.Of(WireText.Number(said, "t", 0)) + "}", null);
            else if (deed == "start" || deed == "join") Sit(wire, said, deed == "start");
            else if (!Find(wire, out Room room, out int slot)) No(wire, "bad");
            else if (deed == "close" && slot == 0) Close(room, "host left");
            else if (deed == "leave")
            {
                if (slot == 0) Close(room, "host left");
                else
                {
                    room.Seats[slot] = null;
                    All(room, "{\"is\":\"left\",\"slot\":" + WireText.Of(slot) + "}", null);
                }
            }
            else No(wire, "bad");
        }

        private void Sit(TableWire wire, Dictionary<string, object> said, bool start)
        {
            string name = WireText.Text(said, "name")?.Trim(), key = WireText.Text(said, "key");
            if (WireText.Number(said, "v") != 1) { No(wire, "version"); return; }
            if (string.IsNullOrEmpty(name) || name.Length > 16) { No(wire, "name"); return; }
            if (key == null || key.Length != 32) { No(wire, "bad"); return; }
            Room room = null;
            if (start)
            {
                const string letters = "ABCDEFGHJKMNPQRSTUVWXYZ";
                int n = ++made;
                room = new Room { Code = "KFM" + letters[n / letters.Length % letters.Length] + letters[n % letters.Length] };
                rooms.Add(room);
            }
            else
            {
                string code = WireText.Text(said, "code")?.ToUpperInvariant();
                room = rooms.Find(r => r.Code == code);
                if (room == null) { No(wire, "code"); return; }
            }
            int slot = -1;
            for (int i = 0; i < 4; i++)
                if (room.Seats[i]?.Key == key)
                    slot = i;
            bool again = slot >= 0;
            for (int i = 0; slot < 0 && i < 4; i++)
                if (room.Seats[i] == null)
                    slot = i;
            if (slot < 0) { No(wire, "full"); return; }
            room.Seats[slot] = new Seat { Name = name, Key = key, Wire = wire };

            var players = new StringBuilder();
            for (int i = 0; i < 4; i++)
                if (room.Seats[i] != null)
                    players.Append(players.Length > 0 ? "," : "").Append("{\"slot\":").Append(i).Append(",\"name\":")
                        .Append(WireText.Quote(room.Seats[i].Name)).Append(",\"here\":").Append(room.Seats[i].Wire != null ? "true}" : "false}");
            wire.Get("{\"is\":\"in\",\"code\":\"" + room.Code + "\",\"slot\":" + WireText.Of(slot) + ",\"host\":0,\"players\":[" + players + "]}", null);
            All(room, "{\"is\":\"came\",\"slot\":" + WireText.Of(slot) + ",\"name\":" + WireText.Quote(name) + ",\"again\":" + (again ? "true}" : "false}"), wire);
        }

        internal void Pass(TableWire wire, ArraySegment<byte> frame)
        {
            if (!Find(wire, out Room room, out int from) || frame.Count < 2) return;
            if (frame.Count > TogetherMessages.LargestFrame)
            {
                No(wire, "size");
                return;
            }
            int to = frame.Array[frame.Offset];
            // A guest speaks to the host only; where it stands, all may know.
            if (from != 0 && to != 0 && frame.Array[frame.Offset + 1] != (byte)TogetherKind.Here) return;
            var bytes = new byte[frame.Count];
            Array.Copy(frame.Array, frame.Offset, bytes, 0, frame.Count);
            bytes[0] = (byte)from;
            for (int i = 0; i < 4; i++)
                if (i != from && (to == 255 || to == i))
                    room.Seats[i]?.Wire?.Get(null, bytes);
        }
    }

    /// <summary>One game's end of a <see cref="Table"/>.</summary>
    public sealed class TableWire : IWire
    {
        private readonly Table table;
        private readonly Queue<(string text, byte[] bytes)> waiting = new Queue<(string, byte[])>();

        internal TableWire(Table table) => this.table = table;

        public WireState State { get; private set; }

        public void Open(string address) => State = WireState.Open;

        public void Send(string text)
        {
            if (State == WireState.Open) table.Hear(this, text);
        }

        public void Send(ArraySegment<byte> bytes)
        {
            if (State == WireState.Open) table.Pass(this, bytes);
        }

        internal void Get(string text, byte[] bytes) => waiting.Enqueue((text, bytes));

        public bool Take(out string text, out byte[] bytes)
        {
            text = null;
            bytes = null;
            if (waiting.Count == 0) return false;
            (text, bytes) = waiting.Dequeue();
            return true;
        }

        /// <summary>The line is cut: what was on the way is gone.</summary>
        public void Cut()
        {
            State = WireState.Lost;
            waiting.Clear();
            table.Lost(this);
        }

        public void Dispose()
        {
            if (State == WireState.Open) table.Lost(this);
            State = WireState.Closed;
            waiting.Clear();
        }
    }
}
