using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Wildbrush.Adventure.Play
{
    public enum TogetherPhase
    {
        /// <summary>Not in a room yet.</summary>
        Connecting,
        /// <summary>A guest in the room, waiting for the world.</summary>
        Loading,
        Playing,
        /// <summary>The room is over or refused us; <see cref="TogetherSession.Why"/>.</summary>
        Over,
    }

    /// <summary>Somebody else in the room, for drawing. The place glides between the messages.</summary>
    public sealed class Friend
    {
        public int Slot;
        public string Name = "";
        /// <summary>Connected now.</summary>
        public bool Here;
        /// <summary>It has said where it is: only then draw it.</summary>
        public bool Seen;
        public float X, Y, Z, Yaw, Pitch;
        public string Held = "", Deed = "";
        public TogetherFlags Flags;
    }

    /// <summary>
    /// One game's side of a room: what goes over the wire and what it does to the state. No Unity, so that whole
    /// games can be played against a <see cref="Table"/> in tests. <see cref="Together"/> joins it to the game.
    /// </summary>
    public sealed class TogetherSession : IDisposable
    {
        private const float Look = .25f, ClockEvery = 2f, BagEvery = 1f, Moving = .1f, Standing = 1f;
        private const float BytesASecond = 512 * 1024;
        private static readonly float[] Waits = { 1f, 2f, 4f, 8f, 10f };

        private sealed class Member
        {
            public readonly Friend Friend = new Friend();
            public TogetherPose To;
            public readonly Player Player = new Player();
            // All below is the host's.
            public string Key;
            public bool Syncing, Ready, Again;
            public Task<byte[]> Packing;
            public byte[] World;
            public int Sent, Version, Taken;
            public readonly List<byte[]> Queue = new List<byte[]>();
            public readonly List<(int number, List<Need> given)> Given = new List<(int, List<Need>)>();
        }

        private readonly IWire wire;
        private readonly string address, name, key;
        private readonly Member[] members = new Member[4];
        private readonly List<Friend> friends = new List<Friend>();
        private TogetherHostCopy host;
        private TogetherGuestCopy guest;
        private float look, clock, bagWait, here, retry, budget;
        private int tries, asleepTold = -1, answered;
        private bool entered, syncing, night, wasNight;
        private TogetherWelcome welcome;
        private byte[] incoming, bagSent;
        private int got;
        private TogetherPose pose, poseSent;

        public bool IsHost { get; }
        public string Code { get; private set; }
        public int Slot { get; private set; }
        public TogetherPhase Phase { get; private set; }
        /// <summary>Why it is over: "host left", "code", "full" ... or "" when we left.</summary>
        public string Why { get; private set; } = "";
        public AdventureState State { get; private set; }
        /// <summary>The host's: bags of all who were ever here.</summary>
        public TogetherBags Bags { get; set; } = new TogetherBags();
        /// <summary>The host's: the world file as it is now, without what is the host's alone; packed aside.</summary>
        public Func<Task<byte[]>> Pack { get; set; }
        /// <summary>A guest's: the world file, once it has all come. Load it, then <see cref="Bind"/>.</summary>
        public byte[] World { get; private set; }
        /// <summary>A guest is connected and lies awaiting the night; set by the game.</summary>
        public bool Asleep { get; set; }
        /// <summary>The host's hour, set by the game.</summary>
        public float Hour { get; set; }
        /// <summary>The others, in the order of their places.</summary>
        public IReadOnlyList<Friend> Friends => friends;
        /// <summary>How many are connected, oneself included, and how many of them lie in bed.</summary>
        public int HereCount { get; private set; } = 1;
        public int AsleepCount { get; private set; }
        public bool AllAsleep => HereCount >= 2 && AsleepCount >= HereCount;

        /// <summary>
        /// Once true each time all have come to lie down. Kept until asked: the message that says so and the one
        /// after somebody has begun to sleep may come in one frame.
        /// </summary>
        public bool TakeNight()
        {
            bool due = night;
            night = false;
            return due;
        }

        private void Asleeps(int count)
        {
            AsleepCount = count;
            if (AllAsleep && !wasNight) night = true;
            wasNight = AllAsleep;
        }

        /// <summary>A part's message (kind 32 and up, the kind first) and from whom.</summary>
        public event Action<int, byte[]> Part;
        /// <summary>The host's: a guest is ready, or ready again: the parts send it everything.</summary>
        public event Action<int> Arrived;
        /// <summary>Once each update while the room lasts, also under a page: the parts' beat.</summary>
        public event Action<float> Stepped;

        /// <summary>A part's message: from a guest to the host; from the host to one who is ready, or (below 0) to all.</summary>
        public void SendPart(int slot, byte[] payload)
        {
            if (Phase != TogetherPhase.Playing) return;
            if (!IsHost)
            {
                if (!syncing) Send(0, payload);
                return;
            }
            for (int i = 1; i < 4; i++)
                if ((slot < 0 || slot == i) && members[i] != null && members[i].Ready)
                    Send(i, payload);
        }

        /// <summary>Something that happened elsewhere.</summary>
        public event Action<TogetherTold> Told;
        /// <summary>A card was built elsewhere.</summary>
        public event Action<string> CardCame;
        /// <summary>A guest: the host's time.</summary>
        public event Action<TogetherClock> ClockCame;
        /// <summary>A line about who came and went.</summary>
        public event Action<string> Notice;

        private TogetherSession(IWire wire, string address, string name, string key, string code, bool isHost)
        {
            this.wire = wire;
            this.address = address;
            this.name = name;
            this.key = key;
            Code = code;
            IsHost = isHost;
            wire.Open(address);
        }

        /// <summary>Open a room with this state as the true one.</summary>
        public static TogetherSession Start(IWire wire, string address, string name, string key, AdventureState state, TogetherBags bags, Func<Task<byte[]>> pack)
        {
            var session = new TogetherSession(wire, address, name, key, "", true) { State = state, Pack = pack };
            if (bags != null) session.Bags = bags;
            session.host = new TogetherHostCopy(state);
            return session;
        }

        /// <summary>Into somebody's room. <see cref="World"/> comes; load it and <see cref="Bind"/> its state.</summary>
        public static TogetherSession Join(IWire wire, string address, string code, string name, string key) =>
            new TogetherSession(wire, address, name, key, (code ?? "").Trim().ToUpperInvariant(), false);

        /// <summary>A guest's world is loaded: its state gets the own bag and follows from now on.</summary>
        public void Bind(AdventureState state)
        {
            if (IsHost || State != null || Phase == TogetherPhase.Over || World == null) return;
            State = state;
            World = null;
            TogetherBags.Unpack(welcome.Bag, state.Me.Bag);
            state.Me.Held = null;
            state.Me.Name = name;
            Count();
            Perks.Settle(state);
            guest = new TogetherGuestCopy(state);
            bagSent = TogetherBags.Pack(state.Me.Bag);
            Phase = TogetherPhase.Playing;
            Send(0, TogetherMessages.Ready());
        }

        public void Update(float step)
        {
            if (Phase == TogetherPhase.Over) return;
            Connect(step);
            while (Phase != TogetherPhase.Over && wire.Take(out string text, out byte[] bytes))
                if (text != null) Server(text);
                else if (bytes != null && bytes.Length > 1) From(bytes[0], bytes);
            if (Phase == TogetherPhase.Over) return;
            Glide(step);
            Stepped?.Invoke(step);
            if (Phase != TogetherPhase.Playing || wire.State != WireState.Open)
            {
                // A guest without a line keeps its wishes for later.
                if (guest != null && (look += step) >= Look)
                {
                    look = 0f;
                    guest.Compare(State);
                }
                return;
            }
            if ((look += step) >= Look) Flush();
            Say(step);
            if (IsHost) HostTick(step);
            else GuestTick(step);
        }

        /// <summary>Compare now, so that what was done is on its way before anything said about it.</summary>
        public void Flush()
        {
            look = 0f;
            if (IsHost)
            {
                if (host == null) return;
                TogetherChanges changes = host.Compare(State);
                if (changes != null) Publish(changes, 0, 0, null);
            }
            else if (guest != null && !syncing && wire.State == WireState.Open)
            {
                TogetherWish wish = guest.Compare(State);
                if (wish != null) Send(0, TogetherMessages.Wish(wish));
            }
        }

        /// <summary>Where this game's walker is. Sent ten times a second while it changes, else once.</summary>
        public void Pose(in TogetherPose now) => pose = now;

        public void Tell(TogetherTold told)
        {
            if (Phase != TogetherPhase.Playing) return;
            Flush();
            byte[] message = TogetherMessages.Told(told);
            if (!IsHost) Send(0, message);
            else
                for (int slot = 1; slot < 4; slot++)
                    if (members[slot] != null && members[slot].Ready)
                        Send(slot, message);
        }

        /// <summary>Leave for good. The host closes the room.</summary>
        public void Leave()
        {
            if (Phase == TogetherPhase.Over) return;
            if (!IsHost && Phase == TogetherPhase.Playing)
            {
                Flush();
                SendBag();
            }
            if (wire.State == WireState.Open) wire.Send(IsHost ? "{\"do\":\"close\"}" : "{\"do\":\"leave\"}");
            End("");
        }

        public void Dispose() => Leave();

        private void End(string why)
        {
            Why = why;
            Phase = TogetherPhase.Over;
            Array.Clear(members, 0, 4);
            friends.Clear();
            HereCount = 1;
            AsleepCount = 0;
            // The others are gone: what things cost is one's own again.
            if (State != null) Count();
            host = null;
            guest = null;
            World = null;
            incoming = null;
            wire.Dispose();
        }

        private void Connect(float step)
        {
            if (wire.State == WireState.Open)
            {
                if (entered) return;
                entered = true;
                string enter = IsHost && Code.Length == 0
                    ? "{\"do\":\"start\",\"v\":1"
                    : "{\"do\":\"join\",\"v\":1,\"code\":" + WireText.Quote(Code);
                wire.Send(enter + ",\"name\":" + WireText.Quote(name) + ",\"key\":" + WireText.Quote(key) + "}");
            }
            else if (wire.State != WireState.Opening)
            {
                entered = false;
                if ((retry += step) < Waits[Math.Min(tries, Waits.Length - 1)]) return;
                retry = 0f;
                tries++;
                wire.Open(address);
            }
        }

        private void Server(string text)
        {
            Dictionary<string, object> said = WireText.Read(text);
            if (said == null) return;
            int slot = WireText.Number(said, "slot");
            switch (WireText.Text(said, "is"))
            {
                case "in" when slot >= 0 && slot < 4:
                    Slot = slot;
                    Code = WireText.Text(said, "code") ?? Code;
                    tries = 0;
                    retry = 0f;
                    var listed = new bool[4];
                    for (int i = 0; i < 4; i++) Gone(i, false);
                    if (said.TryGetValue("players", out object list) && list is List<object> players)
                        foreach (object one in players)
                            if (one is Dictionary<string, object> p)
                            {
                                int at = WireText.Number(p, "slot");
                                if (at >= 0 && at < 4) listed[at] = true;
                                if (at >= 0 && at < 4 && at != Slot) Came(at, WireText.Text(p, "name"), p.TryGetValue("here", out object h) && h is true);
                            }
                    for (int i = 0; i < 4; i++)
                        if (!listed[i]) Gone(i, true);
                    Count();
                    if (IsHost) Phase = TogetherPhase.Playing;
                    else
                    {
                        if (State == null) Phase = TogetherPhase.Loading;
                        Hello();
                    }
                    break;
                case "came" when slot >= 0 && slot < 4 && slot != Slot:
                    Came(slot, WireText.Text(said, "name"), true);
                    Count();
                    Notice?.Invoke(members[slot].Friend.Name + " is here");
                    if (!IsHost && slot == 0) Hello();
                    break;
                case "away" when slot >= 0 && slot < 4 && members[slot] != null:
                    Notice?.Invoke(members[slot].Friend.Name + " is away");
                    Gone(slot, false);
                    Count();
                    break;
                case "left" when slot >= 0 && slot < 4 && members[slot] != null:
                    Notice?.Invoke(members[slot].Friend.Name + " has left");
                    Gone(slot, true);
                    Count();
                    break;
                case "closed":
                    End(WireText.Text(said, "why") ?? "closed");
                    break;
                case "no":
                    End(WireText.Text(said, "why") ?? "no");
                    break;
            }
        }

        private void Came(int slot, string called, bool connected)
        {
            Member member = members[slot];
            if (member == null)
            {
                members[slot] = member = new Member();
                member.Friend.Slot = slot;
                int at = 0;
                while (at < friends.Count && friends[at].Slot < slot) at++;
                friends.Insert(at, member.Friend);
            }
            member.Friend.Name = member.Player.Name = called ?? "";
            member.Friend.Here = connected;
            Unsync(member);
        }

        private void Gone(int slot, bool forGood)
        {
            Member member = members[slot];
            if (member == null) return;
            member.Friend.Here = member.Friend.Seen = false;
            member.Friend.Flags = member.To.Flags = TogetherFlags.None;
            Unsync(member);
            if (!forGood) return;
            friends.Remove(member.Friend);
            members[slot] = null;
        }

        private static void Unsync(Member member)
        {
            member.Syncing = member.Ready = false;
            member.Packing = null;
            member.World = null;
            member.Queue.Clear();
        }

        /// <summary>Those who are here now play: oneself first. Costs follow how many they are.</summary>
        private void Count()
        {
            int count = 1;
            for (int i = 0; i < 4; i++)
                if (members[i] != null && members[i].Friend.Here)
                    count++;
            HereCount = count;
            if (State == null) return;
            // What was paid before the number changes is wished with the old number.
            if (guest != null)
            {
                if (wire.State == WireState.Open && !syncing) Flush();
                else guest.Compare(State);
            }
            while (State.Players.Count > 1) State.Players.RemoveAt(State.Players.Count - 1);
            for (int i = 0; i < 4; i++)
                if (members[i] != null && members[i].Friend.Here && State.Players.Count < 4)
                    State.Players.Add(members[i].Player);
        }

        private void Hello()
        {
            // Until the answer is here, what the host tells belongs to a copy we no longer have.
            syncing = true;
            incoming = null;
            Send(0, TogetherMessages.Hello(key, State != null));
        }

        private void Send(int to, byte[] payload)
        {
            if (wire.State != WireState.Open) return;
            var frame = new byte[payload.Length + 1];
            frame[0] = (byte)to;
            Array.Copy(payload, 0, frame, 1, payload.Length);
            wire.Send(new ArraySegment<byte>(frame));
        }

        private void From(int from, byte[] frame)
        {
            if (from < 0 || from > 3 || from == Slot) return;
            var payload = new byte[frame.Length - 1];
            Array.Copy(frame, 1, payload, 0, payload.Length);
            Member member = members[from];
            var kind = (TogetherKind)payload[0];
            if (kind == TogetherKind.Here)
            {
                if (member == null || !TogetherMessages.TryHere(payload, out TogetherPose at)) return;
                member.To = at;
                if (!member.Friend.Seen)
                {
                    member.Friend.Seen = true;
                    member.Friend.X = at.X;
                    member.Friend.Y = at.Y;
                    member.Friend.Z = at.Z;
                    member.Friend.Yaw = at.Yaw;
                }
            }
            else if (kind == TogetherKind.Told)
            {
                if (State == null || IsHost && (member == null || !member.Ready) || !TogetherMessages.TryTold(payload, out TogetherTold told)) return;
                if (IsHost)
                    for (int slot = 1; slot < 4; slot++)
                        if (slot != from && members[slot] != null && members[slot].Ready)
                            Send(slot, payload);
                Told?.Invoke(told);
            }
            else if (payload[0] >= 32)
            {
                if (IsHost ? member != null && member.Ready : from == 0 && !syncing) Part?.Invoke(from, payload);
            }
            else if (IsHost)
            {
                if (member != null) FromGuest(from, member, kind, payload);
            }
            else if (from == 0) FromHost(kind, payload);
        }

        private void FromGuest(int slot, Member member, TogetherKind kind, byte[] payload)
        {
            switch (kind)
            {
                case TogetherKind.Hello when TogetherMessages.TryHello(payload, out (string key, bool again) hello) && hello.key.Length == 32 && !member.Syncing:
                    if (member.Key != hello.key || !hello.again)
                    {
                        member.Taken = 0;
                        member.Given.Clear();
                    }
                    member.Key = hello.key;
                    Flush();
                    Unsync(member);
                    member.Syncing = true;
                    member.Again = hello.again;
                    member.Version = host.Version;
                    member.Packing = hello.again ? Task.FromResult(State.Write()) : Pack?.Invoke();
                    break;
                case TogetherKind.Ready when member.Syncing && member.World != null && member.Sent >= member.World.Length:
                    member.Syncing = false;
                    member.Ready = true;
                    member.World = null;
                    foreach (byte[] message in member.Queue) Send(slot, message);
                    member.Queue.Clear();
                    Arrived?.Invoke(slot);
                    break;
                case TogetherKind.Wish when member.Ready && TogetherMessages.TryWish(payload, out TogetherWish wish) && wish.Number > member.Taken:
                    Flush();
                    var built = new HashSet<string>(State.Built);
                    TogetherChanges taken = host.Take(State, wish.Changes, wish.Players, out List<Need> given);
                    member.Taken = wish.Number;
                    if (given.Count > 0)
                    {
                        member.Given.Add((wish.Number, given));
                        if (member.Given.Count > 16) member.Given.RemoveAt(0);
                    }
                    Publish(taken, slot, wish.Number, given);
                    Came(built);
                    break;
                case TogetherKind.BagIs when member.Key != null && TogetherMessages.TryBagIs(payload, out (int answered, byte[] bag) has):
                    member.Given.RemoveAll(g => g.number <= has.answered);
                    Bags.Keep(member.Key, member.Friend.Name, has.bag);
                    break;
            }
        }

        private void Publish(TogetherChanges changes, int from, int number, List<Need> given)
        {
            byte[] message = TogetherMessages.Now(new TogetherNow { Version = host.Version, From = from, Number = number, Changes = changes, Given = given });
            for (int slot = 1; slot < 4; slot++)
            {
                Member member = members[slot];
                if (member == null) continue;
                if (member.Ready) Send(slot, message);
                else if (member.Syncing) member.Queue.Add(message);
            }
        }

        private void Came(HashSet<string> before)
        {
            if (State.Built.Count == before.Count) return;
            foreach (string card in new List<string>(State.Built))
                if (!before.Contains(card))
                    CardCame?.Invoke(card);
        }

        private void HostTick(float step)
        {
            int asleep = Asleep ? 1 : 0;
            budget = Math.Min(budget + step * BytesASecond, 2 * TogetherMessages.LargestPiece);
            for (int slot = 1; slot < 4; slot++)
            {
                Member member = members[slot];
                if (member == null) continue;
                if (member.Friend.Here && (member.To.Flags & TogetherFlags.Asleep) != 0) asleep++;
                if (!member.Syncing) continue;
                if (member.Packing != null)
                {
                    if (!member.Packing.IsCompleted) continue;
                    byte[] world = member.Packing.Status == TaskStatus.RanToCompletion ? member.Packing.Result : null;
                    member.Packing = null;
                    if (world == null || world.Length == 0 || world.Length > TogetherMessages.LargestWorld)
                    {
                        Unsync(member);
                        Notice?.Invoke("The valley could not be sent to " + member.Friend.Name);
                        continue;
                    }
                    member.World = world;
                    member.Sent = 0;
                    Send(slot, TogetherMessages.Welcome(new TogetherWelcome
                    {
                        Version = member.Version, Length = world.Length, Again = member.Again, Taken = member.Taken,
                        Bag = Bags.Of(member.Key), Given = member.Given,
                    }));
                }
                while (member.World != null && member.Sent < member.World.Length && budget >= 1f)
                {
                    int count = Math.Min(TogetherMessages.LargestPiece, member.World.Length - member.Sent);
                    Send(slot, TogetherMessages.Piece(member.World, member.Sent, count));
                    member.Sent += count;
                    budget -= count;
                }
            }
            bool changed = asleep != asleepTold;
            Asleeps(asleepTold = asleep);
            if ((clock += step) < ClockEvery && !changed) return;
            clock = 0f;
            byte[] message = TogetherMessages.Clock(new TogetherClock { Day = State.Day, Hour = Hour, Asleep = asleep, Here = HereCount });
            for (int slot = 1; slot < 4; slot++)
                if (members[slot] != null && members[slot].Ready)
                    Send(slot, message);
        }

        private void FromHost(TogetherKind kind, byte[] payload)
        {
            switch (kind)
            {
                case TogetherKind.Welcome when syncing && TogetherMessages.TryWelcome(payload, out TogetherWelcome hail) && hail.Again == (State != null):
                    welcome = hail;
                    incoming = new byte[hail.Length];
                    got = 0;
                    break;
                case TogetherKind.Piece when incoming != null && TogetherMessages.TryPiece(payload, out int count) && count <= incoming.Length - got:
                    Array.Copy(payload, 1, incoming, got, count);
                    if ((got += count) < incoming.Length) break;
                    byte[] all = incoming;
                    incoming = null;
                    syncing = false;
                    if (State == null) World = all;
                    else Again(all);
                    break;
                case TogetherKind.Now when guest != null && !syncing && TogetherMessages.TryNow(payload, out TogetherNow now):
                    if (wire.State == WireState.Open) Flush();
                    else guest.Compare(State);
                    int mine = now.From == Slot ? now.Number : 0;
                    if (mine > 0) answered = mine;
                    var built = new HashSet<string>(State.Built);
                    guest.Answer(State, now.Changes, mine, mine > 0 ? now.Given : null);
                    Came(built);
                    break;
                case TogetherKind.Clock when State != null && TogetherMessages.TryClock(payload, out TogetherClock time):
                    State.Day = time.Day;
                    Asleeps(time.Asleep);
                    ClockCame?.Invoke(time);
                    break;
            }
        }

        /// <summary>Back after a lost connection: the shared things anew, then the wishes the host never saw.</summary>
        private void Again(byte[] block)
        {
            AdventureState theirs;
            try { theirs = AdventureState.Read(block); }
            catch (Exception e) when (e is IOException || e is InvalidDataException)
            {
                Hello();
                return;
            }
            guest.Compare(State);
            var back = new List<Need>();
            foreach (TogetherWish wish in guest.Pending)
                if (wish.Number <= welcome.Taken)
                    foreach ((int number, List<Need> given) in welcome.Given)
                        if (number == wish.Number)
                            back.AddRange(given);
            var built = new HashSet<string>(State.Built);
            guest.Again(State, TogetherShared.Of(theirs), welcome.Taken);
            TogetherRules.GiveBack(State, back);
            Came(built);
            Send(0, TogetherMessages.Ready());
            foreach (TogetherWish wish in guest.Pending) Send(0, TogetherMessages.Wish(wish));
            // The last bag may have been lost with the line.
            bagSent = null;
        }

        private void GuestTick(float step)
        {
            if ((bagWait += step) < BagEvery || syncing) return;
            bagWait = 0f;
            SendBag();
        }

        private void SendBag()
        {
            if (State == null) return;
            byte[] bag = TogetherBags.Pack(State.Me.Bag);
            if (Same(bag, bagSent)) return;
            bagSent = bag;
            Send(0, TogetherMessages.BagIs(answered, bag));
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        private void Say(float step)
        {
            if (HereCount < 2) return;
            here += step;
            bool moved = Math.Abs(pose.X - poseSent.X) + Math.Abs(pose.Y - poseSent.Y) + Math.Abs(pose.Z - poseSent.Z) > .02f
                || Math.Abs(pose.Yaw - poseSent.Yaw) + Math.Abs(pose.Pitch - poseSent.Pitch) > 1f
                || pose.Flags != poseSent.Flags || pose.Held != poseSent.Held || pose.Deed != poseSent.Deed;
            if (here < (moved ? Moving : Standing)) return;
            here = 0f;
            poseSent = pose;
            Send(255, TogetherMessages.Here(pose));
        }

        private void Glide(float step)
        {
            float share = 1f - (float)Math.Exp(-step * 12f);
            for (int i = 0; i < friends.Count; i++)
            {
                Friend friend = friends[i];
                Member member = members[friend.Slot];
                if (!friend.Seen) continue;
                TogetherPose to = member.To;
                // Who is far off all at once went through a door or to bed: no gliding through walls.
                float t = Math.Abs(to.X - friend.X) + Math.Abs(to.Z - friend.Z) > 10f ? 1f : share;
                friend.X += (to.X - friend.X) * t;
                friend.Y += (to.Y - friend.Y) * t;
                friend.Z += (to.Z - friend.Z) * t;
                friend.Yaw += TogetherMessages.Wrap(to.Yaw - friend.Yaw) * t;
                friend.Pitch += (to.Pitch - friend.Pitch) * t;
                friend.Held = to.Held;
                friend.Deed = to.Deed;
                friend.Flags = to.Flags;
            }
        }
    }
}
