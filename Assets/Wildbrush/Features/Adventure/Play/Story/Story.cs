using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Sound;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The quiet story: hints on the first evening, letters on the table, the small thing of each morning, the
    /// line of the evening, the gold line of a goal, and the night the cabin is finished. Everything it must
    /// remember is in the state ("said_" and letter ids in Known, "story." in Numbers).
    /// </summary>
    public sealed class Story : Part
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("story", 70, () => new Story());

        private const float Gap = 14f, GoldTime = 3f, Fade = .8f;
        private static readonly Color Warm = new Color(1f, .74f, .42f);
        /// <summary>In the metres of the cabin's plan: on the low table, at the deck's far corner, at its left.</summary>
        private static readonly Vector3 Table = new Vector3(-.95f, 1.08f, 1.45f), RodSpot = new Vector3(4.7f, .62f, 6.2f),
            PlanSpot = new Vector3(-3.2f, .62f, 5.6f), DeckSpot = new Vector3(2.6f, .62f, 5.4f), Door = new Vector3(0f, 2.2f, 3.6f);
        private static readonly (string item, int count)[] gifts = { ("rope", 2), ("feather", 3), ("glass", 1), ("resin", 2), ("nail", 4) };

        /// <summary>One thing of the story that lies somewhere. Its model may be missing: then only its glow.</summary>
        private sealed class Lying
        {
            public bool There;
            public Vector3 At;
            public GameObject Shown;
        }

        private readonly Lying letter = new Lying(), plan = new Lying(), parcel = new Lying();
        private readonly Queue<string> goals = new Queue<string>();
        private Func<string, bool> said;
        private AudioSource ear;
        private AudioClip[] chord;
        private AudioClip paper, drip, call;
        private StoryAurora aurora;
        private Morning morning;
        private string letterId, line, gold;
        private float now, lineFrom, lineFor, goldFrom, quietTill = 3f, look, walked, drips, nextDrip, calls, nextCall, morningIn;
        private bool first = true, rodWaits, nextGoal;
        private Vector3 last, home, rodAt;
        private float homeYaw;

        public override void Begin()
        {
            said = id => Play.State.Known.Contains("said_" + id);
            var heard = new GameObject("Story sounds");
            heard.transform.SetParent(Play.Root, false);
            ear = heard.AddComponent<AudioSource>();
            ear.playOnAwake = false;
            chord = new[] { Synth.Piano(5), Synth.Piano(7), Synth.Piano(8) };
            paper = Synth.Piano(10);
            drip = Synth.Plop(880f);
            call = Synth.Chime(6);
            if (Spots.First(Play.World, PlaceType.Cabin, out MapPlace cabin))
            {
                home = new Vector3(cabin.X, Play.World.Height(cabin.X, cabin.Z), cabin.Z);
                homeYaw = cabin.Yaw;
            }
            // A new adventure begins at half past five: there is one golden evening before the first night.
            // An hour that was asked for (-time) stands still, and stays.
            if (Play.State.Day == 1 && Play.State.Played < 1 && !Play.World.Stopped) Play.World.Hour = 17.5f;
            last = Play.Walker.Position;
        }

        private Vector3 Out(Vector3 local) => Play.Get<ICabin>()?.Out(local) ?? home + Quaternion.Euler(0f, homeYaw, 0f) * local;

        public override void Tick(float step)
        {
            now += step;
            Vector3 feet = Play.Walker.Position;
            float moved = Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(last.x, last.z));
            if (moved < 3f) walked += moved;
            last = feet;

            if (first) LayRod();
            if ((look -= step) <= 0f)
            {
                look = .5f;
                LookAbout();
            }
            Lines(step);
            Sounds(step);
            Glow();
            Sky(step);
            first = false;
        }

        private void LayRod()
        {
            rodAt = Out(RodSpot);
            IPlants plants = Play.Get<IPlants>();
            if (plants == null || Got("rod") > 0) return;
            rodWaits = true;
            if (!plants.Nearest("rod", rodAt, 8f, out _)) plants.Drop("rod", 1, rodAt);
        }

        private int Got(string item) => Math.Max(Play.State.Find(item)?.Count ?? 0, Play.State.Have(Play.Me, item));

        private bool AnyFish()
        {
            foreach (Entry entry in Play.State.Found)
                if (entry.Id.StartsWith("fish_", StringComparison.Ordinal))
                    return true;
            return false;
        }

        private EveningFacts Facts() => new EveningFacts
        {
            Day = Play.State.Day,
            Hour = Play.Hour,
            Walked = walked,
            Minutes = (float)(Play.State.Played / 60),
            NearCabin = (Play.Walker.Position - home).magnitude < 14f,
            NoteRead = Play.State.Known.Contains(Letters.Numbered(1)),
            LanternHeld = (Play.Get<IHands>()?.Held ?? Play.Me.Held) == "lantern",
            FireLit = Play.State.Number("fire") > 0,
            Rod = Got("rod") > 0,
            Fish = AnyFish(),
            Meal = Play.State.Number("did.cooked") > 0,
            PlanKnown = Play.State.Known.Contains("plan_kitchen"),
            Kitchen = Play.State.Built.Contains("kitchen_1"),
            Sticks = Got("stick"),
            Berries = Got("berry_red") + Got("berry_blue")
        };

        private void LookAbout()
        {
            AdventureState state = Play.State;
            rodWaits = rodWaits && Got("rod") == 0;
            PlaceLetter();
            PlacePlan();
            PlaceParcel();

            if (line != null || gold != null || now < quietTill) return;
            string due = FirstEvening.Due(Facts(), said);
            if (due != null)
            {
                state.Known.Add("said_" + due);
                Show(FirstEvening.Words(due, StudioScreen.Touching), 5f);
                return;
            }
            if (Play.Hour >= Evenings.From && Play.Hour < Evenings.Till && state.Number("story.evening") != state.Day)
            {
                state.Numbers["story.evening"] = state.Day;
                Show(Evenings.Line(Play.World.Seed, state.Day), 4f);
            }
        }

        private void Show(string words, float seconds)
        {
            line = words;
            lineFrom = now;
            lineFor = seconds;
            quietTill = now + seconds + Gap;
        }

        private void Lines(float step)
        {
            if (line != null && now - lineFrom >= lineFor) line = null;
            if (gold != null && now - goldFrom >= GoldTime)
            {
                gold = null;
                nextGoal = goals.Count == 0;
            }
            if (gold == null && goals.Count > 0)
            {
                gold = goals.Dequeue();
                goldFrom = now;
                line = null;
                for (int i = 0; i < chord.Length; i++) ear.PlayOneShot(chord[i], .12f);
            }
            if (nextGoal && gold == null && line == null)
            {
                nextGoal = false;
                Show(Goals.Now(Play.State).Words, 4f);
            }
            if (morning != null && (morningIn -= step) <= 0f && gold == null && line == null) Bring();
        }

        public override void Heard(in Happening what)
        {
            if (what.What == "goal")
            {
                Goal goal = Goals.Of(what.Which);
                if (goal != null) goals.Enqueue(goal.Words);
            }
            else if (what.What == "morning")
            {
                AdventureState state = Play.State;
                drips = calls = 0f;
                if (state.Number("story.morning") == state.Day) return;
                state.Numbers["story.morning"] = state.Day;
                morning = Mornings.Pick(Play.World.Seed, state.Day, Play.World.Season, said("snow"));
                morningIn = 3f;
            }
        }

        /// <summary>The small thing of the morning, said and laid where nobody is looking.</summary>
        private void Bring()
        {
            Morning one = morning;
            if (one.Kind == MorningKind.Leaves)
            {
                IPlants plants = Play.Get<IPlants>();
                Vector3 at = Out(DeckSpot);
                if (plants != null && Seen(at, false)) return;
                morning = null;
                if (plants == null) return;
                plants.Drop(one.Item, one.Count, at);
            }
            else
            {
                morning = null;
                if (one.Kind == MorningKind.Parcel) Play.State.Numbers["story.parcel"] = Play.State.Day;
                else if (one.Kind == MorningKind.Drips) drips = 50f;
                else if (one.Kind == MorningKind.Calls) calls = 6f;
                if (one.Id == "snow") Play.State.Known.Add("said_snow");
            }
            Show(one.Words, 4.5f);
        }

        private void Sounds(float step)
        {
            float near = Mathf.Clamp01(1f - (Play.Walker.Position - home).magnitude / 25f);
            if (drips > 0f)
            {
                drips -= step;
                if ((nextDrip -= step) <= 0f)
                {
                    nextDrip = .3f + (float)Play.Random.NextDouble() * 1.4f;
                    // Fewer and softer as the eaves run dry.
                    ear.PlayOneShot(drip, .1f * near * Mathf.Clamp01(drips / 20f));
                }
            }
            if (calls > 0f && (nextCall -= step) <= 0f)
            {
                calls--;
                nextCall = .35f + (float)Play.Random.NextDouble() * .5f;
                ear.PlayOneShot(call, .08f);
            }
        }

        /// <summary>
        /// Could one watch this spot now? A thing in the house is hidden by the walls from further out; one
        /// outside is hidden from inside.
        /// </summary>
        private bool Seen(Vector3 at, bool inTheHouse)
        {
            Vector3 to = at - Play.Walker.Eye;
            bool walls = inTheHouse ? !Play.Walker.Indoors && to.magnitude > 9f : Play.Walker.Indoors;
            return !walls && to.magnitude < 80f && Vector3.Angle(Play.Camera.transform.forward, to) < 60f;
        }

        private void Lay(Lying thing, string model, Vector3 at, float yaw, float scale)
        {
            thing.There = true;
            thing.At = at;
            Model found = Models.Get(model);
            if (found == null) return;
            thing.Shown = Models.Spawn(found, Play.Root);
            thing.Shown.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            thing.Shown.transform.localScale = Vector3.one * scale;
        }

        private static void Take(Lying thing)
        {
            thing.There = false;
            if (thing.Shown != null) UnityEngine.Object.Destroy(thing.Shown);
            thing.Shown = null;
        }

        private void PlaceLetter()
        {
            if (letter.There) return;
            string waiting = Tale.Waiting(Play.State);
            if (waiting == null) return;
            // One letter a day is plenty; the last one does not wait for tomorrow.
            if (waiting != Letters.Numbered(Letters.Last) && Play.State.Number("story.letterDay") >= Play.State.Day) return;
            Vector3 at = Out(Table);
            if (!first && Seen(at, true)) return;
            letterId = waiting;
            Lay(letter, "ItemLetter", at, homeYaw + 20f, 1f);
        }

        private void PlacePlan()
        {
            bool known = Play.State.Known.Contains("plan_kitchen") || Play.State.Built.Contains("kitchen_1");
            if (known && plan.There && !Seen(plan.At, false)) Take(plan);
            if (known || plan.There || Play.State.Day < 2) return;
            Vector3 at = Out(PlanSpot);
            if (first || !Seen(at, false)) Lay(plan, "Blueprint", at, homeYaw - 30f, 1f);
        }

        private void PlaceParcel()
        {
            if (parcel.There || Play.State.Number("story.parcel") <= 0) return;
            Vector3 at = Out(DeckSpot);
            if (Spots.First(Play.World, PlaceType.Start, out MapPlace start))
                at = new Vector3(start.X + 1.6f, Play.World.Height(start.X + 1.6f, start.Z), start.Z);
            if (first || !Seen(at, false)) Lay(parcel, "Crate", at, 35f, .45f);
        }

        public override bool Offers(out Offer offer)
        {
            offer = new Offer { Far = float.PositiveInfinity };
            Better(ref offer, letter, "read the note", ReadLetter);
            Better(ref offer, plan, "look at the plan", ReadPlan);
            Better(ref offer, parcel, "open the parcel", OpenParcel);
            return offer.Do != null;
        }

        private void Better(ref Offer offer, Lying thing, string words, Action deed)
        {
            if (!thing.There) return;
            float far = Play.Aim(thing.At, 2.4f);
            if (far < offer.Far) offer = new Offer { At = thing.At, Words = words, Far = far, Do = () => Reach(thing.At, deed) };
        }

        private void Reach(Vector3 at, Action touch)
        {
            IHands hands = Play.Get<IHands>();
            if (hands == null) touch();
            else hands.Do("pickup", at, touch);
        }

        private void ReadLetter()
        {
            if (!letter.There) return;
            Take(letter);
            Play.State.Numbers["story.letterDay"] = Play.State.Day;
            if (letterId == Letters.Numbered(Letters.Last)) Play.State.Numbers["story.ending"] = Play.State.Day;
            Read(letterId);
        }

        private void ReadPlan()
        {
            if (!plan.There) return;
            Take(plan);
            Read("plan_kitchen");
        }

        private void Read(string id)
        {
            Play.State.Known.Add(id);
            ear.PlayOneShot(paper, .15f);
            if (!Play.Open("letter", id)) Show(Letters.Of(id).Title, 4f);
        }

        private void OpenParcel()
        {
            if (!parcel.There) return;
            (string item, int count) = gifts[(int)Play.State.Number("story.parcel") % gifts.Length];
            if (Play.Gain(item, count, parcel.At) == 0) return;
            Take(parcel);
            Play.State.Numbers["story.parcel"] = 0;
            ear.PlayOneShot(paper, .15f);
            Show("String, brown paper, and something useful.", 3.5f);
        }

        /// <summary>A warm light leads: to the house on the first evening, then to what lies waiting.</summary>
        private void Glow()
        {
            if (Play.State.Day == 1 && !Play.State.Known.Contains(Letters.Numbered(1)))
                Play.Lamps.Shine(Out(Door), Warm, 10f, 2f);
            Glow(letter.There, letter.At, .3f);
            Glow(plan.There, plan.At, .5f);
            Glow(parcel.There, parcel.At, .7f);
            Glow(rodWaits, rodAt, .8f);
        }

        private void Glow(bool there, Vector3 at, float above)
        {
            if (!there || (at - Play.Walker.Position).sqrMagnitude > 14f * 14f) return;
            float breath = .8f + .2f * Mathf.Sin(now * 1.8f);
            Play.Lamps.Shine(at + Vector3.up * above, Warm, 2f, breath);
        }

        /// <summary>One night of northern lights, after the last letter.</summary>
        private void Sky(float step)
        {
            AdventureState state = Play.State;
            if (state.Number("story.ending") <= 0) return;
            bool night = Play.Hour >= 21f || Play.Hour < 4f;
            double shown = state.Number("story.aurora");
            if (night && shown == 0)
            {
                state.Numbers["story.aurora"] = shown = state.Day;
                Show("The sky has something for you.", 5f);
            }
            bool on = night && shown == state.Day;
            if (aurora == null)
            {
                if (!on) return;
                aurora = new StoryAurora(Play.Root);
            }
            // A new day: it was slept away, nobody watches it go.
            aurora.Tick(Play.Camera, on, shown == state.Day ? step : float.MaxValue);
        }

        public override void Draw()
        {
            if (line == null && gold == null) return;
            float high = Screen.height, wide = Screen.width;
            if (gold != null)
            {
                Ui.Alpha = Shown(now - goldFrom, GoldTime);
                Ui.Label(new Rect(wide * .1f, high * .19f, wide * .8f, high * .08f), gold, Mathf.Max(16f, high / 36f), Ui.Gold);
            }
            if (line != null)
            {
                Ui.Alpha = Shown(now - lineFrom, lineFor);
                Ui.Label(new Rect(wide * .1f, high * .65f, wide * .8f, high * .09f), line, Mathf.Max(13f, high / 46f), Ui.Cream);
            }
            Ui.Alpha = 1f;
        }

        private static float Shown(float since, float length) => Mathf.Clamp01(Mathf.Min(since, length - since) / Fade);

        public override void End()
        {
            aurora?.Free();
            if (chord != null)
                foreach (AudioClip clip in chord)
                    UnityEngine.Object.Destroy(clip);
            foreach (AudioClip clip in new[] { paper, drip, call })
                if (clip != null)
                    UnityEngine.Object.Destroy(clip);
        }
    }
}
