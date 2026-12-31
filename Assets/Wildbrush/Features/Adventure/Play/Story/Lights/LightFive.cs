using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The long night: a storm comes with the dark and the four lamps gutter in turn; each is trimmed where it
    /// hangs. The clock waits before dawn till all four are tended, and whoever sleeps instead finds the storm
    /// back the next night with what was tended kept: nothing is lost. Then the fifth lamp, in the own cabin, and
    /// Ida at the door. Flags of its own: storm, t1 to t4, held.
    /// </summary>
    internal sealed class LightFive : WayChapter
    {
        private const float Waits = 4.5f, Alongside = 4.5f;
        private const string Day = "story.lights.5.day";
        /// <summary>In the metres of the cabin's plan: beside the door, and on the deck before it.</summary>
        private static readonly Vector3 Window = new Vector3(.9f, 1.5f, 3.9f), Deck = new Vector3(-.3f, .62f, 4.5f);
        private static readonly string[] Names = { "the lighthouse", "the Ferry Light", "the cave light", "the bell lamp" };

        private string weather;
        private bool storming, said;
        private int called;
        private FriendsPerson ida;
        private GameObject lantern;

        public LightFive() : base(5) { }

        protected override bool Find(out Vector3 goal)
        {
            goal = Cabin;
            return true;
        }

        public override Vector3 Lamp => Out(Window);
        internal override Vector3 Next => Guttering() == 0 ? Out(Window) : Radio.LampOf(Guttering());

        private Vector3 Out(Vector3 local) => Play.Get<ICabin>()?.Out(local) ?? Cabin + local;

        protected override List<Mark> Marks() => new List<Mark>();
        // It begins wherever one answers.
        protected override bool Found(Vector3 feet) => true;
        protected override string Call => "It is nearly dark out there. Pick up, please.";
        protected override string[] Intro() => Arrived();
        protected override string LastLeg(string heading) => "";

        protected override string[] Arrived() => new[]
        {
            "There is a storm coming tonight. A proper one, rude and long.",
            "All four lamps must burn through it. They will gutter, one after another.",
            "Go to the one I name and trim it. Nobody hurries. The night will wait for you."
        };

        protected override string[] Lit() => new[]
        {
            "Hello. The door sticks. I lifted it a little.",
            "You lit five lamps to get one old woman home. That is a great deal of walking.",
            "The house was never mine to keep. It is whoever puts the kettle on.",
            "So put it on. I will wait. It is honest, but slow.",
            "Look, the whole valley. Carry on. There are still berries."
        };

        protected override float Lift(Vector3 feet) => -.5f;

        private bool Night => Play.Hour >= 20.5f || Play.Hour < 5f;

        private int Guttering()
        {
            for (int i = 1; i <= 4; i++)
                if (!Has("t" + i))
                    return i;
            return 0;
        }

        private void Weather(bool on)
        {
            if (on == storming) return;
            storming = on;
            if (on)
            {
                weather = WeatherPart.Forced;
                WeatherPart.Forced = "rain";
            }
            else WeatherPart.Forced = weather;
        }

        protected override void Work(float step, Vector3 feet)
        {
            int next = Guttering();
            if (next == 0)
            {
                // Also when a friend trimmed the last.
                if (storming) Beam(true);
                Calm();
                if (!Has("held"))
                {
                    Set("held");
                    Radio.Say("All four. The wind is giving up.", "When it is light, light yours. The lamp by your door.");
                }
                LayOwnLamp();
                return;
            }
            if (Night) Set("storm");
            bool on = Has("storm") && Night;
            Weather(on);
            Radio.Storm = on;
            Radio.Guttering = on ? next : 0;
            if (!Has("storm"))
            {
                if (!said)
                {
                    said = true;
                    Radio.Say("It waits for dark. Have some supper.");
                }
                return;
            }
            if (!on) return;
            Radio.Way = .55f;
            // The long night: dawn does not come before the lamps are safe.
            if (Play.Hour >= Waits && Play.Hour < 5f) Play.World.Hour = Waits;
            if (called != next)
            {
                called = next;
                // A friend may have trimmed the lighthouse.
                if (next > 1) Beam(true);
                Radio.Say(char.ToUpperInvariant(Names[next - 1][0]) + Names[next - 1].Substring(1) + " is guttering. Go on.");
            }
            // It flickers low where it hangs; the lighthouse's beam goes out altogether.
            float flicker = .35f + .25f * Mathf.Sin(Now * 7f) * Mathf.Sin(Now * 2.3f);
            Play.Lamps.Shine(Radio.LampOf(next), Warm, 8f, flicker, true);
            if (next == 1) Beam(false);
        }

        private void Beam(bool on)
        {
            foreach (Thing thing in Play.World.Things)
                if (thing.Kind == ThingKind.Lighthouse)
                    LighthouseLife.Of(Play.World, thing).Set = on;
        }

        private void Calm()
        {
            Weather(false);
            Radio.Storm = false;
            Radio.Guttering = 0;
        }

        /// <summary>The lamp by the door, not yet lit.</summary>
        private void LayOwnLamp()
        {
            if (lantern == null) lantern = Lay("Lantern", Out(Window) - Vector3.up * .3f, 1f);
        }

        protected override bool Deeds(out Offer offer)
        {
            offer = default;
            int next = Guttering();
            if (next == 0)
            {
                if (!Night) Better(ref offer, Out(Window), "light your own lamp", () => Set("lit"));
                return offer.Do != null;
            }
            if (!storming) return false;
            Vector3 lamp = Radio.LampOf(next), at = Play.Walker.Position;
            // Not through a floor, and from the boat for the two on the water.
            if (Flat(at, lamp) > Alongside + 1f || Mathf.Abs(at.y + 1.4f - lamp.y) > 2.5f) return false;
            Better(ref offer, lamp, "trim the wick", () =>
            {
                Set("t" + next);
                if (next == 1) Beam(true);
                Radio.Say(next < 4 ? "Steady again. Good." : "Steady. That was the last of them.");
            }, Alongside, true);
            return offer.Do != null;
        }

        // The morning it was lit she stands at the door; after that she has gone in to see about the kettle.
        protected override void Caught()
        {
            Calm();
            Play.State.Numbers[Day] = Play.State.Day;
        }

        protected override void Burn()
        {
            Calm();
            LayOwnLamp();
            Play.Lamps.Shine(Out(Window), Warm, 10f, 1.6f, true);
            if (Play.State.Number(Day) != Play.State.Day)
            {
                ida?.Show(false);
                return;
            }
            if (ida == null) ida = FriendsPerson.Make(2, 0, false, Play.Root, Play.Kit);
            if (ida == null) return;
            Vector3 stands = Out(Deck), eye = Play.Walker.Eye;
            // She looks at whoever is there.
            float yaw = Mathf.Atan2(eye.x - stands.x, eye.z - stands.z) * Mathf.Rad2Deg;
            ida.Show(true);
            ida.Place(stands, yaw, 0f, TogetherFlags.None, "", "", eye, Time.deltaTime, (x, z) => stands.y);
        }

        public override void End()
        {
            Weather(false);
            base.End();
            ida?.Destroy();
            ida = null;
            lantern = null;
        }
    }
}
