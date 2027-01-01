using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Land;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Things that are better with two, all under one key (G) and one touch button: a boat carried over land, a
    /// rope down a cliff, a long log over a stream, and to wave, point or sit by the fire. Alone each still works,
    /// only slower. Who does what is told by each player (<see cref="SharedDeed"/>); what stays (the boat's
    /// place, a tied rope, the bridge) is in the state's numbers, so it is saved and shared like all numbers.
    /// One who drops out simply no longer holds anything, and nothing is ever taken from a bag.
    /// </summary>
    public sealed partial class DeedsPart : Part
    {
        private const float TellEvery = .1f, BoatNear = 3f, RopeEnd = 1.8f;

        private TogetherSession room;
        private readonly SharedDeed[] theirs = new SharedDeed[4];
        private readonly bool[] heard = new bool[4];
        private SharedDeed mine;
        private float tellIn, keepIn, lookIn, waved = -9f, gestureLeft;
        private string words;
        private System.Action act;
        private readonly List<(int slot, Vector3 at, float yaw)> holders = new List<(int, Vector3, float)>(4);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("deeds", 55, () => new DeedsPart());

        private bool Follows => Play.Get<Together>()?.Follows ?? false;
        private Vector3 Feet => Play.Walker.Position;
        private bool InCar => Play.Get<IWheel>()?.Aboard ?? false;
        private bool OnFoot => Play.Walker.Rowing == 0 && !Play.Walker.Indoors && !Play.Walker.Flying && !InCar;

        public override void Begin()
        {
            BeginBoats();
            BeginLog();
            BeginRope();
        }

        public override void End()
        {
            ThingsView.BoatHeight = null;
            Listen(null);
            EndShapes();
            if (climbing && Play.Walker != null) Play.Walker.Rooted = false;
        }

        public override void Tick(float step)
        {
            Listen(Valley.Session);
            if (mine.Doing != SharedDeed.None && mine.Doing < SharedDeed.Wave && !OnFoot) LetGo();
            if (mine.Doing >= SharedDeed.Wave && (gestureLeft -= step) <= 0f) LetGo();
            Boats(step);
            Ropes(step);
            Logs();
            if ((lookIn -= step) <= 0f)
            {
                lookIn = .2f;
                Choose();
            }
            if (act != null && Play.Keys != null && Play.Keys.gKey.wasPressedThisFrame) Press();
            if ((tellIn += step) >= TellEvery && mine.Doing != SharedDeed.None)
            {
                tellIn = 0f;
                Tell();
            }
        }

        public override void Draw()
        {
            // Alone nobody sees a wave: G still does it, but no words stand there for it.
            if (words == null || climbing || room == null && (words == "wave" || words == "point")) return;
            float unit = Mathf.Max(1f, Screen.height / 720f);
            if (StudioScreen.Touching)
            {
                // Right of the words and above the thumb buttons, inside a notch.
                var at = new Rect(Screen.safeArea.xMax - 190f * unit, Screen.height * .29f, 170f * unit, 52f * unit);
                if (Ui.Button(at, words, 17f * unit)) Press();
            }
            else Ui.Label(new Rect(0f, Screen.height - 46f * unit, Screen.width, 24f * unit), "G  " + words, 15f * unit, new Color(1f, 1f, 1f, .75f));
        }

        private void Press()
        {
            act?.Invoke();
            lookIn = 0f;
        }

        /// <summary>The one thing G does here.</summary>
        private void Choose()
        {
            words = null;
            act = null;
            if (climbing || Play.Walker.Rowing > 0 || Play.Walker.Flying || InCar) return;
            if (mine.Doing == SharedDeed.Boat) Offer("put the boat down", LetGo);
            else if (mine.Doing == SharedDeed.Log) Offer(LogWords(), LayOrDrop);
            else if (mine.Doing == SharedDeed.Rope) Offer("let go of the rope", LetGo);
            else if (OfferBoat() || OfferRope() || OfferLog()) { }
            else if (!Play.Walker.Seated && Play.Get<Craft>() is Craft craft && craft.FireWithin(Feet, 3.2f)) Offer("sit by the fire", SitDown);
            else Offer(Time.time - waved < 1.5f ? "point" : "wave", Gesture);
        }

        private void Offer(string what, System.Action run)
        {
            words = what;
            act = run;
        }

        private void SitDown()
        {
            // The legs fold where one stands, facing as one looks: moving the stick gets up again.
            Play.Walker.SitAt(Feet + Vector3.up * .95f, Play.Walker.Yaw, 12f, false);
        }

        /// <summary>A wave; pressed again soon after, a finger pointing where one looks.</summary>
        private void Gesture()
        {
            bool point = Time.time - waved < 1.5f;
            waved = point ? -9f : Time.time;
            Vector3 at = Play.Camera.transform.position + Play.Camera.transform.forward * 12f;
            mine = new SharedDeed { Doing = point ? SharedDeed.Point : SharedDeed.Wave, Thing = mine.Thing + 1, X = at.x, Y = at.y, Z = at.z };
            gestureLeft = point ? 3f : 2.2f;
            if (room == null) Play.Say(point ? "You point" : "You wave", 1.5f);
            Tell();
        }

        private void Hold(byte doing, int thing = 0, Vector3 other = default)
        {
            mine = new SharedDeed { Doing = doing, Thing = thing, X = other.x, Y = other.y, Z = other.z };
            Tell();
        }

        private void LetGo()
        {
            if (mine.Doing == SharedDeed.None) return;
            if (mine.Doing == SharedDeed.Boat) KeepBoat(mine.Thing);
            mine = new SharedDeed { Thing = mine.Thing };
            Tell();
        }

        // ---- friends ----

        private void Listen(TogetherSession session)
        {
            if (session == room) return;
            if (room != null)
            {
                room.Part -= Received;
                room.Stepped -= Stepped;
            }
            room = session;
            System.Array.Clear(heard, 0, 4);
            if (room == null) return;
            room.Part += Received;
            room.Stepped += Stepped;
        }

        // Under a page the part does not tick: what one holds is still told.
        private float untold;

        private void Stepped(float step)
        {
            if ((untold += step) < .5f) return;
            untold = 0f;
            if (mine.Doing != SharedDeed.None) Tell();
        }

        private void Tell()
        {
            if (room == null || room.Phase != TogetherPhase.Playing || room.HereCount < 2) return;
            SharedDeed told = mine;
            told.Slot = room.Slot;
            room.SendPart(room.IsHost ? -1 : 0, told.Write());
        }

        private void Received(int from, byte[] payload)
        {
            if (payload.Length == 0 || payload[0] != SharedKind.Deed || !SharedDeed.Receive(room, from, payload, out SharedDeed said)) return;
            SharedDeed was = theirs[said.Slot];
            bool carried = heard[said.Slot] && was.Doing == SharedDeed.Boat && said.Doing != SharedDeed.Boat;
            theirs[said.Slot] = said;
            heard[said.Slot] = true;
            if (said.Doing >= SharedDeed.Wave && (was.Doing != said.Doing || was.Thing != said.Thing)) Gestured(said);
            // The host keeps where friends left the boat.
            if (carried) KeepBoat(was.Thing);
        }

        /// <summary>That friend, if connected and seen.</summary>
        private Friend Here(int slot)
        {
            if (room == null || !heard[slot]) return null;
            foreach (Friend friend in room.Friends)
                if (friend.Slot == slot)
                    return friend.Here && friend.Seen ? friend : null;
            return null;
        }

        /// <summary>All who hold this now, oneself among them, in the order of their places at the table.</summary>
        private int Holders(byte doing, int thing = 0)
        {
            holders.Clear();
            int own = room?.Slot ?? 0;
            for (int slot = 0; slot < 4; slot++)
            {
                if (room == null ? slot == 0 : slot == own)
                {
                    if (mine.Doing == doing && mine.Thing == thing) holders.Add((slot, Feet, Play.Walker.Yaw));
                    continue;
                }
                Friend friend = Here(slot);
                if (friend != null && theirs[slot].Doing == doing && theirs[slot].Thing == thing)
                    holders.Add((slot, new Vector3(friend.X, friend.Y, friend.Z), friend.Yaw));
            }
            return holders.Count;
        }
    }
}
