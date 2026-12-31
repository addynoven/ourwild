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

    /// <summary>
    /// The valley server in memory with the real one's rules, for tests (docs/adventure-valley.md, section 2): who
    /// leads, turn, <c>passed</c>, <c>quiet</c>, frames to all in one order, and the saves.
    /// </summary>
    public sealed class Table
    {
        private sealed class Seat
        {
            public string Name, Key;
            public TableWire Wire;
            public bool Ready;
            public long Since;
        }

        private sealed class Room
        {
            public string Code, Title;
            public readonly Seat[] Seats = new Seat[4];
            public int Lead = -1, Turn, Passed;
            public double Heard;
            public byte[] Land, State;
            public int StateTurn, StateVersion;
            public double Saved;
            /// <summary>The last turn anybody played in; and who came first into an empty valley, when, after which.</summary>
            public int Played, First = -1, FirstTurn, Before;
        }

        private readonly List<Room> rooms = new List<Room>();
        private long entered;
        private int made;

        /// <summary>The server's clock, seconds.</summary>
        public double Now { get; private set; }
        /// <summary>Saves answer 503 while false.</summary>
        public bool Saving = true;

        public TableWire Wire() => new TableWire(this);
        public IStore Store(string key) => new Saves(this, key);
        public void Pass(double seconds) => Now += seconds;

        private Room Of(string code) => rooms.Find(r => r.Code == code);
        public int LeadOf(string code) => Of(code).Lead;
        public int TurnOf(string code) => Of(code).Turn;

        /// <summary>The newest kept state, or null.</summary>
        public byte[] Kept(string code) => Of(code).State;

        private sealed class Saves : IStore
        {
            private readonly Table table;
            private readonly string key;

            public Saves(Table table, string key)
            {
                this.table = table;
                this.key = key;
            }

            public System.Threading.Tasks.Task<StoreAnswer> Ask(string method, string path, byte[] body) =>
                System.Threading.Tasks.Task.FromResult(table.Ask(key, method, path, body));
        }

        private static StoreAnswer Answer(int status, byte[] body = null) => new StoreAnswer { Status = status, Body = body };

        private StoreAnswer Ask(string key, string method, string path, byte[] body)
        {
            if (!Saving) return Answer(503);
            string[] query = path.Split('?');
            string[] at = query[0].Trim('/').Split('/');
            if (method == "POST" && at.Length == 1)
            {
                const string letters = "ABCDEFGHJKMNPQRSTUVWXYZ";
                int n = ++made;
                var fresh = new Room { Code = "KFMRTW" + letters[n / letters.Length % letters.Length] + letters[n % letters.Length] };
                fresh.Seats[0] = new Seat { Key = key, Name = "" };
                rooms.Add(fresh);
                return Answer(200, Encoding.UTF8.GetBytes("{\"code\":\"" + fresh.Code + "\"}"));
            }
            Room room = at.Length == 3 ? Of(at[1]) : null;
            if (room == null) return Answer(404);
            int slot = Array.FindIndex(room.Seats, s => s?.Key == key);
            if (slot < 0) return Answer(403);
            if (method == "PUT" && at[2] == "land")
            {
                if (slot != 0 || room.Land != null) return Answer(409);
                room.Land = body;
                return Answer(200);
            }
            if (method == "GET" && at[2] == "land") return room.Land != null ? Answer(200, room.Land) : Answer(404);
            if (method == "GET" && at[2] == "state") return room.State != null ? Answer(200, room.State) : Answer(404);
            if (method != "PUT" || at[2] != "state" || query.Length < 2 || room.Land == null) return Answer(400);
            int turn = 0, version = 0;
            foreach (string pair in query[1].Split('&'))
                if (pair.StartsWith("turn=", StringComparison.Ordinal)) turn = int.Parse(pair.Substring(5), CultureInfo.InvariantCulture);
                else if (pair.StartsWith("version=", StringComparison.Ordinal)) version = int.Parse(pair.Substring(8), CultureInfo.InvariantCulture);
            if (room.State == null ? slot != 0 : slot != room.Lead) return Answer(409);
            // Whoever comes first into an empty valley may offer the copy of the turn that was played last.
            bool offered = slot == room.First && room.Turn == room.FirstTurn && turn == room.Before;
            bool newer = room.State == null || turn > room.StateTurn || turn == room.StateTurn && version >= room.StateVersion;
            if (room.State != null && turn != room.Turn && !offered || !newer) return Answer(409);
            if (turn == room.Turn) room.Played = turn;
            room.State = body;
            room.StateTurn = turn;
            room.StateVersion = version;
            room.Saved = Now;
            return Answer(200);
        }

        private static void All(Room room, string text)
        {
            foreach (Seat seat in room.Seats) seat?.Wire?.Get(text, null);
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

        /// <summary>The one longest in that has the world; nobody ready: the longest in.</summary>
        private static int Next(Room room, int not)
        {
            int best = -1;
            for (int i = 0; i < 4; i++)
            {
                Seat seat = room.Seats[i];
                if (i == not || seat?.Wire == null) continue;
                Seat had = best < 0 ? null : room.Seats[best];
                if (had == null || seat.Ready && !had.Ready || seat.Ready == had.Ready && seat.Since < had.Since) best = i;
            }
            return best;
        }

        private void Move(Room room, int to)
        {
            room.Lead = to;
            room.Turn++;
            room.Heard = Now;
            if (to >= 0) All(room, "{\"is\":\"leads\",\"slot\":" + WireText.Of(to) + ",\"turn\":" + WireText.Of(room.Turn) + ",\"passed\":" + WireText.Of(room.Passed) + "}");
        }

        private void Out(Room room, int slot)
        {
            room.Seats[slot].Wire = null;
            room.Seats[slot].Ready = false;
            All(room, "{\"is\":\"gone\",\"slot\":" + WireText.Of(slot) + "}");
            if (room.Lead == slot) Move(room, Next(room, slot));
        }

        internal void Lost(TableWire wire)
        {
            if (Find(wire, out Room room, out int slot)) Out(room, slot);
        }

        private static void No(TableWire wire, string why) => wire.Get("{\"is\":\"no\",\"why\":" + WireText.Quote(why) + "}", null);

        internal void Hear(TableWire wire, string text)
        {
            Dictionary<string, object> said = WireText.Read(text);
            string deed = said == null ? null : WireText.Text(said, "do");
            if (deed == "ping") wire.Get("{\"is\":\"pong\",\"t\":" + WireText.Of(WireText.Number(said, "t", 0)) + "}", null);
            else if (deed == "enter") Sit(wire, said);
            else if (!Find(wire, out Room room, out int slot)) No(wire, "bad");
            else if (deed == "leave") Out(room, slot);
            else if (deed == "quiet")
            {
                if (WireText.Number(said, "turn") != room.Turn || slot == room.Lead || Now - room.Heard < 1) return;
                int next = Next(room, room.Lead);
                if (next >= 0) Move(room, next);
            }
            else No(wire, "bad");
        }

        private void Sit(TableWire wire, Dictionary<string, object> said)
        {
            string name = WireText.Text(said, "name")?.Trim(), key = WireText.Text(said, "key");
            if (WireText.Number(said, "v") != 2) { No(wire, "version"); return; }
            if (string.IsNullOrEmpty(name) || name.Length > 16) { No(wire, "name"); return; }
            if (key == null || key.Length != 32) { No(wire, "bad"); return; }
            Room room = Of(wire.Code);
            if (room == null) { No(wire, "code"); return; }
            int slot = Array.FindIndex(room.Seats, s => s?.Key == key);
            if (slot < 0 && (room.Land == null || room.State == null)) { No(wire, "empty"); return; }
            if (slot < 0) slot = Array.FindIndex(room.Seats, s => s == null);
            if (slot < 0) { No(wire, "full"); return; }
            if (room.Seats[slot]?.Wire != null) Out(room, slot);
            bool alone = Array.TrueForAll(room.Seats, s => s?.Wire == null);
            room.Seats[slot] = new Seat { Name = name, Key = key, Wire = wire, Since = ++entered };
            int away = 0;
            if (alone)
            {
                room.Lead = slot;
                room.Turn++;
                room.First = slot;
                room.FirstTurn = room.Turn;
                room.Before = room.Played;
                if (room.State != null) away = (int)(Now - room.Saved);
            }
            room.Heard = Now;

            var players = new StringBuilder();
            for (int i = 0; i < 4; i++)
                if (room.Seats[i] != null)
                    players.Append(players.Length > 0 ? "," : "").Append("{\"slot\":").Append(i).Append(",\"name\":")
                        .Append(WireText.Quote(room.Seats[i].Name)).Append(",\"here\":").Append(room.Seats[i].Wire != null ? "true}" : "false}");
            wire.Get("{\"is\":\"in\",\"slot\":" + WireText.Of(slot) + ",\"lead\":" + WireText.Of(room.Lead) + ",\"turn\":" + WireText.Of(room.Turn)
                + ",\"passed\":" + WireText.Of(room.Passed) + ",\"away\":" + WireText.Of(away) + ",\"players\":[" + players + "]}", null);
            foreach (Seat seat in room.Seats)
                if (seat?.Wire != null && seat.Wire != wire)
                    seat.Wire.Get("{\"is\":\"came\",\"slot\":" + WireText.Of(slot) + ",\"name\":" + WireText.Quote(name) + "}", null);
        }

        internal void Pass(TableWire wire, ArraySegment<byte> frame)
        {
            if (!Find(wire, out Room room, out int from) || frame.Count < 2) return;
            if (frame.Count > TogetherMessages.LargestFrame)
            {
                No(wire, "size");
                return;
            }
            byte[] all = frame.Array;
            int to = all[frame.Offset], at = frame.Offset + 1;
            var kind = all[at];
            bool leads = from == room.Lead;
            if (kind == (byte)TogetherKind.Now)
            {
                if (to != 255 || !leads || frame.Count < 10 || BitConverter.ToInt32(all, at + 1) != room.Turn) return;
                room.Passed = BitConverter.ToInt32(all, at + 5);
            }
            else if (!leads && (kind == (byte)TogetherKind.Welcome || kind == (byte)TogetherKind.Piece || kind == (byte)TogetherKind.Clock
                || kind == SharedKind.Animals || kind == SharedKind.Things && frame.Count > 2 && all[at + 1] != 0)) return;
            if (kind == (byte)TogetherKind.Ready) room.Seats[from].Ready = true;
            if (leads)
            {
                room.Heard = Now;
                room.Played = room.Turn;
            }
            var bytes = new byte[frame.Count];
            Array.Copy(all, frame.Offset, bytes, 0, frame.Count);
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

        /// <summary>The valley's code: what stands last in the address.</summary>
        internal string Code { get; private set; }

        /// <summary>No way to the table: trying again gets nowhere.</summary>
        public bool Down { get; set; }

        public void Open(string address)
        {
            if (Down) return;
            string[] parts = (address ?? "").Split('/');
            Code = parts.Length > 1 ? parts[parts.Length - 2] : "";
            State = WireState.Open;
        }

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
