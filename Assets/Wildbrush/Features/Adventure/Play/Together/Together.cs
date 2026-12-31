#if !UNITY_WEBGL || UNITY_EDITOR
#define SOCKETS
#endif
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Playing together (docs/adventure-together.md): joins a <see cref="TogetherSession"/> to the game. Without a
    /// room it does nothing and writes nothing.
    ///
    /// For a page: <see cref="Host"/> (in a running adventure), <see cref="Join"/> (from anywhere),
    /// <see cref="Leave"/>; then <see cref="Session"/> says the code, the phase and why it ended, and
    /// <see cref="Friends"/> where the others are.
    /// </summary>
    public sealed class Together : Part
    {
        private const string KeyPref = "together.key";
        private static readonly Friend[] none = new Friend[0];
        /// <summary>What of a friend's doings may be heard here. A built card comes with the shared things.</summary>
        private static readonly HashSet<string> heard = new HashSet<string>(StringComparer.Ordinal)
        {
            "lit", "stoked", "found", "met", "caught", "harvested", "goal",
        };

        private readonly TogetherBags bags = new TogetherBags();
        private TogetherSession bound;
        private float wait;
        private bool slept;

        public static TogetherSession Session { get; private set; }
        public static IReadOnlyList<Friend> Friends => Session?.Friends ?? none;

        // ---- what the page keeps ----

        private const string NamePref = "together.name", CodePref = "together.code", ServerPref = "together.server";
        private static string server;
        private static TogetherPageWire line;

        public static string PlayerName
        {
            get => PlayerPrefs.GetString(NamePref, "");
            set => Keep(NamePref, TogetherPageRules.Name(value));
        }

        /// <summary>The code joined last.</summary>
        public static string LastCode
        {
            get => PlayerPrefs.GetString(CodePref, "");
            set => Keep(CodePref, TogetherPageRules.Code(value));
        }

        /// <summary>The play server: <c>-server</c> for this run, else the one set on the page, else this machine.</summary>
        public static string Server
        {
            get => server ??= TogetherPageRules.Argument(Environment.GetCommandLineArgs()) ?? PlayerPrefs.GetString(ServerPref, TogetherPageRules.Home);
            set
            {
                if (!TogetherPageRules.Address(value) || value.Trim() == Server) return;
                server = value.Trim();
                Keep(ServerPref, server);
            }
        }

        private static void Keep(string pref, string value)
        {
            PlayerPrefs.SetString(pref, value);
            PlayerPrefs.Save();
        }

        /// <summary>The line to the server could not be had and is tried again.</summary>
        public static bool Offline => Session != null && line != null && line.Offline;
        /// <summary>How much of the friend's valley has come, 0 to 1.</summary>
        public static float Share => line?.Share ?? 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Parts.Add("together", 15, () => new Together());

        /// <summary>A guest in a room: the host's clock counts.</summary>
        public bool Follows => bound != null && !bound.IsHost && bound.Phase == TogetherPhase.Playing;

        /// <summary>False while in a room somebody is still up: who lies in bed waits.</summary>
        public bool MaySleep() => bound == null || bound.Phase != TogetherPhase.Playing || bound.HereCount < 2 || bound.AllAsleep;

#if SOCKETS
        /// <summary>This build can play together (a browser cannot yet).</summary>
        public static bool Possible => true;
        /// <summary>The friend's valley is about to be begun: whoever holds the screen steps aside.</summary>
        internal static Action Arriving;
        private static bool visiting;
        private static StudioScreen joinStudio;
        private static Kit joinKit;
        private static TogetherSession loading;
        private static GameObject pump;
        private static int packed;

        /// <summary>Open a room round the adventure now being played. False when there is none.</summary>
        public static bool Host(string address, string name)
        {
            AdventurePlay play = AdventurePlay.Current;
            Together part = play?.Get<Together>();
            if (part == null) return false;
            Leave();
            Session = TogetherSession.Start(line = new TogetherPageWire(new SocketWire()), address, Named(name), Key(), play.State, part.bags, part.Pack);
            Session.Hour = play.Hour;
            part.Bind(Session);
            Pumping();
            return true;
        }

        /// <summary>Into somebody's room. The valley comes and is begun by itself.</summary>
        public static void Join(StudioScreen studio, Kit kit, string address, string code, string name)
        {
            Leave();
            joinStudio = studio;
            joinKit = kit;
            Session = TogetherSession.Join(line = new TogetherPageWire(new SocketWire()), address, code, Named(name), Key());
            Pumping();
        }

        /// <summary>Leave the room. The host closes it; a guest's place is free at once.</summary>
        public static void Leave()
        {
            visiting = false;
            Session?.Leave();
            Session = null;
        }

        private static string Named(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length > 16) name = name.Substring(0, 16).Trim();
            return name.Length > 0 ? name : "Somebody";
        }

        /// <summary>Who comes back: made once and kept.</summary>
        private static string Key()
        {
            string key = PlayerPrefs.GetString(KeyPref, "");
            if (key.Length == 32) return key;
            key = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(KeyPref, key);
            PlayerPrefs.Save();
            return key;
        }

        private static void Pumping()
        {
            if (pump != null) return;
            pump = new GameObject("Together");
            UnityEngine.Object.DontDestroyOnLoad(pump);
            pump.AddComponent<TogetherPump>();
        }

        internal static void Pump(float step)
        {
            TogetherSession session = Session;
            if (session == null) return;
            session.Update(step);
            if (!session.IsHost && session.World != null && loading == null) Load(session);
            // The room is over while we are in the friend's valley: back to the start page, with a word why.
            else if (visiting && session == Session && session.Phase == TogetherPhase.Over)
                TogetherPage.ToStart(joinStudio, TogetherPageRules.Why(session.Why));
        }

        /// <summary>A guest's valley goes into a file of its own, never over an adventure that is one's own.</summary>
        private static void Load(TogetherSession session)
        {
            loading = session;
            try
            {
                string path = Path.Combine(Application.temporaryCachePath, "together-guest.wild");
                File.WriteAllBytes(path, session.World);
                Arriving?.Invoke();
                Arriving = null;
                AdventurePlay.Continue(joinStudio, joinKit, path);
                // Nobody took it (the part is left out): do not load it again in every frame.
                if (session.World != null) TogetherPage.ToStart(joinStudio, "The valley could not be opened.");
                else visiting = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("could not go into the friend's valley: " + e.Message);
                TogetherPage.ToStart(joinStudio, "The valley could not be opened.");
            }
            finally { loading = null; }
        }

        /// <summary>The valley as it is now, packed beside the game. The bags and keys of others stay here.</summary>
        private Task<byte[]> Pack()
        {
            ((IAdventure)Play).Keep();
            WorldData now = Play.World.Beside();
            now.Blocks.Remove("part." + Name);
            Departure here = Play.Walker.Leaving;
            here.Boat = 0;
            here.Flying = false;
            now.Left = here;
            string path = Path.Combine(Application.temporaryCachePath, "together-send-" + ++packed + ".wild");
            return Task.Run(() =>
            {
                WorldStore.Save(now, path);
                byte[] bytes = File.ReadAllBytes(path);
                File.Delete(path);
                return bytes;
            });
        }
#else
        public static bool Possible => false;
        internal static Action Arriving;
        public static bool Host(string address, string name) => false;
        public static void Join(StudioScreen studio, Kit kit, string address, string code, string name) { }
        public static void Leave() { }
#endif

        private void Bind(TogetherSession session)
        {
            bound = session;
            session.Told += Heard;
            session.CardCame += Built;
            session.ClockCame += Clock;
            session.Notice += Notice;
        }

        public override void Begin()
        {
#if SOCKETS
            if (loading == null) return;
            Bind(loading);
            loading.Bind(Play.State);
#endif
        }

        private void Heard(TogetherTold told)
        {
            if (heard.Contains(told.What)) Play.TellAfar(told.What, told.Which, told.Amount, new Vector3(told.X, told.Y, told.Z));
        }

        private void Built(string card) => Play.TellAfar("built", card, 1f, Play.Get<ICabin>()?.At ?? Play.Walker.Position);

        private void Notice(string words) => Play.Say(words);

        private void Clock(TogetherClock time)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(Play.World.Hour * 15f, time.Hour * 15f)) > .75f) Play.World.Hour = time.Hour;
        }

        public override void Heard(in Happening what)
        {
            if (bound == null || Play.HearingAfar || !heard.Contains(what.What)) return;
            bound.Tell(new TogetherTold { What = what.What, Which = what.Which, Amount = what.Amount, X = what.At.x, Y = what.At.y, Z = what.At.z });
        }

        public override void Tick(float step)
        {
            if (bound == null) return;
            if (bound.Phase == TogetherPhase.Over)
            {
                if (bound.Why.Length > 0) Play.Say(bound.Why == "host left" ? "The host has left" : "Playing together has ended", 4f);
                bound = null;
                return;
            }
            if (bound.Phase != TogetherPhase.Playing) return;
            Explorer walker = Play.Walker;
            bool abed = walker.Abed;
            if (!abed) slept = false;
            else if (Play.Studio.Asleep) slept = true;
            bound.Asleep = abed && !slept;
            bound.Hour = Play.Hour;
            IHands hands = Play.Get<IHands>();
            TogetherFlags flags = TogetherFlags.None;
            if (Play.Me.Held == "lantern") flags |= TogetherFlags.Lantern;
            if (walker.Seated && !abed) flags |= TogetherFlags.Sitting;
            if (bound.Asleep) flags |= TogetherFlags.Asleep;
            if (walker.Rowing > 0) flags |= TogetherFlags.Boat;
            if ((Play.Get<ICabin>()?.Inside ?? false) || (Play.Get<ICaves>()?.Inside ?? false)) flags |= TogetherFlags.Inside;
            Vector3 at = walker.Position;
            bound.Pose(new TogetherPose
            {
                X = at.x, Y = at.y, Z = at.z, Yaw = walker.Yaw, Pitch = walker.Pitch, Held = Play.Me.Held ?? "",
                Deed = hands?.Doing ?? "", Flags = flags,
            });
            bool night = bound.TakeNight();
            if (!bound.Asleep || bound.HereCount < 2) return;
            if (night || bound.AllAsleep)
            {
                slept = true;
                Play.Studio.GoToSleep();
                return;
            }
            if ((wait -= step) > 0f) return;
            wait = 3f;
            foreach (Friend friend in bound.Friends)
                if (friend.Here && (friend.Flags & TogetherFlags.Asleep) == 0)
                {
                    Play.Say("Waiting for " + friend.Name, 2.8f);
                    break;
                }
        }

        /// <summary>The adventure block as it is saved: who is only visiting is no player of the save.</summary>
        internal byte[] Saved()
        {
            List<Player> players = Play.State.Players;
            if (bound == null || players.Count < 2) return Play.State.Write();
            List<Player> visiting = players.GetRange(1, players.Count - 1);
            players.RemoveRange(1, visiting.Count);
            byte[] block = Play.State.Write();
            players.AddRange(visiting);
            return block;
        }

        public override void Write(BinaryWriter to)
        {
            if (bags.Count > 0) bags.Write(to);
        }

        public override void Read(BinaryReader from) => bags.Read(from);

        public override void End()
        {
            if (bound == null) return;
            if (bound == Session) Leave();
            bound = null;
        }
    }

    /// <summary>Keeps the wire going, also while no adventure has begun yet.</summary>
    internal sealed class TogetherPump : MonoBehaviour
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        private void Update() => Together.Pump(Mathf.Min(Time.unscaledDeltaTime, .25f));
#endif
        private void OnApplicationQuit() => Together.Leave();
    }
}
