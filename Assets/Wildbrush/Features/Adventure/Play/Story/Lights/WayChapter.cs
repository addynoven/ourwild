using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// What all the lights have in common: the radio in the cabin rings, one answers, she names the way, and
    /// there is work to do where the lamp stands. Flags: answered, mark0 to mark2, there, lit.
    /// </summary>
    internal abstract class WayChapter : LightChapter
    {
        private const float Again = 45f;
        protected static readonly Color Warm = new Color(1f, .74f, .42f);
        /// <summary>In the metres of the cabin's plan: on the low table beside where the letters lie.</summary>
        private static readonly Vector3 Table = new Vector3(-1.25f, 1.08f, 1.4f);

        private readonly List<GameObject> laid = new List<GameObject>();
        private List<Mark> marks = new List<Mark>();
        protected Vector3 Cabin, Goal;
        private bool ready;
        private GameObject radio;
        private float ringIn, checkIn, was, fog = .8f;
        private int rang;
        private string heard;
        protected float Now;

        protected WayChapter(int number) : base(number) { }

        /// <summary>Where its lamp hangs.</summary>
        public virtual Vector3 Lamp => Goal;
        /// <summary>Where the next deed of the work waits.</summary>
        internal virtual Vector3 Next => Lamp;

        /// <summary>Where the lamp is on this map. False: not on this one.</summary>
        protected abstract bool Find(out Vector3 goal);
        /// <summary>May she be heard yet, the day aside?</summary>
        protected virtual bool Due => true;
        /// <summary>The first day she may be heard, when the chapter comes up.</summary>
        protected virtual int First => Play.State.Day + 1;
        /// <summary>This near, one has found it.</summary>
        protected virtual float Arrive => 16f;
        protected virtual bool Found(Vector3 feet) => Flat(feet, Goal) < Arrive;
        protected abstract string Call { get; }
        protected abstract string[] Intro();
        protected abstract string LastLeg(string heading);
        protected abstract string[] Arrived();
        protected abstract string[] Lit();
        /// <summary>Each frame once there.</summary>
        protected abstract void Work(float step, Vector3 feet);
        protected abstract bool Deeds(out Offer offer);
        /// <summary>The fog this lamp takes away for ever, here: below 0.</summary>
        protected abstract float Lift(Vector3 feet);
        /// <summary>Each frame while its lamp is not lit and she was answered.</summary>
        protected virtual void Dark() { }
        /// <summary>Each frame for ever once it burns.</summary>
        protected abstract void Burn();
        /// <summary>Instead of <see cref="Burn"/> while it gutters: what stands there still does.</summary>
        protected virtual void Stands() { }
        /// <summary>The moment it is lit, by whoever.</summary>
        protected virtual void Caught() { }

        protected override void Begin()
        {
            WorldData world = Play.World;
            if (!Spots.First(world, PlaceType.Cabin, out MapPlace home)) return;
            Cabin = new Vector3(home.X, world.Height(home.X, home.Z), home.Z);
            ready = Find(out Goal);
            if (!ready) return;
            marks = Marks();
            // What was already reached when the game was taken up is not said again.
            heard = Reached();
        }

        protected virtual List<Mark> Marks() => LightWay.Between(Play.World.Spots, Cabin.x, Cabin.z, Goal.x, Goal.z);

        private string Reached()
        {
            if (Done) return "lit";
            if (Has("there")) return "there";
            if (!Has("answered")) return "";
            int next = 0;
            while (next < marks.Count && Has("mark" + next)) next++;
            return "mark" + next;
        }

        protected static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>1 near a spot, gone to 0 at <paramref name="reach"/>.</summary>
        protected static float Near(Vector3 feet, Vector3 at, float reach) => Mathf.Clamp01(2f - 2f * Flat(feet, at) / reach);

        public override void Tick(float step)
        {
            if (!ready) return;
            Now += step;
            AdventureState state = Play.State;
            string from = Number == 1 ? "story.lights.from" : "story.lights." + Number + ".from";
            if (state.Number(from) <= 0) state.Numbers[from] = First;

            Vector3 feet = Play.Walker.Position;
            if (Done)
            {
                Radio.Lift += Lift(feet);
                Say("lit");
                if (Radio.Guttering != Number) Burn();
                else Stands();
                return;
            }
            if (!Has("answered"))
            {
                if (state.Day >= state.Number(from) && Due) Ring(step);
                return;
            }
            Take(ref radio);
            Dark();

            for (int i = 0; i < marks.Count; i++)
                if (!Has("mark" + i) && new Vector2(feet.x - marks[i].X, feet.z - marks[i].Z).magnitude < marks[i].Near)
                    // Whoever gets further has passed the ones before.
                    for (int j = 0; j <= i; j++)
                        Set("mark" + j);
            if (!Has("there") && Found(feet)) Set("there");

            string at = Reached();
            Say(at);
            if (at == "there")
            {
                Radio.Way = .3f;
                Work(step, feet);
            }
            else Guide(step, feet, int.Parse(at.Substring(4)));
        }

        /// <summary>What she says when the way has come so far, once for each player.</summary>
        private void Say(string at)
        {
            if (at == heard) return;
            string before = heard;
            heard = at;
            Radio.Hush();
            if (at == "lit")
            {
                Caught();
                Radio.Say(Lit());
            }
            else if (at == "there") Radio.Say(Arrived());
            else
            {
                int next = int.Parse(at.Substring(4));
                if (before == "") Radio.Say(Intro());
                else if (next > 0 && next <= marks.Count) Radio.Say("That is " + marks[next - 1].Name + ". Good.");
                Radio.Say(Leg(next));
            }
        }

        private string Leg(int next)
        {
            Vector3 feet = Play.Walker.Position;
            if (next < marks.Count)
                return "Head " + LightWay.Heading(marks[next].X - feet.x, marks[next].Z - feet.z) + " till you find " + marks[next].Name + ".";
            return LastLeg(LightWay.Heading(Goal.x - feet.x, Goal.z - feet.z));
        }

        /// <summary>Thick on the way, thinner while one gets nearer to what she named.</summary>
        private void Guide(float step, Vector3 feet, int next)
        {
            Vector3 to = next < marks.Count ? new Vector3(marks[next].X, 0f, marks[next].Z) : Goal;
            if ((checkIn -= step) <= 0f)
            {
                checkIn = 1.5f;
                float far = Flat(feet, to);
                if (was > 0f && far < was - .6f) fog = .3f;
                else if (was > 0f && far > was + .6f) fog = 1f;
                was = far;
            }
            Radio.Way = Flat(feet, Goal) < 45f ? .25f : fog;
        }

        private void Ring(float step)
        {
            Vector3 table = OutOfCabin(Table);
            if (radio == null) radio = Lay("ItemRadioPart", table, 1.4f);
            if ((Play.Walker.Position - Cabin).magnitude > 30f) return;
            Play.Lamps.Shine(table + Vector3.up * .3f, Warm, 2f, .8f + .2f * Mathf.Sin(Now * 3f));
            // Five times in all, then the radio only glows.
            if (rang >= 5 || (ringIn -= step) > 0f || Radio.Talking) return;
            ringIn = Again;
            // Twice in words, after that only the hiss: whoever does not care is let be.
            if (rang++ < 2) Radio.Say(rang == 1 ? Call : "Hello? The radio on the table. It does not bite.");
            else Radio.Hiss(.08f);
        }

        private Vector3 OutOfCabin(Vector3 local) => Play.Get<ICabin>()?.Out(local) ?? Cabin + local;

        public override bool Offers(out Offer offer)
        {
            offer = default;
            if (!ready || Done) return false;
            if (Has("answered")) return Has("there") && Deeds(out offer);
            if (radio == null) return false;
            Vector3 table = OutOfCabin(Table);
            float near = Play.Aim(table, 2.4f);
            if (float.IsInfinity(near)) return false;
            offer = Radio.Deed(table, "answer the radio", near, () =>
            {
                Radio.Hush();
                Set("answered");
            });
            return true;
        }

        /// <summary>A deed at this spot, if it is aimed at and better than what is offered.</summary>
        protected void Better(ref Offer offer, Vector3 at, string words, System.Action done, float within = 2.5f, bool afloat = false)
        {
            float far = Play.Aim(at, within);
            if (!float.IsInfinity(far) && (offer.Do == null || far < offer.Far)) offer = Radio.Deed(at, words, far, done, afloat);
        }

        /// <summary>Show this in the hand, or nothing when it is still what one holds.</summary>
        protected void InHand(string item, bool held)
        {
            IHands hands = Play.Get<IHands>();
            if (hands == null) return;
            if (held) hands.Hold(item);
            else if (hands.Held == item) hands.Hold(null);
        }

        protected GameObject Lay(string name, Vector3 at, float scale)
        {
            Model model = Models.Get(name);
            if (model == null) return null;
            GameObject shown = Models.Spawn(model, Play.Root);
            shown.transform.position = at;
            shown.transform.localScale = Vector3.one * scale;
            laid.Add(shown);
            return shown;
        }

        protected static void Take(ref GameObject thing)
        {
            if (thing != null) Object.Destroy(thing);
            thing = null;
        }

        public override void End()
        {
            foreach (GameObject one in laid)
                if (one != null)
                    Object.Destroy(one);
            laid.Clear();
        }
    }
}
