using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What the hands may ask of the line, to bend the rod after it: Play.Get&lt;ILine&gt;().</summary>
    public interface ILine
    {
        /// <summary>The float is off the rod: in the air, on the water, or a fish has it.</summary>
        bool Out { get; }
        /// <summary>0 a straight rod to 1 bent as far as it goes.</summary>
        float Bend { get; }
        /// <summary>The point the line pulls towards.</summary>
        Vector3 Towards { get; }
        /// <summary>The reel is being turned.</summary>
        bool Reeling { get; }
        /// <summary>A fish hangs at the rod: F lets it go and is not the lantern's key.</summary>
        bool Holds { get; }
        /// <summary>In a boat: what the rod's button under fingers says, or null while it has nothing to do.</summary>
        string BoatDeed { get; }
    }

    /// <summary>
    /// Fishing: draw back, cast, wait, and now and then a fish. The rules are in <see cref="Fishes"/> and
    /// <see cref="Fight"/>; here they meet the walker, the water and the hands. How it looks and sounds is in
    /// Fishing.Show.cs.
    /// </summary>
    public sealed partial class Fishing : Part, ILine
    {
        private enum Now { Idle, Drawing, Casting, Flying, Waiting, Bite, Fighting, Landing, Caught, Leaving, Returning }

        private const string Rod = "rod";
        private const float DrawTime = 1.1f, ShortestCast = 4.5f, LongestCast = 17f, FarthestFloat = 26f;
        private const float BiteTime = 1.9f, LandTime = 1.15f, LeaveTime = .75f, ReturnTime = .95f, JumpTime = 1.05f;
        private const float Gravity = 9.8f, TwitchStep = .9f;
        private const int MostTwitches = 5;
        private const byte Version = 1, WithHoles = 2;

        private Waters waters;
        private Now now;
        /// <summary>Seconds in this state.</summary>
        private float since;
        private string bait, unpacked;
        private bool iceAhead, asked, rod, ahead, crowded, beside, goodSpot;
        private float lookAt, power, walkingOff;
        private Vector3 stoodAt;
        private int rowing;

        private Vector3 floatAt, target, from, speed;
        private float level, flight;

        private FishKind kind;
        private double kg;
        private float wait, nibble1, nibble2;
        private int twitches;
        private Fight fight;
        private float hookedYaw, nextSplash, nextTick, jump = -1f;
        private bool reeling, keeping;
        private Vector3 fishAt;
        private Quaternion fishTurn;

        private Action launch, use;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("fishing", 50, () => new Fishing());

        public bool Out => now >= Now.Flying && now != Now.Caught && now != Now.Leaving;
        public float Bend => bend;
        public Vector3 Towards => floatAt;
        public bool Reeling => reeling || now == Now.Returning;
        public bool Holds => now == Now.Landing || now == Now.Caught;
        public string BoatDeed =>
            Walker.Rowing == 0 || !rod || now == Now.Leaving || now == Now.Returning ? null
            : now == Now.Idle ? ahead ? "Cast" : null
            : now == Now.Drawing ? "Cast" : now == Now.Caught ? "Keep" : "Draw in";

        private Explorer Walker => Play.Walker;
        private static Vector3 Flat(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        public override void Begin()
        {
            launch = Launch;
            use = () => asked = true;
            waters = new Waters(Play);
            BeginShow();
            if (unpacked != null)
            {
                if (Play.Me.Bag.Add(unpacked) == 0) Play.State.Store.Add(unpacked);
                Play.State.Note(unpacked);
            }
            unpacked = null;
        }

        public override void Tick(float step)
        {
            if (room != null && room.Phase == TogetherPhase.Over) EndShared();
            IHands hands = Play.Get<IHands>();
            rod = (hands != null ? hands.Held : Play.Me.Held) == Rod;
            bool pressed = asked, held = false, cancel = false;
            asked = false;
            if (Play.Mouse != null)
            {
                pressed |= Play.Mouse.leftButton.wasPressedThisFrame;
                held |= Play.Mouse.leftButton.isPressed;
                cancel |= Play.Mouse.rightButton.wasPressedThisFrame;
            }
            // Under fingers the rod's button in a boat does what the left button does.
            if (StudioScreen.Touching && Walker.Rowing > 0 && Play.Keys != null)
            {
                pressed |= Play.Keys[AdventureThumbs.BoatKey].wasPressedThisFrame;
                held |= Play.Keys[AdventureThumbs.BoatKey].isPressed;
            }
            if (Play.Keys != null)
            {
                // In a boat E means getting out.
                bool byKey = Walker.Rowing == 0;
                if (now != Now.Idle) pressed |= byKey && Play.Keys.eKey.wasPressedThisFrame;
                held |= byKey && Play.Keys.eKey.isPressed;
                cancel |= Play.Keys.escapeKey.wasPressedThisFrame;
            }

            since += step;
            TickHoles(step);
            if ((lookAt -= step) <= 0f) LookAbout();
            if (now != Now.Idle)
            {
                if (!rod || rowing != Walker.Rowing || rowing == 0 && (Walker.Position - stoodAt).sqrMagnitude > 9f) Tidy();
                else Walker.Rooted = true;
            }

            reeling = false;
            switch (now)
            {
                case Now.Idle: Idle(pressed, hands); break;
                case Now.Drawing: Drawing(step, held, cancel, hands); break;
                case Now.Casting:
                    // The hands were called to something else, or have no such deed.
                    if (since > 2.2f) Launch();
                    break;
                case Now.Flying: Flying(); break;
                case Now.Waiting: Waiting(step, pressed, cancel); break;
                case Now.Bite: Bite(pressed, cancel); break;
                case Now.Fighting: Fighting(step, held, cancel, hands); break;
                case Now.Landing: if (since >= LandTime) Catch(); break;
                case Now.Caught: Holding(pressed); break;
                case Now.Leaving: if (since >= LeaveTime) Become(Now.Idle); break;
                case Now.Returning: if (since >= ReturnTime) Become(Now.Idle); break;
            }
            TickShow(step, hands);
        }

        private void Become(Now next)
        {
            now = next;
            since = 0f;
            if (next == Now.Idle)
            {
                Walker.Rooted = false;
                fight = null;
            }
        }

        /// <summary>Five times a second: is there water to cast into, and is something else near that E would do?</summary>
        private void LookAbout()
        {
            lookAt = .2f;
            crowded = now != Now.Idle && (Walker.Rowing == 0 && (Walker.BoatNear() > 0 || Walker.BuildingHint != null));
            if (now != Now.Idle) return;
            beside = Beside();
            ahead = iceAhead = false;
            if (!rod || Walker.Indoors && !waters.InCave) return;
            Vector3 way = Flat(Walker.Yaw);
            for (float s = 2.5f; s <= 14f && !ahead; s += 1.5f)
            {
                Vector3 there = Walker.Position + way * s;
                if (!waters.At(there.x, there.z, out float height) || Mathf.Abs(Walker.Position.y - height) >= 7f) continue;
                if (Iced(there)) iceAhead = true;
                else ahead = true;
            }
            goodSpot = ahead && AtStation();
        }

        /// <summary>At a boat or a bench, and looking at it: then E is its key, and the left button casts.</summary>
        private bool Beside()
        {
            if (Walker.Rowing > 0 || Walker.BuildingHint == null && Walker.BoatNear() == 0) return false;
            Vector3 to = Walker.Offered() - Walker.Position;
            to.y = 0f;
            return Vector3.Dot(Flat(Walker.Yaw), to.normalized) > .5f;
        }

        private bool AtStation()
        {
            IReadOnlyList<StationAt> stations = Play.Get<ICabin>()?.Stations;
            if (stations == null) return false;
            for (int i = 0; i < stations.Count; i++)
            {
                Vector3 to = stations[i].At - Walker.Position;
                if (stations[i].Kind == "fish" && to.x * to.x + to.z * to.z < 2.2f * 2.2f && Mathf.Abs(to.y) < 1.5f) return true;
            }
            return false;
        }

        // ---- the cast ----

        private void Idle(bool pressed, IHands hands)
        {
            if (!rod) return;
            if (bait != null && !Baits.Ready(Play.State, bait)) SetBait(null);
            if (ahead && Play.Keys != null && Play.Keys.bKey.wasPressedThisFrame)
            {
                string next = Baits.Next(Play.State, bait);
                if (next == null && bait == null) Play.Say("Berries or mushrooms would do as bait");
                else Click(1.1f);
                SetBait(next);
            }
            if (pressed && !(hands?.Busy ?? false) && HoleNear(out IceHole hole))
            {
                LetDown(hole);
                return;
            }
            if (!pressed || !ahead || (hands?.Busy ?? false)) return;
            atHole = false;
            stoodAt = Walker.Position;
            rowing = Walker.Rowing;
            power = 0f;
            Become(Now.Drawing);
            Walker.Rooted = true;
        }

        private void Drawing(float step, bool held, bool cancel, IHands hands)
        {
            if (cancel)
            {
                Become(Now.Idle);
                return;
            }
            power = Mathf.Min(1f, power + step / DrawTime);
            Vector3 way = Flat(Walker.Yaw);
            // Slow at the end, so that a long cast is a choice.
            float wanted = Mathf.Lerp(ShortestCast, LongestCast, 1f - (1f - power) * (1f - power));
            bool wet = waters.Along(Walker.Position, way, wanted, 2.2f, 20f, out target);
            if (wet) Aim(target);
            if (wet && Iced(target)) wet = false;
            if (held || since < .22f) return;
            if (!wet)
            {
                Play.Say("No water that way");
                Become(Now.Idle);
                return;
            }
            level = target.y;
            Become(Now.Casting);
            if (hands == null || !hands.Do("castrod", target, launch, launch)) Launch();
        }

        /// <summary>The rod is at its foremost: the float leaves it.</summary>
        private void Launch()
        {
            if (now != Now.Casting) return;
            from = floatAt;
            Vector3 to = target - from;
            flight = .6f + new Vector2(to.x, to.z).magnitude * .05f;
            speed = to / flight + Vector3.up * (.5f * Gravity * flight);
            Become(Now.Flying);
            Swish();
        }

        private void Flying()
        {
            float t = Mathf.Min(since, flight);
            floatAt = from + speed * t + Vector3.down * (.5f * Gravity * t * t);
            if (since < flight) return;
            floatAt = target;
            Splash(target, .75f);
            Plop(0, .3f, target);
            Word("plip", target);
            Await(true);
        }

        /// <summary>A fish sets out for the bait. Which one, how heavy and how long is thrown here.</summary>
        private void Await(bool first)
        {
            var cast = new Cast
            {
                Hour = Play.Hour, Season = Play.World.Season, Rain = Mathf.Clamp01(Shader.GetGlobalFloat(RainId)), Bait = bait, GoodSpot = goodSpot,
                LetGo = Play.State.Number(FishRecords.LetGo), Calm = Play.Kind("bite")
            };
            waters.Read(target, ref cast);
            kind = Fishes.Pick(cast, Play.Random);
            kg = Fishes.Weigh(kind, cast, Play.Random);
            wait = (float)Fishes.Wait(cast, Play.Random) * (first ? 1f : .7f);
            // Now and then a nibble that is only a nibble.
            nibble1 = Play.Random.NextDouble() < .6 ? wait * (.35f + .2f * (float)Play.Random.NextDouble()) : float.PositiveInfinity;
            nibble2 = Play.Random.NextDouble() < .45 ? wait * (.7f + .15f * (float)Play.Random.NextDouble()) : float.PositiveInfinity;
            shown.Ready(kind, kg);
            if (first)
            {
                twitches = 0;
                below.Gather(target, Mathf.Max(.12f, shown.Length));
            }
            else below.Startle();
            Become(Now.Waiting);
        }

        // ---- the wait ----

        private void Waiting(float step, bool pressed, bool cancel)
        {
            below.Interest = Mathf.InverseLerp(wait - 6f, wait - .4f, since);
            // Whoever walks on takes the line in: nobody has to look for a key to be free.
            walkingOff = rowing == 0 && WantsToWalk() ? walkingOff + step : 0f;
            if (cancel || walkingOff > .4f || Beyond())
            {
                ReelIn();
                return;
            }
            if (since >= nibble1 || since >= nibble2)
            {
                if (since >= nibble1) nibble1 = float.PositiveInfinity;
                else nibble2 = float.PositiveInfinity;
                dip = Mathf.Max(dip, .05f);
                Splash(floatAt, .28f);
                Plop(1, .12f, floatAt);
                Word("tk", floatAt);
            }
            if (pressed) Twitch();
            if (now != Now.Waiting || since < wait) return;
            Splash(floatAt, .8f);
            Plop(2, .4f, floatAt);
            Word("glup", floatAt);
            Sounds.Cue("fish_on", floatAt);
            Become(Now.Bite);
        }

        private bool WantsToWalk()
        {
            Keyboard keys = Play.Keys;
            return keys != null && (keys.wKey.isPressed || keys.aKey.isPressed || keys.sKey.isPressed || keys.dKey.isPressed
                || keys.upArrowKey.isPressed || keys.downArrowKey.isPressed || keys.leftArrowKey.isPressed || keys.rightArrowKey.isPressed);
        }

        private bool Beyond()
        {
            Vector3 off = target - Walker.Position;
            return off.x * off.x + off.z * off.z > FarthestFloat * FarthestFloat;
        }

        /// <summary>A little of the line comes in: fish are curious. Near enough, all of it does.</summary>
        private void Twitch()
        {
            Vector3 home = Walker.Position - target;
            home.y = 0f;
            // In a hole the bait is only lifted and let fall.
            Vector3 next = atHole ? target : target + home.normalized * TwitchStep;
            if (!atHole && home.magnitude < 3f || !waters.At(next.x, next.z, out _))
            {
                ReelIn();
                return;
            }
            target = new Vector3(next.x, level, next.z);
            Splash(floatAt, .35f);
            Click(1f);
            if (++twitches <= MostTwitches) wait = Mathf.Min(wait, Mathf.Max(since + 1.2f, wait - 1.1f));
        }

        private void Bite(bool pressed, bool cancel)
        {
            if (cancel) ReelIn();
            else if (pressed) Hook();
            else if (since >= BiteTime)
            {
                Play.Say(FishRecords.Missed(Play.Random));
                Await(false);
            }
        }

        // ---- the fight ----

        private void Hook()
        {
            Vector3 to = floatAt - Walker.Position;
            to.y = 0f;
            float far = to.magnitude;
            hookedYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float near = Mathf.Clamp(waters.Edge(Walker.Position, to / Mathf.Max(.01f, far), far) + .3f, 1.6f, Mathf.Max(1.6f, far - 1.5f));
            // Down under the ice the line has its length whatever the hole's distance.
            if (atHole)
            {
                far = 7f;
                near = 1.6f;
            }
            fight = new Fight(kind, kg, far, near, Play.Random);
            fishAt = floatAt + Vector3.down * .25f;
            nextSplash = nextTick = 0f;
            if (Baits.Eaten(bait))
            {
                Play.Me.Bag.Take(bait);
                if (!Baits.Ready(Play.State, bait)) SetBait(null);
            }
            Splash(floatAt, 1f);
            Splashing(.3f, floatAt);
            Word("there", floatAt);
            Become(Now.Fighting);
        }

        private void Fighting(float step, bool held, bool cancel, IHands hands)
        {
            if (cancel)
            {
                Play.Say("You give it all the line, and it goes.");
                shown.Show(false);
                ReelIn();
                return;
            }
            reeling = held;
            Vector3 to = fishAt - Walker.Position;
            // Turned away from the fish, the rod lies against it.
            float lean = Mathf.Clamp(Mathf.DeltaAngle(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Walker.Yaw) / 22f, -1f, 1f);
            fight.Step(step, held, lean);
            Swim(step);

            if (fight.RunBegan)
            {
                Splash(fishAt, .5f + .5f * fight.Strength);
                Splashing(.1f + .25f * fight.Strength, fishAt);
                if (fight.Strength > .3f) Word("whirr", fishAt);
            }
            if (fight.Jumped && !atHole) jump = 0f;
            if ((nextSplash -= step) <= 0f)
            {
                nextSplash = fight.Running ? .3f : .7f;
                Splash(fishAt, (fight.Running ? .35f : .2f) + .4f * fight.Strength);
            }
            if ((nextTick -= step) <= 0f)
            {
                bool runsOut = fight.Running && !held;
                nextTick = runsOut ? .065f : .14f;
                if (held || runsOut && fight.Strength > .2f) Click(runsOut ? .8f : 1f + .5f * fight.Tension);
            }
            Strain();
            // The hands turn the reel, unless a stray E could then row away or sit down.
            if (held && !crowded && hands != null && !hands.Busy) hands.Do("reelrod", fishAt);

            if (fight.End == FightEnd.Lost)
            {
                Play.Say(FishRecords.Lost(Play.Random), 3.2f);
                Sounds.Cue("line_gone", fishAt);
                Splash(fishAt, 1f);
                Splashing(.35f, fishAt);
                below.Startle();
                shown.Show(false);
                ReelIn();
            }
            else if (fight.End == FightEnd.Landed && jump < 0f)
            {
                from = fishAt;
                below.Take();
                Splash(fishAt, 1f);
                Splashing(.35f, fishAt);
                Become(Now.Landing);
            }
        }

        /// <summary>Where the fish is now: as the fight says, but never on dry land.</summary>
        private void Swim(float step)
        {
            if (atHole)
            {
                // Under the hole, deeper the more line it has.
                var under = target + Flat(hookedYaw + fight.Angle * 3f) * .25f;
                under.y = level - .2f - fight.Distance * .12f;
                fishAt = Vector3.Lerp(fishAt, under, 1f - Mathf.Exp(-5f * step));
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = Walker.Position + Flat(hookedYaw + fight.Angle * (1f - i / 3f)) * fight.Distance;
                if (!waters.At(at.x, at.z, out _)) continue;
                at.y = level - .16f - .22f * (1f - fight.Stamina * .5f);
                fishAt = Vector3.Lerp(fishAt, at, 1f - Mathf.Exp(-5f * step));
                break;
            }
        }

        // ---- the catch ----

        private void Catch()
        {
            string record = FishRecords.Note(Play.State, kind, kg);
            Play.Tell("caught", kind.Id, (float)kg, target);
            TellCatch();
            Praise(record);
            Become(Now.Caught);
        }

        private void Holding(bool pressed)
        {
            if (since < .45f) return;
            if (Play.Keys != null && Play.Keys.fKey.wasPressedThisFrame) LetGo();
            else if (pressed) Keep();
        }

        private void Keep()
        {
            int got = Play.Gather(kind.Id, 1, Walker.Position);
            // Nothing fits: Gain has said so, and the fish stays in the hand.
            if (got == 0) return;
            if (got > 1) Play.Say("A second one had followed it");
            Leave(true);
        }

        private void LetGo()
        {
            Play.State.Note(kind.Id);
            Play.State.Numbers[FishRecords.LetGo] = Play.State.Number(FishRecords.LetGo) + 1;
            Play.Say(FishRecords.Thanks(Play.Random), 3.2f);
            Leave(false);
        }

        private void Leave(bool keep)
        {
            keeping = keep;
            from = shown.Position;
            fishTurn = shown.Rotation;
            // Back in where one looks, or else where it came from.
            if (!keep && !atHole) target = waters.Along(Walker.Position, Flat(Walker.Yaw), 2.6f, 1f, 9f, out Vector3 near) ? near : new Vector3(fishAt.x, level, fishAt.z);
            Become(Now.Leaving);
        }

        private void ReelIn()
        {
            from = floatAt;
            jump = -1f;
            Click(.9f);
            Become(Now.Returning);
        }

        /// <summary>Another tool, a boat, a bear: whatever was going on ends here, and a caught fish is not lost by it.</summary>
        private void Tidy()
        {
            if (now == Now.Landing) Catch();
            if (now == Now.Caught && Play.Gather(kind.Id, 1, Walker.Position) == 0) Play.Get<IPlants>()?.Drop(kind.Id, 1, Walker.Position);
            shown.Show(false);
            jump = -1f;
            Become(Now.Idle);
        }

        // ---- the host ----

        public override bool Offers(out Offer offer)
        {
            offer = new Offer { At = floatAt, Do = use, Far = -1f };
            if (now == Now.Idle && (Frozen(ref offer) || IceOffer(ref offer))) return true;
            switch (now)
            {
                case Now.Idle:
                    // Weak: berries or a door at one's hand come first.
                    offer.Far = 2.4f;
                    offer.Words = goodSpot ? "cast from here" : "cast";
                    return rod && ahead && !beside;
                case Now.Drawing: offer.Words = "let go to cast"; return true;
                case Now.Casting:
                case Now.Flying: offer.Words = "cast"; return true;
                // Without words while one waits, but E stays the line's: else it also opens a door or picks near by.
                case Now.Waiting: offer.Words = crowded || since < 5f ? "draw the line in a little" : null; return true;
                case Now.Bite: offer.Words = "lift the rod"; return true;
                case Now.Fighting: offer.Words = "hold to reel"; return true;
                case Now.Caught: offer.Words = keepWords; return true;
                case Now.Leaving: offer.Words = crowded ? keepWords : null; return true;
                default: offer.Words = crowded ? "reel in" : null; return true;
            }
        }

        /// <summary>Looking at a boat that winter holds: it says so, and nothing offers to row.</summary>
        private bool Frozen(ref Offer offer)
        {
            int boat = Walker.FrozenBoatNear();
            if (boat == 0) return false;
            var at = new Vector3(Play.World.Things[boat - 1].X, Explorer.IceTop + .4f, Play.World.Things[boat - 1].Z);
            float far = Play.Aim(at, 3f);
            if (float.IsPositiveInfinity(far)) return false;
            offer = new Offer { At = at, Words = "frozen in", Do = () => Play.Say("The boat is frozen in till spring."), Far = far };
            return true;
        }

        public override void Write(BinaryWriter to)
        {
            // A fish in the hand is not in the bag yet: it is there when one comes back.
            string inHand = now == Now.Landing || now == Now.Caught ? kind.Id : "";
            bool cut = holes.All.Count > 0;
            if (bait == null && inHand.Length == 0 && !cut) return;
            to.Write(cut ? WithHoles : Version);
            to.Write(bait ?? "");
            to.Write(inHand);
            if (cut) holes.Write(to);
        }

        public override void Read(BinaryReader from)
        {
            byte version = from.ReadByte();
            if (version != Version && version != WithHoles) return;
            string was = from.ReadString(), inHand = from.ReadString();
            bait = Baits.Group(was) != null ? was : null;
            unpacked = Fishes.Of(inHand) != null ? inHand : null;
            if (version == WithHoles) holes.Read(from);
        }

        public override void End()
        {
            if (now != Now.Idle && Walker != null) Walker.Rooted = false;
            EndHoles();
            EndShow();
        }
    }
}
