using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>A bear's home and its temper.</summary>
    internal sealed class Den
    {
        public Vector2 Home, Patch;
        public bool HasPatch;
        public Beast Out;
        /// <summary>0 patient to 1: it comes.</summary>
        public float Nerve;
        /// <summary>Seconds for which it has eaten well and minds nobody.</summary>
        public float Full;
        /// <summary>How fast the walker comes nearer, metres a second, eased.</summary>
        public float Closing;
        internal float Was = -1f, Rest;
        internal int Who;
        internal Food Meal;
        /// <summary>Where its round has it now: the den, berries, water.</summary>
        public Vector2 Spot;
        public readonly List<Vector2> Round = new List<Vector2>();
        internal float Stay;
        internal int Step;
        /// <summary>Where it began to come: it goes no further than its leash from here.</summary>
        internal Vector2 From;
        /// <summary>It walks out to show itself.</summary>
        internal bool Visits;
    }

    /// <summary>
    /// The bear: it stands up and looks, it growls, and it only comes when one runs or keeps walking up to
    /// it. Slow steps back always help, and food turns it away.
    /// </summary>
    internal sealed partial class Wilds
    {
        public const float Warns = 18f, Reaches = 2.1f;
        private const float StandUp = 5.3f, GrowlTime = 2.5f, Leash = 75f, Amble = 1.3f;
        /// <summary>Seconds: how long at one place of its round, till the first showing, and between showings.</summary>
        private const float RoundTime = 150f, FirstAfter = 300f, Again = 1200f;
        private readonly List<Den> dens = new List<Den>();
        public IReadOnlyList<Den> AllDens => dens;

        private void MakeDens()
        {
            foreach (MapPlace place in Spots.Of(world, PlaceType.BearDen))
            {
                if (dens.Count == 3) return;
                var den = new Den { Home = new Vector2(place.X, place.Z) };
                if (Spots.Nearest(world, PlaceType.BerryPatch, place.X, place.Z, out MapPlace patch, out float far) && far < 110f)
                {
                    den.HasPatch = true;
                    den.Patch = new Vector2(patch.X, patch.Z);
                }
                Rounds(den);
                dens.Add(den);
            }
        }

        private void Rounds(Den den)
        {
            den.Round.Add(den.Home);
            foreach (MapPlace place in world.Spots)
            {
                var at = new Vector2(place.X, place.Z);
                float far = (at - den.Home).magnitude;
                if (place.Type == PlaceType.BerryPatch && far < 230f && den.Round.Count < 4) den.Round.Add(at);
            }
            if (Spots.Nearest(world, PlaceType.Lake, den.Home.x, den.Home.y, out MapPlace lake, out float off) && off < 320f)
            {
                var water = new Vector2(lake.X, lake.Z);
                Vector2 shore = water + (den.Home - water).normalized * (lake.Radius + 5f);
                if (Footing.Open(shore.x, shore.y, .8f, false, 26f)) den.Round.Add(shore);
            }
            chance ??= new System.Random(world.Seed * 17 + 3);
            den.Spot = den.Home; // the round starts there
            den.Stay = Chance(60f, RoundTime);
        }

        /// <summary>By day each bear moves on from one place of its round to the next.</summary>
        private void DenRounds(float dt)
        {
            foreach (Den den in dens)
            {
                if (BearSleeps)
                {
                    den.Spot = den.Home;
                    continue;
                }
                if ((den.Stay -= dt) > 0f) continue;
                den.Stay = RoundTime;
                den.Step = (den.Step + 1) % den.Round.Count;
                den.Spot = den.Round[den.Step];
            }
        }

        // ---- showing itself ----

        /// <summary>Has whoever plays ever had a bear before their eyes? Until then one comes by soon.</summary>
        public bool SeenBear;
        private float visitIn = -1f, rumbleIn = 40f;
        // Dice of its own, so that rounds and showings do not move what all other animals do.
        private System.Random chance;
        private float Chance(float a, float b) => a + (b - a) * (float)chance.NextDouble();

        /// <summary>
        /// Now and then, the first time early, a bear walks across the open ground well ahead of the walker. It
        /// starts beside their view, so that nobody sees it appear, and never comes nearer than a safe way.
        /// </summary>
        private void Visit(float dt)
        {
            rumbleIn -= dt;
            if (dens.Count == 0 || Without.Contains(Species.Bear)) return;
            if (visitIn < 0f) visitIn = SeenBear ? Again : Chance(FirstAfter, FirstAfter * 1.6f);
            foreach (Beast b in Beasts)
            {
                if (b.Species != Species.Bear) continue;
                Walker = own;
                float far = (Flat(b.At) - Flat(own.At)).magnitude;
                if (far < 90f && Watched(b, 45f))
                {
                    SeenBear = true;
                    visitIn = Again;
                    // First in sight, a safe way off: it stops, lifts its head and takes the air.
                    if (!b.Greeted && far > 30f && (b.Mood == Mood.Walk || b.Mood == Mood.Idle))
                    {
                        b.Greeted = true;
                        b.Turn(Mood.Look, 7f);
                    }
                }
                else if (rumbleIn <= 0f && far > 45f && far < 140f && b.Mood != Mood.Sleep && !own.Away)
                {
                    rumbleIn = 240f;
                    Say("rumble", b);
                }
            }
            if (own.Away || !Between(7f, 19f) || (visitIn -= dt) > 0f) return;
            visitIn = ComeBy() ? 240f : 4f;
        }

        private bool ComeBy()
        {
            Den den = null;
            float least = float.MaxValue;
            foreach (Den one in dens)
            {
                // One that is about near somebody stays where it is.
                if (one.Out != null && (!Unseen(one.Out.At.x, one.Out.At.z) || one.Out.Mood == Mood.Come)) continue;
                float far = (one.Home - Flat(own.At)).sqrMagnitude;
                if (far >= least) continue;
                least = far;
                den = one;
            }
            if (den == null) return false;
            Vector2 me = Flat(own.At), from = default, to = default;
            float best = float.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                float side = chance.Next(2) == 0 ? -1f : 1f;
                Vector2 at = me + Way(own.Yaw + side * Chance(60f, 80f)) * Chance(56f, 74f);
                Vector2 goal = me + Way(own.Yaw + side * Chance(0f, 22f)) * Chance(46f, 60f);
                if (!Footing.Open(at.x, at.y, .8f, false, 26f) || !Footing.Open(goal.x, goal.y, .8f, false, 30f)) continue;
                if (!Footing.Straight(at, goal) || !OutOfSight(at)) continue;
                float cover = 0f;
                for (int k = 1; k <= 5; k++)
                {
                    Vector2 look = Vector2.Lerp(me, goal, k / 5f);
                    cover += world.Cover(look.x, look.y);
                }
                if (cover >= best) continue;
                best = cover;
                from = at;
                to = goal;
            }
            if (best == float.MaxValue) return false;
            if (den.Out != null) Drop(den.Out);
            MakeRoom();
            Walker = own;
            Beast bear = den.Out = Add(Species.Bear, from.x, from.y);
            bear.Yaw = bear.Heading = Toward(to.x - from.x, to.y - from.y);
            bear.Goal = to;
            bear.Turn(Mood.Walk, 100f);
            den.Nerve = 0f;
            den.Was = -1f;
            den.Meal = null;
            den.Visits = true;
            return true;
        }

        private bool OutOfSight(Vector2 at)
        {
            foreach (Walker other in Others)
                if (!Unseen(other, at.x, at.y, 70f))
                    return false;
            return true;
        }

        /// <summary>A bear gets its place before the small ones: the farthest of them nobody sees goes.</summary>
        private void MakeRoom()
        {
            while (Room <= 0)
            {
                Beast goes = null;
                float most = -1f;
                foreach (Beast b in Beasts)
                {
                    if (b.Species == Species.Bear || b.Species == Species.Fox) continue;
                    float far = (Flat(b.At) - Flat(own.At)).magnitude + (Unseen(b.At.x, b.At.z) ? 1000f : 0f);
                    if (far <= most) continue;
                    most = far;
                    goes = b;
                }
                if (goes == null) return;
                Drop(goes);
            }
        }

        private bool BearSleeps => Between(21.5f, 5.5f);

        /// <summary>Bears near enough come out of nowhere only where nobody looks.</summary>
        private void Dens()
        {
            if (Without.Contains(Species.Bear)) return;
            foreach (Den den in dens)
            {
                den.Rest -= .25f;
                den.Full -= .25f;
                if (den.Out != null || den.Rest > 0f) continue;
                Vector2 home = den.Spot;
                if ((home - Flat(Walker.At)).magnitude > Wakes) continue;
                for (int i = 0; i < 8; i++)
                {
                    Vector2 at = home + Way(Range(0f, 360f)) * Range(3f, 9f);
                    if (!Unseen(at.x, at.y) || !Footing.Open(at.x, at.y, .8f, false, 26f)) continue;
                    MakeRoom();
                    den.Out = Add(Species.Bear, at.x, at.y);
                    den.Visits = false;
                    den.Nerve = 0f;
                    den.Was = -1f;
                    den.Meal = null;
                    if (BearSleeps) den.Out.Turn(Mood.Sleep, 30f);
                    break;
                }
            }
        }

        private Den DenOf(Beast bear)
        {
            foreach (Den den in dens)
                if (den.Out == bear)
                    return den;
            return null;
        }

        private void BearHears(Beast b)
        {
            if (b.Mood == Mood.Sleep) b.Turn(Mood.Look, 5f);
            else if (Easy(b) && b.Call <= 0f) RearUp(b);
        }

        private static bool Easy(Beast b) => b.Mood == Mood.Idle || b.Mood == Mood.Look || b.Mood == Mood.Walk || b.Mood == Mood.Graze;

        private void RearUp(Beast b)
        {
            b.Call = 32f;
            b.Turn(Mood.Stand, StandUp);
            Say("stood", b);
        }

        /// <summary>The nearest food that still lies there.</summary>
        private Food Smells(Vector3 at, float within)
        {
            Food best = null;
            foreach (Food food in Foods)
            {
                float far = (Flat(food.At) - Flat(at)).magnitude;
                if (food.Left <= 0f || far >= within) continue;
                within = far;
                best = food;
            }
            return best;
        }

        /// <summary>How its patience goes with what the walker does.</summary>
        internal static float Temper(in Walker w, float far, float closing)
        {
            if (w.Running) return 1.1f;
            if (closing < -.3f) return -.3f; // step by step back: right
            if (closing > .3f) return far < 9f ? .4f : .2f;
            return far < 7f ? .1f : -.06f;
        }

        private void Bear(Beast b, float dt)
        {
            Den den = DenOf(b);
            if (den == null)
            {
                b.Gone = true;
                return;
            }
            b.Call -= dt;
            // Another one is nearest now: that is no coming closer.
            if (den.Who != b.With)
            {
                den.Who = b.With;
                den.Was = -1f;
            }
            // A frame without time (a browser with a coarse clock gives such) says nothing: 0 / 0 would stay for good.
            float closing = den.Was < 0f || dt <= 0f ? 0f : (den.Was - b.Far) / dt;
            // Only what the walker does counts, not the bear's own steps.
            if (b.Speed > .1f)
            {
                Vector2 to = (Flat(Walker.At) - Flat(b.At)).normalized;
                closing -= Vector2.Dot(Way(b.Yaw) * b.Speed, to);
            }
            den.Was = b.Far;
            den.Closing = Mathf.Lerp(den.Closing, Mathf.Clamp(closing, -8f, 8f), 1f - Mathf.Exp(-5f * dt));

            if (Eats(b, den, dt)) return;

            bool there = !Walker.Away;
            float homeFar = (Flat(b.At) - den.Home).magnitude;
            if (b.Mood == Mood.Sleep)
            {
                Rest(b, dt);
                if (!BearSleeps && b.Timer < 0f || there && b.Far < (Walker.Low ? 3f : Walker.Running ? 16f : 8f)) b.Turn(Mood.Look, 3f);
                return;
            }
            float warns = den.Full > 0f ? 5f : Warns;
            bool noticed = there && b.Far < Mathf.Max(Notices(b), Walker.Low ? 8f : warns);

            switch (b.Mood)
            {
                case Mood.Come:
                    den.Nerve = Mathf.Clamp01(den.Nerve + (Walker.Still && b.Far > 5f ? -.3f : Temper(Walker, b.Far, den.Closing)) * dt);
                    if (!there || b.Far > b.Nature.Safe || (Flat(b.At) - den.From).magnitude > Leash || den.Nerve > 0f && b.Stuck > 1.2f)
                    {
                        GoHome(b, den);
                        return;
                    }
                    if (b.Far < Reaches)
                    {
                        den.Nerve = 0f;
                        den.Full = 200f;
                        b.Turn(Mood.Idle, 6f);
                        Say("reached", b);
                        return;
                    }
                    if (den.Nerve < .35f)
                    {
                        b.Turn(Mood.Growl, GrowlTime);
                        Say("growl", b);
                        return;
                    }
                    Go(b, ToWalker(b), b.Far > 5f ? b.Nature.Hurry : 4.3f, dt);
                    return;
                case Mood.Stand:
                case Mood.Growl:
                    Rest(b, dt, ToWalker(b));
                    if (there && b.Far < warns + 3f) den.Nerve = Mathf.Clamp01(den.Nerve + Temper(Walker, b.Far, den.Closing) * dt);
                    if (den.Nerve >= 1f)
                    {
                        den.From = Flat(b.At);
                        b.Turn(Mood.Come, 60f);
                        Say("came", b);
                        return;
                    }
                    if (b.Timer < 0f) b.Turn(Mood.Look, 2.6f);
                    return;
            }

            if (noticed && b.Far < warns)
            {
                den.Nerve = Mathf.Clamp01(den.Nerve + Temper(Walker, b.Far, den.Closing) * dt);
                if (den.Nerve >= 1f)
                {
                    den.Visits = false;
                    den.From = Flat(b.At);
                        b.Turn(Mood.Come, 60f);
                    Say("came", b);
                    return;
                }
                if (b.Mood != Mood.Look || b.Timer < 0f)
                {
                    b.Turn(Mood.Growl, GrowlTime);
                    Say("growl", b);
                    return;
                }
                Rest(b, dt, ToWalker(b));
                return;
            }
            den.Nerve = Mathf.Max(0f, den.Nerve - .15f * dt);
            if (noticed && den.Full <= 0f && b.Call <= 0f && b.Mood != Mood.Leave)
            {
                RearUp(b);
                return;
            }

            switch (b.Mood)
            {
                case Mood.Walk:
                case Mood.Leave:
                    bool way = Go(b, ToGoal(b), b.Mood == Mood.Leave ? Amble : b.Nature.Walk, dt);
                    if (!Reached(b, 1.5f) && way && b.Timer > 0f) return;
                    if (den.Visits)
                    {
                        // There it stands up and looks about: a bear tall in the open.
                        den.Visits = false;
                        RearUp(b);
                        return;
                    }
                    bool berries = den.HasPatch && (Flat(b.At) - den.Patch).magnitude < 14f;
                    b.Turn(berries ? Mood.Eat : Mood.Idle, Range(6f, 14f));
                    return;
                default:
                    Rest(b, dt, b.Mood == Mood.Look && there && b.Far < 50f ? ToWalker(b) : (float?)null);
                    if (b.Timer > 0f) return;
                    if (BearSleeps && homeFar < 12f)
                    {
                        b.Turn(Mood.Sleep, 30f);
                        return;
                    }
                    if (random.NextDouble() < .3)
                    {
                        b.Turn(b.Mood == Mood.Idle ? Mood.Look : Mood.Idle, Range(3f, 7f));
                        return;
                    }
                    Vector2 around = BearSleeps ? den.Home : den.Spot;
                    Vector2 off = around - Flat(b.At);
                    // Far from where its round has it: a long leg towards there.
                    if (off.magnitude > 35f) around = Flat(b.At) + off.normalized * 28f;
                    for (int i = 0; i < 6; i++)
                    {
                        Vector2 at = around + Way(Range(0f, 360f)) * Range(2f, BearSleeps ? 7f : 22f);
                        if (!Footing.Open(at.x, at.y, b.Nature.Girth, false, 26f)) continue;
                        b.Goal = at;
                        b.Turn(Mood.Walk, 8f + (at - Flat(b.At)).magnitude / b.Nature.Walk * 1.4f);
                        return;
                    }
                    b.Timer = 2f;
                    return;
            }
        }

        private void GoHome(Beast b, Den den)
        {
            den.Nerve = 0f;
            b.Goal = den.Home + Way(Range(0f, 360f)) * 4f;
            b.Call = 40f;
            b.Turn(Mood.Leave, 10f + (b.Goal - Flat(b.At)).magnitude / Amble * 1.4f);
        }

        /// <summary>Fish and berries come before everything else.</summary>
        private bool Eats(Beast b, Den den, float dt)
        {
            if (den.Meal != null && den.Meal.Left <= 0f && b.Mood != Mood.Eat) den.Meal = null;
            if (den.Meal == null && b.Mood != Mood.Sleep && b.Mood != Mood.Leave) den.Meal = Smells(b.At, 22f);
            if (den.Meal == null) return false;
            Food meal = den.Meal;
            float far = (Flat(meal.At) - Flat(b.At)).magnitude;
            if (b.Mood == Mood.Eat && b.HasGoal)
            {
                Rest(b, dt, far > .5f ? Toward(meal.At.x - b.At.x, meal.At.z - b.At.z) : (float?)null);
                meal.Left = Mathf.Max(0f, Mathf.Min(meal.Left, b.Timer / 8f));
                if (b.Timer > 0f) return true;
                meal.Left = 0f;
                meal.Eaten = true;
                den.Meal = null;
                den.Full = 300f;
                b.HasGoal = false;
                Say("ate", b);
                GoHome(b, den);
                return true;
            }
            den.Nerve = 0f;
            if (far < 1.3f)
            {
                b.HasGoal = true; // it has the food before it, not only berries on a bush
                b.Turn(Mood.Eat, 8f);
                return true;
            }
            b.HasGoal = false;
            if (b.Mood != Mood.Walk) b.Turn(Mood.Walk, 40f);
            bool way = Go(b, Toward(meal.At.x - b.At.x, meal.At.z - b.At.z), far > 9f ? 4.3f : Amble, dt);
            if (!way && b.Stuck > 1.2f || b.Timer < 0f)
            {
                meal.Left = 0f; // out of its reach: it gives it up
                den.Meal = null;
                GoHome(b, den);
            }
            return true;
        }
    }
}
