using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Wildbrush.Adventure.Play
{
    public enum TogetherPhase
    {
        /// <summary>Not in the valley yet.</summary>
        Connecting,
        /// <summary>In, waiting for the land and the state.</summary>
        Loading,
        Playing,
        /// <summary>Refused, or left; <see cref="TogetherSession.Why"/>.</summary>
        Over,
    }

    /// <summary>Somebody else in the valley, for drawing. The place glides between the messages.</summary>
    public sealed class Friend
    {
        public int Slot;
        public string Name = "";
        /// <summary>Which of the four people, 0 to 3; the seat's number until it has said.</summary>
        public int Person;
        /// <summary>Connected now.</summary>
        public bool Here;
        /// <summary>It has said where it is: only then draw it.</summary>
        public bool Seen;
        public float X, Y, Z, Yaw, Pitch;
        public string Held = "", Deed = "";
        public TogetherFlags Flags;
    }

    /// <summary>One answer of the server's saves.</summary>
    public struct StoreAnswer
    {
        /// <summary>The HTTP status; 0 when the server was not reached.</summary>
        public int Status;
        public byte[] Body;
    }

    /// <summary>The server's HTTP side, with one's key (docs/adventure-valley.md, section 2). Main thread.</summary>
    public interface IStore
    {
        Task<StoreAnswer> Ask(string method, string path, byte[] body);
    }

    /// <summary>A valley as it came: load it, then <see cref="TogetherSession.Bind"/> its state.</summary>
    public sealed class ValleyWorld
    {
        public byte[] Land;
        public ValleySave Save;
        /// <summary>Seconds nobody was in; 0 when somebody was.</summary>
        public int Away;
    }

    /// <summary>Askings of the parts to be made again: who asked them, and each with its number.</summary>
    public sealed class TogetherAsks
    {
        public int Who, Number;
        public readonly List<(int asking, byte[] message)> Asks = new List<(int, byte[])>();
    }

    /// <summary>
    /// One game's side of a valley: what goes over the wire and what it does to the state. Any game may lead, and
    /// the lead moves in one <see cref="Update"/>. No Unity, so that whole games can be played against a
    /// <see cref="Table"/> in tests. <see cref="Together"/> and <see cref="Valley"/> join it to the game.
    /// </summary>
    public sealed class TogetherSession : IDisposable
    {
        private const float Look = .25f, ClockEvery = 2f, BagEvery = 1f, Moving = .1f, Standing = 1f, Beat = .25f;
        private const float Silence = 1f, AskAgain = .25f, SaveEvery = 20f, CopyEvery = 20f, PingEvery = 1f, LeaveWait = 2f, Retry = 5f;
        private const float BytesASecond = 512 * 1024, LogKept = 600f;
        private const int GivenKept = 16;
        private static readonly float[] Waits = { 1f, 2f, 4f, 8f, 10f };

        private sealed class Member
        {
            public readonly Friend Friend = new Friend();
            public TogetherPose To;
            public readonly Player Player = new Player();
            /// <summary>Has the world and is told what happens.</summary>
            public bool Ready;
            // All below is the leader's, while it sends the state.
            public bool Syncing, Have;
            public Task<byte[]> Packing;
            public byte[] World;
            public int Sent, Version;
        }

        /// <summary>A change the leader told, kept until the server surely has passed it on.</summary>
        private sealed class Entry_
        {
            public int Version, From, Number, Players, TakenBefore, Mark;
            public float At;
            public TogetherShared Before;
            public TogetherChanges Changes;
        }

        private readonly IWire wire;
        private readonly IStore store;
        private readonly ValleyFiles files;
        private readonly string address, name, key;
        private readonly Member[] members = new Member[4];
        private readonly List<Friend> friends = new List<Friend>();
        private readonly List<Entry_> log = new List<Entry_>();
        private readonly List<Func<bool>> waiting = new List<Func<bool>>();
        private readonly List<TogetherNow> early = new List<TogetherNow>();
        /// <summary>What guests sent while the lead was mine but the state not yet.</summary>
        private readonly List<(int from, byte[] frame)> held_ = new List<(int, byte[])>();
        private readonly int[] taken = new int[4];
        private readonly List<(int number, List<Need> given)>[] given = new List<(int, List<Need>)>[4];
        private TogetherHostCopy host;
        /// <summary>What was told in the lead, mine or heard, for who leads next and missed it.</summary>
        private readonly List<(float at, TogetherNow now)> past = new List<(float, TogetherNow)>();
        /// <summary>What was done on a copy that had to be given up, to be done again on the one loaded anew.</summary>
        private readonly List<TogetherNow> redo = new List<TogetherNow>();
        private byte[] keptBag;
        /// <summary>The copy the present line of leads began from.</summary>
        private int baseTurn, baseVersion;
        /// <summary>The leader's: the last version known to be in what the server keeps, or to be where it began.</summary>
        private int keptVersion;
        private int snapshots;
        /// <summary>Back without knowing whether the server keeps a state this copy does not come from.</summary>
        private bool unsure, lost;
        /// <summary>Something was done without a line and may not be safe yet: it is kept on disk as well.</summary>
        private bool carrying, fileRead;
        /// <summary>A guest's last list that was not empty: the file keeps it, with the bag as it is now.</summary>
        private (List<TogetherNow> changes, TogetherAsks parts) filed;
        private float through;
        /// <summary>A guest deletes its file only this long after all was answered: the leader has saved by then.</summary>
        private const float ThroughFor = 30f;
        private const int AskingsKept = 4000;
        /// <summary>The askings of the parts that are in this state, so that one sent again changes nothing. Saved.</summary>
        private readonly HashSet<(int who, int asking)> askings = new HashSet<(int, int)>();
        private readonly Queue<(int who, int asking)> askingsInOrder = new Queue<(int, int)>();
        private TogetherGuestCopy guest;
        private float unanswered, look, clock, bagWait, here, retry, budget, silent, ask, ping, saveIn, copyIn, age, leaving, failed;
        private int tries, asleepTold = -1, answered, number, mark, passedMark, version, got, away;
        private bool seated, entered, syncing, night, wasNight, dirty, soon, uploading, fetching;
        private TogetherWelcome welcome;
        private byte[] incoming, bagSent, land;
        private ValleySave last;
        private TogetherPose pose, poseSent;

        public bool IsHost { get; private set; }
        public string Code { get; }
        public int Slot { get; private set; } = -1;
        /// <summary>The slot that leads.</summary>
        public int Lead { get; private set; } = -1;
        public int Turn { get; private set; }
        public int Version => IsHost ? host?.Version ?? version : version;
        public TogetherPhase Phase { get; private set; }
        /// <summary>Why it is over: "code", "full", "version" ... or "" when we left.</summary>
        public string Why { get; private set; } = "";
        public AdventureState State { get; private set; }
        /// <summary>The bags of the four, by slot.</summary>
        public TogetherBags Bags { get; } = new TogetherBags();
        /// <summary>The changing part as the game has it now. Without it only the state is saved.</summary>
        public Func<ValleySave> Snapshot { get; set; }
        /// <summary>The land and state to begin with; null once bound.</summary>
        public ValleyWorld World { get; private set; }
        /// <summary>Lies awaiting the night; set by the game.</summary>
        public bool Asleep { get; set; }
        /// <summary>The hour here, set by the game; the leader's counts.</summary>
        public float Hour { get; set; }
        /// <summary>Packing and writing beside the game; off in tests that must run the same twice.</summary>
        public bool Aside { get; set; } = true;
        /// <summary>How much of the state has come, 0 to 1.</summary>
        public float Come => incoming != null ? got / (float)incoming.Length : 0f;
        /// <summary>The wishes of one's own that the leader has not answered.</summary>
        public int Open => guest?.Pending.Count ?? 0;
        public bool Leaving { get; private set; }
        /// <summary>No line just now.</summary>
        public bool Offline => Phase != TogetherPhase.Over && wire.State == WireState.Lost;
        /// <summary>The others who are in, in the order of their places.</summary>
        public IReadOnlyList<Friend> Friends => friends;
        private int person = -1;
        /// <summary>Which of the four people I am: the chosen one, else the seat's number. Set, the others hear it at once.</summary>
        public int Person
        {
            get => person >= 0 ? person : Slot;
            set
            {
                if (value < 0 || value > 3 || value == person) return;
                person = value;
                SayWho(255);
            }
        }

        private void SayWho(int to)
        {
            if (person >= 0) Send(to, TogetherMessages.Am(person));
        }
        /// <summary>How many are connected, oneself included, and how many of them lie in bed.</summary>
        public int HereCount { get; private set; } = 1;
        public int AsleepCount { get; private set; }
        public bool AllAsleep => HereCount >= 2 && AsleepCount >= HereCount;
        /// <summary>Counts the pings: what was sent under a number below <see cref="PassedMark"/> has reached the server.</summary>
        public int Mark => mark;
        public int PassedMark => passedMark;
        /// <summary>A part's, over a reload.</summary>
        public TogetherAsks Carried { get; set; }
        /// <summary>The parts' askings that are not safe yet, for the disk.</summary>
        public Func<TogetherAsks> PartsUnsent { get; set; }

        /// <summary>Notes an asking as being in this state; false when it was already.</summary>
        public bool Asked(int who, int asking)
        {
            if (!askings.Add((who, asking))) return false;
            askingsInOrder.Enqueue((who, asking));
            while (askingsInOrder.Count > AskingsKept) askings.Remove(askingsInOrder.Dequeue());
            return true;
        }
        /// <summary>How many snapshots went to the server, and the last of them it took.</summary>
        public int Snapshots => snapshots;
        public int KeptSnapshot { get; private set; }
        /// <summary>How often the line was lost, when last, and the seconds this session has run.</summary>
        public int Losses { get; private set; }
        public float LostAt { get; private set; }
        public float Age => age;
        /// <summary>Seconds since the last word of who leads.</summary>
        public float Unheard => silent;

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
        /// <summary>The leader's: a guest is ready, or ready again: the parts send it everything.</summary>
        public event Action<int> Arrived;
        /// <summary>Once each update while the valley lasts, also under a page: the parts' beat.</summary>
        public event Action<float> Stepped;
        /// <summary>The lead moved: <see cref="IsHost"/> and <see cref="Lead"/> say to whom.</summary>
        public event Action Moved;
        /// <summary>
        /// The valley is about to be loaded anew, whole: this state and world are given up. Who listens to this session
        /// lets go of it here; what must survive goes into <see cref="Carried"/>.
        /// </summary>
        public event Action Reloading;
        /// <summary>One is about to leave: the parts say what they have not said yet.</summary>
        public event Action Closing;
        /// <summary>Something that happened elsewhere.</summary>
        public event Action<TogetherTold> Told;
        /// <summary>A card was built elsewhere.</summary>
        public event Action<string> CardCame;
        /// <summary>A guest: the leader's time.</summary>
        public event Action<TogetherClock> ClockCame;
        /// <summary>A line about who came and went.</summary>
        public event Action<string> Notice;

        private TogetherSession(IWire wire, string address, IStore store, ValleyFiles files, string code, string name, string key)
        {
            this.wire = wire;
            this.address = address;
            this.store = store;
            this.files = files;
            this.name = name;
            this.key = key;
            Code = code;
            for (int i = 0; i < 4; i++) given[i] = new List<(int, List<Need>)>();
            wire.Open(address);
        }

        /// <summary>Into a valley. <see cref="World"/> comes; load it and <see cref="Bind"/> its state.</summary>
        public static TogetherSession Enter(IWire wire, string address, IStore store, ValleyFiles files, string code, string name, string key) =>
            new TogetherSession(wire, address, store, files, code, name, key);

        /// <summary>
        /// Into a valley just made of the adventure with this state (slot 0, the land is on the server already).
        /// </summary>
        public static TogetherSession Share(IWire wire, string address, IStore store, ValleyFiles files, string code, string name, string key, AdventureState state) =>
            new TogetherSession(wire, address, store, files, code, name, key) { State = state };

        /// <summary>A part's message: from a guest to the leader; from the leader to one who is ready, or (below 0) to all.
        /// Who does not yet have the world does not listen.</summary>
        public void SendPart(int slot, byte[] payload)
        {
            if (Phase != TogetherPhase.Playing) return;
            if (!IsHost)
            {
                if (!syncing) Send(Lead, payload);
                return;
            }
            dirty = true;
            // To all in one go: who leads anew may not know yet who has the world.
            if (slot < 0) Send(255, payload);
            else if (slot != Slot && members[slot] != null && members[slot].Ready) Send(slot, payload);
        }

        // ---- the beat ----

        public void Update(float step)
        {
            if (Phase == TogetherPhase.Over) return;
            age += step;
            Connect(step);
            silent += step;
            while (Phase != TogetherPhase.Over && wire.Take(out string text, out byte[] bytes))
                if (text != null) Server(text);
                else if (bytes != null && bytes.Length > 1) From(bytes[0], bytes);
            if (Phase == TogetherPhase.Over) return;
            for (int i = waiting.Count - 1; i >= 0 && Phase != TogetherPhase.Over; i--)
                if (i < waiting.Count && waiting[i]())
                    waiting.RemoveAt(i);
            if (Phase == TogetherPhase.Over) return;
            Glide(step);
            if (!Leaving) Stepped?.Invoke(step);
            if (Phase == TogetherPhase.Playing) Keep(step);
            if (wire.State != WireState.Open)
            {
                // A guest without a line keeps its wishes for later.
                if (guest != null && !Leaving && (look += step) >= Look)
                {
                    look = 0f;
                    guest.Compare(State);
                }
                if (Leaving) Gone_();
                return;
            }
            // Before "in" nothing but "enter" may be said.
            if (!seated) return;
            if ((ping += step) >= PingEvery)
            {
                ping = 0f;
                wire.Send("{\"do\":\"ping\",\"t\":" + WireText.Of(++mark) + "}");
            }
            Watch(step);
            if (Phase == TogetherPhase.Playing)
            {
                if ((look += step) >= Look) Flush();
                Say(step);
                SayBag(step);
                if (IsHost) HostTick(step);
                else GuestTick(step);
            }
            if (Leaving && ((leaving += step) >= LeaveWait || (IsHost ? !uploading && !soon && !dirty : guest == null || guest.Pending.Count == 0))) Gone_();
        }

        /// <summary>Nothing from the leader: say so to the server, which moves the lead if it hears nothing either.</summary>
        private void Watch(float step)
        {
            if (IsHost || Lead == Slot || Leaving || Lead < 0 || members[Lead] == null || silent < Silence || (ask += step) < AskAgain) return;
            ask = 0f;
            wire.Send("{\"do\":\"quiet\",\"turn\":" + WireText.Of(Turn) + "}");
        }

        /// <summary>Compare now, so that what was done is on its way before anything said about it.</summary>
        public void Flush()
        {
            look = 0f;
            if (Phase != TogetherPhase.Playing || Leaving) return;
            if (IsHost)
            {
                if (host == null) return;
                TogetherShared before = host.Agreed;
                TogetherChanges changes = host.Compare(State);
                if (changes != null) Publish(before, changes, Slot, ++number, State.Players.Count, null);
            }
            else if (guest != null && !syncing && wire.State == WireState.Open)
            {
                TogetherWish wish = guest.Compare(State);
                if (wish != null) Send(Lead, TogetherMessages.Wish(wish));
            }
        }

        /// <summary>Where this game's walker is. Sent ten times a second while it changes, else once.</summary>
        public void Pose(in TogetherPose now) => pose = now;

        public void Tell(TogetherTold told)
        {
            if (Phase != TogetherPhase.Playing) return;
            Flush();
            if (told.What == "goal") SaveSoon();
            Send(255, TogetherMessages.Told(told));
        }

        /// <summary>The leader saves at once: a card was built, a night slept, a goal reached.</summary>
        public void SaveSoon()
        {
            if (IsHost) soon = dirty = true;
        }

        /// <summary>
        /// Leave. What is open goes first: the leader saves, a guest waits for its answers, both two seconds at most;
        /// keep calling <see cref="Update"/> until the phase is <see cref="TogetherPhase.Over"/>.
        /// </summary>
        public void Leave()
        {
            if (Phase == TogetherPhase.Over || Leaving) return;
            if (Phase != TogetherPhase.Playing || wire.State != WireState.Open)
            {
                if (Phase == TogetherPhase.Playing) WriteCopy(false);
                Gone_();
                return;
            }
            Flush();
            Closing?.Invoke();
            SendBag();
            last = Take();
            Leaving = true;
            WriteCopy(false);
            if (IsHost) SaveSoon();
        }

        private void Gone_()
        {
            if (Phase == TogetherPhase.Over) return;
            if (wire.State == WireState.Open)
            {
                // The bag as it is now: a refund may have come since it was last said.
                if (Phase == TogetherPhase.Playing && !IsHost) SendBag();
                wire.Send("{\"do\":\"leave\"}");
            }
            End("");
        }

        /// <summary>At once, without waiting for anything.</summary>
        public void Dispose()
        {
            Leave();
            Gone_();
        }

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
            waiting.Clear();
            wire.Dispose();
        }

        // ---- the server ----

        private void Connect(float step)
        {
            if (wire.State == WireState.Open)
            {
                if (entered) return;
                entered = true;
                wire.Send("{\"do\":\"enter\",\"v\":2,\"name\":" + WireText.Quote(name) + ",\"key\":" + WireText.Quote(key) + "}");
            }
            else if (wire.State != WireState.Opening)
            {
                if (entered) Unline();
                if ((retry += step) < Waits[Math.Min(tries, Waits.Length - 1)]) return;
                retry = 0f;
                tries++;
                wire.Open(address);
            }
        }

        private void Unline()
        {
            if (seated)
            {
                Losses++;
                // A line that goes again before all was said: from the first time on.
                if (!lost) LostAt = age;
                lost = carrying = true;
                through = 0f;
            }
            entered = seated = false;
            syncing = fetching = false;
            incoming = null;
            early.Clear();
        }

        private void Server(string text)
        {
            Dictionary<string, object> said = WireText.Read(text);
            if (said == null) return;
            int slot = WireText.Number(said, "slot");
            bool known = slot >= 0 && slot < 4;
            switch (WireText.Text(said, "is"))
            {
                case "in" when known && WireText.Number(said, "lead") >= 0 && WireText.Number(said, "lead") < 4:
                    In(said, slot);
                    break;
                case "came" when known && slot != Slot:
                    // Also one who is here already: it came anew.
                    Came(slot, WireText.Text(said, "name"));
                    Count();
                    SayWho(slot);
                    Notice?.Invoke(members[slot].Friend.Name + " is here");
                    break;
                case "gone" when known && members[slot] != null:
                    Notice?.Invoke(members[slot].Friend.Name + " has left");
                    Gone(slot);
                    Count();
                    break;
                case "leads" when known:
                    Leads(slot, WireText.Number(said, "turn", Turn), WireText.Number(said, "passed", 0));
                    break;
                case "pong":
                    passedMark = Math.Max(passedMark, WireText.Number(said, "t", 0));
                    break;
                case "no":
                    End(WireText.Text(said, "why") ?? "no");
                    break;
            }
        }

        private void In(Dictionary<string, object> said, int slot)
        {
            Slot = slot;
            seated = true;
            tries = 0;
            retry = silent = 0f;
            int turn = WireText.Number(said, "turn", 0), passed = WireText.Number(said, "passed", 0);
            for (int i = 0; i < 4; i++) Gone(i);
            if (said.TryGetValue("players", out object list) && list is List<object> players)
                foreach (object one in players)
                    if (one is Dictionary<string, object> p)
                    {
                        int at = WireText.Number(p, "slot");
                        if (at >= 0 && at < 4 && at != Slot && p.TryGetValue("here", out object h) && h is true) Came(at, WireText.Text(p, "name"));
                    }
            Lead = WireText.Number(said, "lead");
            SayWho(255);
            // Back after a lost line: nothing new is wished until the old wishes have gone again, in their order.
            if (guest != null && Lead != Slot) syncing = true;
            away = Math.Max(0, WireText.Number(said, "away", 0));
            Count();
            if (guest == null && host == null)
            {
                // The first time in.
                Turn = turn;
                if (State != null)
                {
                    version = passed;
                    Begin();
                    return;
                }
                Phase = TogetherPhase.Loading;
                FetchLand();
                return;
            }
            if (Lead == Slot)
            {
                // Alone again after a lost line: one's own copy goes on, unless others have played since.
                Offer(Turn, turn, passed);
                return;
            }
            if (IsHost)
            {
                Follow(null);
                // My count ran on by itself: it says nothing about the leader's.
                version = -1;
            }
            // Another has led since: my count says nothing about what the leader holds.
            if (turn != Turn) version = -1;
            Turn = turn;
            Hello(false);
            // After every enter, so that the server knows who has the world.
            Send(255, TogetherMessages.Ready());
            Moved?.Invoke();
        }

        private void Leads(int lead, int turn, int passed)
        {
            if (Slot < 0) return;
            bool was = IsHost;
            if (lead != Slot) held_.Clear();
            Lead = lead;
            silent = 0f;
            asleepTold = -1;
            if (guest == null && host == null)
            {
                // Still loading. Whoever sends us the state is another now.
                Turn = turn;
                incoming = null;
                syncing = false;
                if (lead == Slot) Fetch(passed);
                else if (land != null) Hello(false);
                Moved?.Invoke();
                return;
            }
            int held = Turn;
            Turn = turn;
            // One who is leaving and gets the lead saves what it holds first.
            if (lead == Slot && Leaving) soon = dirty = true;
            if (lead == Slot)
            {
                if (version >= passed && !syncing) Take_(passed);
                else Offer(held, turn, passed);
            }
            else if (was) Follow(passed);
            else
            {
                Hello(!syncing);
                if (!syncing)
                    foreach (TogetherWish wish in guest.Pending)
                        Send(Lead, TogetherMessages.Wish(wish));
            }
            Moved?.Invoke();
        }

        /// <summary>The lead is mine: from my own copy, in this same frame. Nothing is packed or sent but the news.</summary>
        private void Take_(int passed)
        {
            if (IsHost) return;
            IsHost = true;
            if (guest == null) return;
            var built = new HashSet<string>(State.Built);
            guest.Compare(State);
            List<TogetherWish> open = new List<TogetherWish>(guest.Pending);
            guest.Agreed.PutInto(State);
            keptVersion = version;
            lost = unsure = false;
            host = new TogetherHostCopy(guest.Agreed.Clone(), Math.Max(version, passed));
            number = Math.Max(guest.Number, taken[Slot]);
            guest = null;
            syncing = false;
            incoming = null;
            early.Clear();
            log.Clear();
            // My own open wishes are taken at once as mine.
            foreach (TogetherWish wish in open)
            {
                if (wish.Number <= taken[Slot]) continue;
                TogetherShared before = host.Agreed;
                TogetherChanges changes = host.Take(State, wish.Changes, wish.Players, out List<Need> back);
                TogetherRules.GiveBack(State, back);
                Publish(before, changes, Slot, wish.Number, wish.Players, null);
            }
            CardsSince(built);
            foreach (TogetherNow missed in redo) Redo(missed);
            redo.Clear();
            dirty = true;
            Held();
        }

        /// <summary>Now that the state is mine: what came meanwhile.</summary>
        private void Held()
        {
            (int from, byte[] frame)[] all = held_.ToArray();
            held_.Clear();
            foreach ((int from, byte[] frame) in all) From(from, frame);
        }

        /// <summary>
        /// I led and am no longer. What I did after <paramref name="passed"/> (null: not known, the leader's state will
        /// say) was never told to anyone: it becomes wishes.
        /// </summary>
        private void Follow(int? passed)
        {
            if (!IsHost) return;
            TogetherShared before = host.Agreed;
            TogetherChanges changes = host.Compare(State);
            if (changes != null) Publish(before, changes, Slot, ++number, State.Players.Count, null);
            var open = new List<TogetherWish>();
            TogetherShared told = host.Agreed;
            bool first = true;
            var back = new int[] { -1, -1, -1, -1 };
            foreach (Entry_ entry in log)
            {
                if (passed.HasValue ? entry.Version <= passed.Value : entry.Mark < passedMark) continue;
                if (first) told = entry.Before;
                first = false;
                if (back[entry.From] < 0) back[entry.From] = entry.TakenBefore;
                if (entry.From == Slot) open.Add(new TogetherWish { Number = entry.Number, Players = entry.Players, Changes = entry.Changes });
            }
            // What others wished and nobody heard of was not taken: they still have it and send it again.
            for (int i = 0; i < 4; i++)
                if (back[i] >= 0)
                {
                    taken[i] = back[i];
                    int most = back[i];
                    given[i].RemoveAll(g => g.number > most);
                }
            version = passed ?? host.Version;
            IsHost = false;
            host = null;
            log.Clear();
            guest = new TogetherGuestCopy(State, told, open, number);
            bagSent = null;
            foreach (Member member in members)
                if (member != null)
                {
                    member.Syncing = false;
                    member.Packing = null;
                    member.World = null;
                }
            if (!passed.HasValue) return;
            Hello(true);
            foreach (TogetherWish wish in guest.Pending) Send(Lead, TogetherMessages.Wish(wish));
        }

        // ---- the land and the state ----

        private void Then<T>(Task<T> task, Action<T> act) => waiting.Add(() =>
        {
            if (!task.IsCompleted) return false;
            act(task.Status == TaskStatus.RanToCompletion ? task.Result : default);
            return true;
        });

        private string At(string what) => "/valley/" + Code + "/" + what;

        private void FetchLand()
        {
            land = files?.Land(Code);
            if (land != null)
            {
                Landed();
                return;
            }
            Then(store.Ask("GET", At("land"), null), answer =>
            {
                if (answer.Status != 200 || answer.Body == null || answer.Body.Length == 0)
                {
                    // Try again in a while; the server or the line may be slow.
                    float due = age + Retry;
                    waiting.Add(() =>
                    {
                        if (age < due) return false;
                        FetchLand();
                        return true;
                    });
                    return;
                }
                land = answer.Body;
                files?.PutLand(Code, land);
                Landed();
            });
        }

        private void Landed()
        {
            if (Phase != TogetherPhase.Loading) return;
            if (Lead == Slot) Fetch(0);
            else if (wire.State == WireState.Open) Hello(false);
        }

        /// <summary>Nobody to ask: the server's state, or one's own copy where that is newer.</summary>
        private void Fetch(int passed)
        {
            if (fetching || land == null) return;
            fetching = true;
            Then(store.Ask("GET", At("state"), null), answer =>
            {
                fetching = false;
                if (Lead != Slot || State != null && World == null && Phase != TogetherPhase.Loading) return;
                ValleySave theirs = null;
                if (answer.Status == 200 && !ValleySave.TryUnpack(answer.Body, out theirs)) theirs = null;
                ValleySave mine = files?.Copy(Code);
                bool none = answer.Status == 404 || answer.Status == 409;
                // One's own only where it is further: the same number stored may hold more of the others.
                ValleySave best = mine != null && (theirs == null || !Descends(theirs.Turn, theirs.Version, mine)) ? mine : theirs;
                if (answer.Status != 200 && !none || best == null)
                {
                    float due = age + Retry;
                    waiting.Add(() =>
                    {
                        if (age < due) return false;
                        Fetch(passed);
                        return true;
                    });
                    return;
                }
                if (best == mine && mine != theirs)
                    Put(mine.Turn, mine.Version, ValleySave.Zip(mine.Write()), taken_ => Arrived_(taken_ || theirs == null ? mine : theirs, passed));
                else Arrived_(best, passed);
            });
        }

        private void Arrived_(ValleySave save, int passed)
        {
            version = Math.Max(save.Version, passed);
            baseTurn = save.Turn;
            baseVersion = keptVersion = save.Version;
            ReadOwn(save);
            Arrive(save, away);
        }

        /// <summary>One's copy to the server before anything else is saved; told whether it was taken.</summary>
        private void Put(int turn, int held, byte[] zipped, Action<bool> then)
        {
            uploading = true;
            Then(store.Ask("PUT", At("state") + "?turn=" + WireText.Of(turn) + "&version=" + WireText.Of(held), zipped), answer =>
            {
                uploading = false;
                if (answer.Status == 0 || answer.Status >= 500)
                {
                    float due = age + Retry;
                    uploading = true;
                    waiting.Add(() =>
                    {
                        if (age < due) return false;
                        Put(turn, held, zipped, then);
                        return true;
                    });
                }
                else then(answer.Status >= 200 && answer.Status < 300);
            });
        }

        /// <summary>
        /// The one rule of saving: a state is only put by a copy that comes from the newest one kept. A copy of a later
        /// turn, or of the same turn and as far, does; any other is given up and the valley loaded anew.
        /// </summary>
        private static bool Descends(int turn, int version, ValleySave kept) => turn > kept.Turn || turn == kept.Turn && version >= kept.Version;

        /// <summary>I lead but may be behind: take what is stored, unless mine is newer.</summary>
        private void Offer(int held, int turn, int passed)
        {
            // held: the turn my copy is of.
            int mine = Version;
            Turn = turn;
            unsure = true;
            if (fetching) return;
            fetching = true;
            Then(store.Ask("GET", At("state"), null), answer =>
            {
                fetching = false;
                if (Lead != Slot || Phase != TogetherPhase.Playing) return;
                bool none = answer.Status == 404 || answer.Status == 409;
                if (answer.Status != 200 && !none)
                {
                    float due = age + Retry;
                    Turn = held;
                    waiting.Add(() =>
                    {
                        if (age < due) return false;
                        Offer(held, turn, passed);
                        return true;
                    });
                    return;
                }
                ValleySave theirs = null;
                if (answer.Status == 200) ValleySave.TryUnpack(answer.Body, out theirs);
                if (theirs != null && !Descends(held, mine, theirs))
                {
                    Anew(theirs, passed);
                    return;
                }
                ValleySave offered = Take();
                offered.Turn = held;
                offered.Version = mine;
                Put(held, mine, ValleySave.Zip(offered.Write()), took =>
                {
                    if (Lead != Slot || Phase != TogetherPhase.Playing) return;
                    if (!took && theirs != null)
                    {
                        Anew(theirs, passed);
                        return;
                    }
                    unsure = lost = false;
                    baseTurn = held;
                    baseVersion = keptVersion = mine;
                    if (!IsHost)
                    {
                        Take_(passed);
                        keptVersion = mine;
                        Moved?.Invoke();
                    }
                    SaveSoon();
                });
            });
        }

        /// <summary>
        /// Others have played since: the whole valley anew, as on first entering. What was done here that the server
        /// does not keep is carried over and done again there.
        /// </summary>
        private void Anew(ValleySave save, int passed)
        {
            if (!(save.State() is AdventureState)) return;
            Reloading?.Invoke();
            // Whoever listened does so to the old world.
            Part = null;
            Arrived = null;
            Stepped = null;
            Moved = null;
            Told = null;
            CardCame = null;
            ClockCame = null;
            Notice = null;
            Reloading = null;
            Snapshot = null;
            if (host != null)
            {
                TogetherShared before = host.Agreed;
                TogetherChanges changes = host.Compare(State);
                if (changes != null) Publish(before, changes, Slot, ++number, State.Players.Count, null);
            }
            // All that was told here, mine and heard: the loaded state says by the wish numbers what it has already.
            foreach ((float _, TogetherNow now) in past) Again_(now);
            if (host == null && guest != null)
            {
                guest.Compare(State);
                foreach (TogetherWish wish in guest.Pending)
                    Again_(new TogetherNow { Turn = Turn, From = Slot, Number = wish.Number, Changes = wish.Changes });
            }
            keptBag = TogetherBags.Pack(State.Me.Bag);
            IsHost = syncing = unsure = lost = false;
            host = null;
            guest = null;
            State = null;
            incoming = null;
            early.Clear();
            Phase = TogetherPhase.Loading;
            Arrived_(save, passed);
        }

        private void Again_(in TogetherNow now)
        {
            foreach (TogetherNow had in redo)
                if (had.From == now.From && had.Number == now.Number)
                    return;
            redo.Add(now);
        }

        // ---- what was done without a line, on disk ----

        private bool Undone(in TogetherNow now) => now.Number > taken[now.From];

        /// <summary>The same list that becomes wishes, beside the copy: the game may be closed before it is through.</summary>
        private void WriteOffline()
        {
            if (!carrying) return;
            if (IsHost) Flush();
            var changes = new List<TogetherNow>();
            foreach (TogetherNow now in redo)
                if (Undone(now))
                    changes.Add(now);
            if (IsHost)
            {
                foreach ((float _, TogetherNow now) in past)
                    if (now.Version > keptVersion)
                        changes.Add(now);
            }
            else if (guest != null)
                foreach (TogetherWish wish in guest.Pending)
                    changes.Add(new TogetherNow { From = Slot, Number = wish.Number, Changes = wish.Changes });
            TogetherAsks parts = Carried ?? PartsUnsent?.Invoke();
            if (changes.Count == 0 && (parts == null || parts.Asks.Count == 0))
            {
                if (IsHost)
                {
                    files.DropOffline(Code);
                    return;
                }
                // A guest keeps it a while longer (see Through), never with an older bag.
                if (filed.changes == null) return;
                (changes, parts) = filed;
            }
            else filed = (changes, parts);
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                to.Write(changes.Count);
                foreach (TogetherNow now in changes) Put_(to, TogetherMessages.Now(now));
                to.Write(parts?.Who ?? 0);
                to.Write(parts?.Number ?? 0);
                to.Write(parts?.Asks.Count ?? 0);
                if (parts != null)
                    foreach ((int asking, byte[] message) in parts.Asks)
                    {
                        to.Write(asking);
                        Put_(to, message);
                    }
                Put_(to, TogetherBags.Pack(State.Me.Bag));
            }
            files.PutOffline(Code, bytes.ToArray());
        }

        private static void Put_(BinaryWriter to, byte[] bytes)
        {
            to.Write(bytes.Length);
            to.Write(bytes);
        }

        /// <summary>A game that was closed before all was through: what it kept is done again, each thing once.</summary>
        private void ReadOffline()
        {
            if (fileRead) return;
            fileRead = true;
            byte[] file = files?.Offline(Code);
            if (file == null) return;
            try
            {
                var from = new BinaryReader(new MemoryStream(file));
                byte[] Block() => from.ReadBytes(from.ReadInt32());
                bool undone = false;
                for (int i = from.ReadInt32(); i > 0; i--)
                    if (TogetherMessages.TryNow(Block(), out TogetherNow now) && now.From >= 0 && now.From < 4 && Undone(now))
                    {
                        Again_(now);
                        undone |= now.From == Slot;
                    }
                var parts = new TogetherAsks { Who = from.ReadInt32(), Number = from.ReadInt32() };
                for (int i = from.ReadInt32(); i > 0; i--)
                {
                    int asking = from.ReadInt32();
                    parts.Asks.Add((asking, Block()));
                    undone |= !askings.Contains((parts.Who, asking));
                }
                byte[] bag = Block();
                if (parts.Asks.Count > 0) Carried = parts;
                // The bag of then only while something of then is missing; else the one of now is newer.
                if (undone) keptBag = bag;
                carrying = true;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException) { }
        }

        /// <summary>A guest: all was answered, and has been for a while.</summary>
        private void Through(float step)
        {
            if (!carrying || IsHost || guest == null) return;
            redo.RemoveAll(now => !Undone(now));
            if (wire.State != WireState.Open || syncing || lost || guest.Pending.Count > 0 || redo.Count > 0 || Carried != null
                || PartsUnsent?.Invoke().Asks.Count > 0)
            {
                through = 0f;
                return;
            }
            if ((through += step) < ThroughFor) return;
            carrying = false;
            files?.DropOffline(Code);
        }

        /// <summary>The leader: the server took a state.</summary>
        private void Safe()
        {
            if (!carrying || lost || unsure || redo.Count > 0 || Carried != null) return;
            carrying = false;
            files?.DropOffline(Code);
        }

        private void Arrive(ValleySave save, int away)
        {
            World = new ValleyWorld { Land = land, Save = save, Away = away };
        }

        /// <summary>The world is loaded: its state gets the own bag, and one plays.</summary>
        public void Bind(AdventureState state)
        {
            if (State != null || Phase == TogetherPhase.Over || World == null) return;
            State = state;
            World = null;
            // Only oneself; the others are counted anew.
            while (state.Players.Count > 1) state.Players.RemoveAt(state.Players.Count - 1);
            ReadOffline();
            TogetherBags.Unpack(keptBag ?? (Lead == Slot ? Bags.Of(Slot.ToString()) : welcome.Bag), state.Me.Bag);
            bool own = keptBag != null;
            keptBag = null;
            state.Me.Held = null;
            state.Me.Name = name;
            Begin();
            // The leader has another bag than this one: it is said.
            if (own) bagSent = null;
        }

        private void Begin()
        {
            Phase = TogetherPhase.Playing;
            Count();
            Perks.Settle(State);
            number = taken[Slot];
            if (Lead == Slot)
            {
                IsHost = true;
                host = new TogetherHostCopy(TogetherShared.Of(State), version);
                SaveSoon();
                Held();
            }
            else
            {
                guest = new TogetherGuestCopy(State) { Number = number };
                bagSent = TogetherBags.Pack(State.Me.Bag);
                Apply();
            }
            Send(255, TogetherMessages.Ready());
            foreach (TogetherNow now in redo)
                if (IsHost) Redo(now);
                else Send(Lead, TogetherMessages.Lost(now));
            // My next wish must not be taken for one of these.
            if (guest != null)
                foreach (TogetherNow now in redo)
                    if (now.From == Slot)
                        guest.Number = Math.Max(guest.Number, now.Number);
            // A guest keeps them until they are answered.
            if (IsHost) redo.Clear();
            Listed();
        }

        /// <summary>Into this computer's list, with the time it was last played.</summary>
        private void Listed()
        {
            if (files == null) return;
            var names = new List<string>();
            for (int i = 0; i < 4; i++)
                if (i == Slot) names.Add(name);
                else if (members[i] != null) names.Add(members[i].Friend.Name);
            files.Keep(new Known { Code = Code, Played = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Names = names.ToArray() });
        }

        // ---- saving ----

        private ValleySave Take()
        {
            // The world as it is, so that what came while leaving is in; as it was at leaving once the world is gone.
            ValleySave save = Snapshot?.Invoke() ?? (Leaving ? last : null) ?? new ValleySave();
            save.Turn = Turn;
            save.Version = Version;
            save.Hour = Hour;
            if (State != null)
            {
                // Who only visits is no player of the save.
                List<Player> players = State.Players;
                List<Player> others = players.GetRange(1, players.Count - 1);
                players.RemoveRange(1, others.Count);
                save.Blocks[AdventureState.Block] = State.Write();
                players.AddRange(others);
                Bags.Keep(Slot.ToString(), name, TogetherBags.Pack(State.Me.Bag));
            }
            save.Blocks[ValleySave.Own] = WriteOwn();
            return save;
        }

        private byte[] WriteOwn()
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                for (int i = 0; i < 4; i++)
                {
                    // One's own numbers are all in one's own state.
                    int most = i == Slot ? Math.Max(taken[i], guest?.Number ?? number) : taken[i];
                    // What waits to be done again is not in this state.
                    if (i == Slot)
                        foreach (TogetherNow now in redo)
                            if (now.From == i && Undone(now))
                                most = Math.Min(most, now.Number - 1);
                    to.Write(most);
                    to.Write(given[i].Count);
                    foreach ((int wish, List<Need> back) in given[i])
                    {
                        to.Write(wish);
                        to.Write(back.Count);
                        foreach (Need need in back)
                        {
                            to.Write(need.Item);
                            to.Write(need.Count);
                        }
                    }
                }
                Bags.Write(to);
                to.Write(askingsInOrder.Count);
                foreach ((int who, int asking) in askingsInOrder)
                {
                    to.Write(who);
                    to.Write(asking);
                }
            }
            return bytes.ToArray();
        }

        private void ReadOwn(ValleySave save)
        {
            for (int i = 0; i < 4; i++)
            {
                taken[i] = 0;
                given[i].Clear();
            }
            askings.Clear();
            askingsInOrder.Clear();
            if (!save.Blocks.TryGetValue(ValleySave.Own, out byte[] block)) return;
            try
            {
                var from = new BinaryReader(new MemoryStream(block));
                for (int i = 0; i < 4; i++)
                {
                    taken[i] = from.ReadInt32();
                    for (int n = from.ReadInt32(); n > 0 && n <= GivenKept; n--)
                    {
                        int wish = from.ReadInt32();
                        var back = new List<Need>();
                        for (int k = from.ReadInt32(); k > 0; k--) back.Add(new Need(from.ReadString(), from.ReadInt32()));
                        given[i].Add((wish, back));
                    }
                }
                Bags.Read(from);
                // A save of before has no askings.
                if (from.BaseStream.Position < from.BaseStream.Length)
                    for (int n = from.ReadInt32(); n > 0; n--) Asked(from.ReadInt32(), from.ReadInt32());
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException) { }
        }

        /// <summary>The leader's saves to the server, and everybody's own copy on disk.</summary>
        private void Keep(float step)
        {
            if (fetching) return;
            if (Leaving)
            {
                // Also what was taken after the last save went off.
                if (IsHost && !unsure && (soon || dirty) && !uploading && wire.State == WireState.Open) Upload();
                return;
            }
            Through(step);
            if ((copyIn += step) >= CopyEvery) WriteCopy(true);
            if (!IsHost)
            {
                soon = false;
                return;
            }
            if (failed > 0f) failed -= step;
            saveIn = dirty ? saveIn + step : 0f;
            if (!unsure && !uploading && failed <= 0f && wire.State == WireState.Open && (soon || saveIn >= SaveEvery)) Upload();
        }

        private void WriteCopy(bool aside)
        {
            copyIn = 0f;
            if (files == null || State == null) return;
            Listed();
            WriteOffline();
            byte[] raw = Take().Write();
            string code = Code;
            ValleyFiles to = files;
#if !UNITY_WEBGL || UNITY_EDITOR
            if (aside && Aside)
            {
                Task.Run(() => to.PutCopy(code, ValleySave.Zip(raw)));
                return;
            }
#endif
            to.PutCopy(code, ValleySave.Zip(raw));
        }

        private void Upload()
        {
            uploading = true;
            soon = dirty = false;
            saveIn = 0f;
            // Numbers the parts' askings first, so that this state knows them as its own.
            if (carrying) PartsUnsent?.Invoke();
            int shot = ++snapshots, held = Version;
            ValleySave save = Take();
            string path = At("state") + "?turn=" + WireText.Of(save.Turn) + "&version=" + WireText.Of(save.Version);
            Then(ValleySave.Zipped(save.Write(), Aside), zipped => Then(store.Ask("PUT", path, zipped), answer =>
            {
                uploading = false;
                if (answer.Status >= 200 && answer.Status < 300)
                {
                    KeptSnapshot = shot;
                    keptVersion = Math.Max(keptVersion, held);
                    Safe();
                }
                // 409: somebody else leads or is further; theirs counts.
                if ((answer.Status < 200 || answer.Status >= 300) && answer.Status != 409)
                {
                    dirty = true;
                    saveIn = SaveEvery;
                    failed = Retry;
                }
            }));
        }

        // ---- the others ----

        private void Came(int slot, string called)
        {
            Member member = members[slot];
            if (member == null)
            {
                members[slot] = member = new Member();
                member.Friend.Slot = member.Friend.Person = slot;
                int at = 0;
                while (at < friends.Count && friends[at].Slot < slot) at++;
                friends.Insert(at, member.Friend);
            }
            member.Friend.Name = member.Player.Name = called ?? "";
            bagSent = null;
            member.Friend.Here = true;
            member.Ready = member.Syncing = false;
            member.Packing = null;
            member.World = null;
        }

        private void Gone(int slot)
        {
            Member member = members[slot];
            if (member == null) return;
            member.Friend.Here = false;
            friends.Remove(member.Friend);
            members[slot] = null;
        }

        /// <summary>Those who are here now play: oneself first. Costs follow how many they are.</summary>
        private void Count()
        {
            int count = 1;
            for (int i = 0; i < 4; i++)
                if (members[i] != null)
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
                if (members[i] != null && State.Players.Count < 4)
                    State.Players.Add(members[i].Player);
        }

        private void Hello(bool whole)
        {
            // Until the answer is here, what the leader tells is kept for later.
            syncing = !whole;
            incoming = null;
            unanswered = 0f;
            bagSent = null;
            if (syncing) early.Clear();
            Send(Lead, TogetherMessages.Hello(State != null, whole, Turn, version));
        }

        private void Send(int to, byte[] payload)
        {
            if (wire.State != WireState.Open || !seated || to < 0) return;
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
            if (!IsHost && Lead == Slot && (kind == TogetherKind.Hello || kind == TogetherKind.Wish || kind == TogetherKind.Ready || kind == TogetherKind.Lost || kind == (TogetherKind)SharedKind.Things))
            {
                if (held_.Count < 4096) held_.Add((from, frame));
                return;
            }
            if (from == Lead) silent = 0f;
            if (member == null) return;
            if (kind == TogetherKind.Here)
            {
                if (!TogetherMessages.TryHere(payload, out TogetherPose at)) return;
                member.To = at;
                if (member.Friend.Seen) return;
                member.Friend.Seen = true;
                member.Friend.X = at.X;
                member.Friend.Y = at.Y;
                member.Friend.Z = at.Z;
                member.Friend.Yaw = at.Yaw;
            }
            else if (kind == TogetherKind.Am)
            {
                if (TogetherMessages.TryAm(payload, out int who)) member.Friend.Person = who;
            }
            else if (kind == TogetherKind.Told)
            {
                if (Phase != TogetherPhase.Playing || !TogetherMessages.TryTold(payload, out TogetherTold told)) return;
                if (told.What == "goal") SaveSoon();
                Told?.Invoke(told);
            }
            else if (kind == TogetherKind.Ready)
            {
                if (IsHost && member.Syncing) return;
                member.Ready = true;
                // It has the world now, or again: the parts send it all they share.
                if (IsHost && Phase == TogetherPhase.Playing) Arrived?.Invoke(from);
            }
            else if (kind == TogetherKind.BagIs)
            {
                if (!TogetherMessages.TryBagIs(payload, out (int answered, byte[] bag) has)) return;
                given[from].RemoveAll(g => g.number <= has.answered);
                Bags.Keep(from.ToString(), member.Friend.Name, has.bag);
                dirty = true;
            }
            else if (payload[0] >= 32)
            {
                if (IsHost ? member.Ready : from == Lead && !syncing) Part?.Invoke(from, payload);
            }
            else if (IsHost) FromGuest(from, member, kind, payload);
            else if (from == Lead) FromLead(kind, payload);
        }

        private void FromGuest(int slot, Member member, TogetherKind kind, byte[] payload)
        {
            if (Phase != TogetherPhase.Playing) return;
            switch (kind)
            {
                case TogetherKind.Hello when TogetherMessages.TryHello(payload, out (bool have, bool whole, int turn, int version) hello):
                    Flush();
                    member.Syncing = false;
                    member.World = null;
                    member.Packing = null;
                    // It has heard all there was: nothing to send.
                    if (hello.have && (hello.whole || hello.version == host.Version && hello.turn == Turn))
                    {
                        member.Ready = true;
                        // One who asked and waits hears that there is nothing to wait for.
                        if (!hello.whole)
                            Send(slot, TogetherMessages.Welcome(new TogetherWelcome { Version = host.Version, BaseTurn = baseTurn, BaseVersion = baseVersion, Again = true, Taken = taken[slot], Bag = new byte[0], Given = given[slot] }));
                        break;
                    }
                    member.Ready = false;
                    member.Syncing = true;
                    member.Have = hello.have;
                    member.Version = host.Version;
                    member.Packing = ValleySave.Zipped(Take().Write(), Aside);
                    break;
                // Only from one who is up to date: taking a later wish first would make the earlier ones look taken.
                case TogetherKind.Wish when member.Ready && TogetherMessages.TryWish(payload, out TogetherWish wish) && wish.Number > taken[slot]:
                    Flush();
                    var built = new HashSet<string>(State.Built);
                    TogetherShared before = host.Agreed;
                    TogetherChanges changes = host.Take(State, wish.Changes, wish.Players, out List<Need> back);
                    Publish(before, changes, slot, wish.Number, wish.Players, back);
                    CardsSince(built);
                    break;
                case TogetherKind.Lost when member.Ready && TogetherMessages.TryLost(payload, out TogetherNow missed):
                    Redo(missed);
                    break;
            }
        }

        private void Publish(TogetherShared before, TogetherChanges changes, int from, int wish, int players, List<Need> back)
        {
            log.Add(new Entry_ { Version = host.Version, From = from, Number = wish, Players = players, TakenBefore = taken[from], Mark = mark, At = age, Before = before, Changes = changes });
            while (log.Count > 0 && age - log[0].At > LogKept) log.RemoveAt(0);
            Taken(from, wish, back);
            dirty = true;
            if (changes.Built.Count > 0) soon = true;
            var now = new TogetherNow { Turn = Turn, Version = host.Version, From = from, Number = wish, Changes = changes, Given = back };
            Remember(now);
            // To all in one go, also when alone: the server remembers the version.
            Send(255, TogetherMessages.Now(now));
        }

        private void Remember(in TogetherNow now)
        {
            past.Add((age, now));
            while (past.Count > 0 && age - past[0].at > LogKept) past.RemoveAt(0);
        }

        /// <summary>The leader: a change its copy never had. Each once: who made it numbered it.</summary>
        private void Redo(in TogetherNow now)
        {
            if (now.From < 0 || now.From > 3 || now.Number <= taken[now.From]) return;
            if (now.From == Slot) number = Math.Max(number, now.Number);
            Flush();
            var built = new HashSet<string>(State.Built);
            TogetherShared before = host.Agreed;
            TogetherChanges changes = host.Take(State, now.Changes, State.Players.Count, out List<Need> back);
            if (now.From == Slot) TogetherRules.GiveBack(State, back);
            Publish(before, changes, now.From, now.Number, State.Players.Count, now.From == Slot ? null : back);
            CardsSince(built);
        }

        /// <summary>A guest back after a lost line: what the leader's copy was begun without.</summary>
        private void Resend(in TogetherWelcome from)
        {
            if (!lost) return;
            lost = false;
            foreach (TogetherNow now in redo) Send(Lead, TogetherMessages.Lost(now));
            foreach ((float _, TogetherNow now) in past)
                if (now.Turn > from.BaseTurn || now.Turn == from.BaseTurn && now.Version > from.BaseVersion)
                    Send(Lead, TogetherMessages.Lost(now));
        }

        private void Taken(int from, int wish, List<Need> back)
        {
            taken[from] = Math.Max(taken[from], wish);
            if (back == null || back.Count == 0) return;
            given[from].Add((wish, back));
            if (given[from].Count > GivenKept) given[from].RemoveAt(0);
        }

        private void CardsSince(HashSet<string> before)
        {
            foreach (string card in new List<string>(State.Built))
                if (!before.Contains(card))
                    CardCame?.Invoke(card);
        }

        private void HostTick(float step)
        {
            int asleep = Asleep ? 1 : 0;
            budget = Math.Min(budget + step * BytesASecond, 2 * TogetherMessages.LargestPiece);
            for (int slot = 0; slot < 4; slot++)
            {
                Member member = members[slot];
                if (member == null) continue;
                if ((member.To.Flags & TogetherFlags.Asleep) != 0) asleep++;
                if (!member.Syncing) continue;
                if (member.Packing != null)
                {
                    if (!member.Packing.IsCompleted) continue;
                    byte[] world = member.Packing.Status == TaskStatus.RanToCompletion ? member.Packing.Result : null;
                    member.Packing = null;
                    if (world == null || world.Length == 0 || world.Length > TogetherMessages.LargestWorld)
                    {
                        member.Syncing = false;
                        Notice?.Invoke("The valley could not be sent to " + member.Friend.Name);
                        continue;
                    }
                    member.World = world;
                    member.Sent = 0;
                    Send(slot, TogetherMessages.Welcome(new TogetherWelcome
                    {
                        Version = member.Version, BaseTurn = baseTurn, BaseVersion = baseVersion, Length = world.Length, Again = member.Have, Taken = taken[slot],
                        Bag = Bags.Of(slot.ToString()), Given = given[slot],
                    }));
                }
                while (member.World != null && member.Sent < member.World.Length && budget >= 1f)
                {
                    int count = Math.Min(TogetherMessages.LargestPiece, member.World.Length - member.Sent);
                    Send(slot, TogetherMessages.Piece(member.World, member.Sent, count));
                    member.Sent += count;
                    budget -= count;
                }
                if (member.World == null || member.Sent < member.World.Length) continue;
                member.Syncing = false;
                member.World = null;
            }
            bool changed = asleep != asleepTold;
            Asleeps(asleepTold = asleep);
            if ((clock += step) < ClockEvery && !changed) return;
            clock = 0f;
            Send(255, TogetherMessages.Clock(new TogetherClock { Day = State.Day, Hour = Hour, Asleep = asleep, Here = HereCount }));
        }

        private void FromLead(TogetherKind kind, byte[] payload)
        {
            switch (kind)
            {
                // A guest who has just said Ready gets everything of the parts.
                case TogetherKind.Welcome when syncing && TogetherMessages.TryWelcome(payload, out TogetherWelcome hail) && hail.Again == (State != null):
                    welcome = hail;
                    if (hail.Length == 0)
                    {
                        // Up to date: only the wishes the leader never saw.
                        syncing = false;
                        baseTurn = hail.BaseTurn;
                        baseVersion = hail.BaseVersion;
                        Apply();
                        Resend(hail);
                        foreach (TogetherWish wish in guest.Pending) Send(Lead, TogetherMessages.Wish(wish));
                        bagSent = null;
                        break;
                    }
                    incoming = new byte[hail.Length];
                    got = 0;
                    break;
                case TogetherKind.Piece when incoming != null && TogetherMessages.TryPiece(payload, out int count) && count <= incoming.Length - got:
                    Array.Copy(payload, 1, incoming, got, count);
                    if ((got += count) < incoming.Length) break;
                    byte[] all = incoming;
                    incoming = null;
                    if (!ValleySave.TryUnpack(all, out ValleySave save) || !(save.State() is AdventureState theirs))
                    {
                        Hello(false);
                        break;
                    }
                    syncing = false;
                    ReadOwn(save);
                    baseTurn = welcome.BaseTurn;
                    baseVersion = welcome.BaseVersion;
                    if (State == null)
                    {
                        version = welcome.Version;
                        Arrive(save, 0);
                    }
                    else
                    {
                        Again(theirs);
                        Apply();
                        Send(255, TogetherMessages.Ready());
                        Resend(welcome);
                        foreach (TogetherWish wish in guest.Pending) Send(Lead, TogetherMessages.Wish(wish));
                    }
                    break;
                case TogetherKind.Now when TogetherMessages.TryNow(payload, out TogetherNow now):
                    if (now.Turn != Turn) break;
                    if (syncing || guest == null)
                    {
                        early.Add(now);
                        break;
                    }
                    Heard(now);
                    break;
                case TogetherKind.Clock when State != null && TogetherMessages.TryClock(payload, out TogetherClock time):
                    if (time.Day > State.Day) WriteCopy(true);
                    State.Day = time.Day;
                    Asleeps(time.Asleep);
                    ClockCame?.Invoke(time);
                    break;
            }
        }

        private void Heard(in TogetherNow now)
        {
            if (now.Version <= version) return;
            if (now.Version != version + 1 && wire.State == WireState.Open)
            {
                // Something was missed.
                Hello(false);
                return;
            }
            if (wire.State == WireState.Open) Flush();
            else guest.Compare(State);
            version = now.Version;
            Remember(now);
            Taken(now.From, now.Number, now.Given);
            int mine = now.From == Slot ? now.Number : 0;
            if (mine > 0) answered = mine;
            var built = new HashSet<string>(State.Built);
            guest.Answer(State, now.Changes, mine, mine > 0 ? now.Given : null);
            CardsSince(built);
        }

        /// <summary>What the leader told while the state was on its way.</summary>
        private void Apply()
        {
            foreach (TogetherNow now in early.ToArray())
                if (guest != null && !syncing)
                    Heard(now);
            early.Clear();
        }

        /// <summary>The shared things anew, then the wishes the leader never saw.</summary>
        private void Again(AdventureState theirs)
        {
            guest.Compare(State);
            var back = new List<Need>();
            foreach (TogetherWish wish in guest.Pending)
                if (wish.Number <= welcome.Taken)
                    foreach ((int number, List<Need> things) in welcome.Given)
                        if (number == wish.Number)
                            back.AddRange(things);
            var built = new HashSet<string>(State.Built);
            version = welcome.Version;
            guest.Again(State, TogetherShared.Of(theirs), welcome.Taken);
            State.Day = theirs.Day;
            TogetherRules.GiveBack(State, back);
            CardsSince(built);
            // The last bag may have been lost with the line.
            bagSent = null;
        }

        private void GuestTick(float step)
        {
            if (syncing && incoming == null && (unanswered += step) >= 2f) Hello(false);
        }

        /// <summary>
        /// One's bag when it changed, at most once a second. The leader's too: its game may die, and who leads then
        /// saves what it was last told.
        /// </summary>
        private void SayBag(float step)
        {
            if ((bagWait += step) < BagEvery || syncing) return;
            bagWait = 0f;
            SendBag();
        }

        /// <summary>To all, so that whoever leads has it.</summary>
        private void SendBag()
        {
            if (State == null) return;
            byte[] bag = TogetherBags.Pack(State.Me.Bag);
            if (Same(bag, bagSent)) return;
            bagSent = bag;
            Bags.Keep(Slot.ToString(), name, bag);
            Send(255, TogetherMessages.BagIs(answered, bag));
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
            if (IsHost && (bagWait += step) >= BagEvery)
            {
                bagWait = 0f;
                SendBag();
            }
            here += step;
            bool moved = Math.Abs(pose.X - poseSent.X) + Math.Abs(pose.Y - poseSent.Y) + Math.Abs(pose.Z - poseSent.Z) > .02f
                || Math.Abs(pose.Yaw - poseSent.Yaw) + Math.Abs(pose.Pitch - poseSent.Pitch) > 1f
                || pose.Flags != poseSent.Flags || pose.Held != poseSent.Held || pose.Deed != poseSent.Deed;
            // The leader's beat: something to all four times a second at least.
            if (here < (moved ? Moving : IsHost ? Beat - .05f : Standing)) return;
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
