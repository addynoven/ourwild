using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Playing together (docs/adventure-valley.md): the part that joins a <see cref="TogetherSession"/> to the game.
    /// Alone it does nothing and writes nothing. Getting into a valley is <see cref="Valley"/>'s.
    /// </summary>
    public sealed class Together : Part
    {
        private static readonly Friend[] none = new Friend[0];
        /// <summary>What of a friend's doings may be heard here. A built card comes with the shared things.</summary>
        private static readonly HashSet<string> heard = new HashSet<string>(StringComparer.Ordinal)
        {
            "lit", "stoked", "found", "met", "caught", "harvested", "goal",
        };

        private TogetherSession bound;
        private float wait;
        private bool slept;

        public static IReadOnlyList<Friend> Friends => Valley.Session?.Friends ?? none;

        // ---- what the pages keep ----

        private const string NamePref = "together.name", CodePref = "together.code", ServerPref = "together.server";
        private static string server;

        public static string PlayerName
        {
            get => PlayerPrefs.GetString(NamePref, "");
            set => Keeps(NamePref, TogetherPageRules.Name(value));
        }

        /// <summary>The server: <c>-server</c> for this run, else the one set on the page, else this machine.</summary>
        public static string Server
        {
            get => server ??= TogetherPageRules.Argument(Environment.GetCommandLineArgs()) ?? PlayerPrefs.GetString(ServerPref, TogetherPageRules.Home);
            set
            {
                if (!TogetherPageRules.Address(value) || value.Trim() == Server) return;
                server = value.Trim();
                Keeps(ServerPref, server);
            }
        }

        private static void Keeps(string pref, string value)
        {
            PlayerPrefs.SetString(pref, value);
            PlayerPrefs.Save();
        }

        // ---- the room's names, until TogetherPage.cs is gone ----

        public static string LastCode
        {
            get => PlayerPrefs.GetString(CodePref, "");
            set => Keeps(CodePref, TogetherPageRules.Code(value));
        }

        public static TogetherSession Session => Valley.Session;
        public static bool Offline => Valley.Session?.Offline ?? false;
        public static float Share => Valley.Part;

        public static bool Host(string address, string name)
        {
            if (AdventurePlay.Current == null) return false;
            Server = address;
            Valley.Share(name, "");
            return true;
        }

        public static void Join(StudioScreen studio, Kit kit, string address, string code, string name)
        {
            Server = address;
            Valley.Enter(studio, kit, code, name);
        }

        public static void Leave() => Valley.Leave();

        // ---- the part ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Parts.Add("together", 15, () => new Together());

        /// <summary>A guest in a valley: the leader's clock counts.</summary>
        public bool Follows => bound != null && !bound.IsHost && bound.Phase == TogetherPhase.Playing;

        /// <summary>False while in a valley somebody is still up: who lies in bed waits.</summary>
        public bool MaySleep() => bound == null || bound.Phase != TogetherPhase.Playing || bound.HereCount < 2 || bound.AllAsleep;

        /// <summary>This build can play together.</summary>
        public static bool Possible => true;
        /// <summary>A valley is about to be begun: whoever holds the screen steps aside.</summary>
        internal static Action Arriving;

        internal void Bind(TogetherSession session)
        {
            bound = session;
            session.Snapshot = Snapshot;
            session.Told += Heard;
            session.CardCame += Built;
            session.ClockCame += Clock;
            session.Notice += Notice;
            session.Moved += Moved;
            SharedParts.Join(session, Play);
        }

        public override void Begin()
        {
            TogetherSession loading = Valley.Loading;
            if (loading == null) return;
            Bind(loading);
            loading.Bind(Play.State);
        }

        /// <summary>The changing part of the valley as it is now.</summary>
        private ValleySave Snapshot()
        {
            ((IAdventure)Play).Keep();
            var save = new ValleySave { Hour = Play.Hour, Map = ValleyMap.Write(Play.World) };
            foreach (KeyValuePair<string, byte[]> block in Play.World.Blocks) save.Blocks[block.Key] = block.Value;
            return save;
        }

        private void Moved() => wait = 0f;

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
            if (bound == null || Play.HearingAfar) return;
            if (what.What == "built" || what.What == "slept") bound.SaveSoon();
            if (!heard.Contains(what.What)) return;
            bound.Tell(new TogetherTold { What = what.What, Which = what.Which, Amount = what.Amount, X = what.At.x, Y = what.At.y, Z = what.At.z });
        }

        public override void Tick(float step)
        {
            if (bound == null) return;
            if (bound.Phase == TogetherPhase.Over)
            {
                if (bound.Why.Length > 0) Play.Say("Playing together has ended", 4f);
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

        /// <summary>
        /// Bags of friends which an adventure kept from the rooms of the last release: left as they are. In a valley
        /// the session writes this block itself.
        /// </summary>
        private byte[] kept;

        public override void Write(BinaryWriter to)
        {
            if (kept != null) to.Write(kept);
        }

        public override void Read(BinaryReader from) => kept = from.ReadBytes((int)(from.BaseStream.Length - from.BaseStream.Position));

        public override void End()
        {
            if (bound == null) return;
            if (bound == Valley.Session) Valley.Leave();
            bound.Snapshot = null;
            bound = null;
        }
    }

    /// <summary>Keeps the wire going, also while no adventure has begun yet.</summary>
    internal sealed class TogetherPump : MonoBehaviour
    {
        private void Update() => Valley.Pump(Mathf.Min(Time.unscaledDeltaTime, .25f));
        private void OnApplicationQuit() => Valley.Quit();
    }
}
