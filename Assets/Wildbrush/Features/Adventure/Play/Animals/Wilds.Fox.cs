using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>The one fox: how it comes, watches, eats, follows, leads and sleeps on the deck, by how far the friendship is.</summary>
    internal sealed partial class Wilds
    {
        private static readonly PlaceType[] secrets =
            { PlaceType.Ruin, PlaceType.Cave, PlaceType.MushroomWood, PlaceType.BerryPatch, PlaceType.Camp, PlaceType.FoxDen, PlaceType.RadioTower };

        public Beast Fox { get; private set; }
        /// <summary>The place it leads to, while it does.</summary>
        public MapPlace? Leads { get; private set; }

        private float foxIn = 12f, foxStay, foxWatched, foxQuiet, foxWith, foxSmells, leadFor;
        private bool foxMoves;
        private Food foxMeal;

        private bool FoxSleeps => Between(21f, 8f);

        private void FoxCome(float dt)
        {
            if (Fox != null) return;
            foxIn -= dt;
            if (foxIn > 0f || Room <= 0 || Without.Contains(Species.Fox)) return;
            foxIn = 3f;
            if (Friends.AtHome && FoxSleeps && Footing.HasHome)
            {
                Vector3 bed = Footing.OfHome(4.7f, 0f, 5.7f);
                float far = (Flat(bed) - Flat(Walker.At)).magnitude;
                if (far < 110f && (Walker.Away || Unseen(bed.x, bed.z, 70f)))
                {
                    Begin(bed.x, bed.z, Mood.Curl, 30f);
                    Fox.Pose = "LieDown";
                    Fox.Down = 1f;
                    foxStay = 200f;
                    return;
                }
            }
            if (Walker.Away) return;
            bool known = Friends.Known;
            if (!(known ? Friends.WillFollow ? Between(4.5f, 22f) : Between(16f, 22f) || Between(4.5f, 9.5f) : Between(17f, 22f) || Between(4.5f, 6.3f))) return;
            for (int i = 0; i < 10; i++)
            {
                // The first eyes shine where one looks; later it comes out of the woods unseen.
                float yaw = known ? Range(0f, 360f) : Walker.Yaw + Range(-42f, 42f);
                Vector2 at = Flat(Walker.At) + Way(yaw) * (known ? Range(32f, 46f) : Range(23f, 31f));
                if (!Footing.Open(at.x, at.y, .3f, false, 3f)) continue;
                if (known ? !Unseen(at.x, at.y, 60f) : world.Cover(at.x, at.y) < .15f && i < 8) continue;
                Begin(at.x, at.y, known ? Mood.Look : Mood.Eyes, known ? 1f : 20f);
                foxStay = Range(110f, 200f) * (Friends.WillFollow ? 1.6f : 1f);
                return;
            }
        }

        private void Begin(float x, float z, Mood mood, float seconds)
        {
            Fox = Add(Species.Fox, x, z);
            Fox.Yaw = Fox.Heading = ToWalker(Fox);
            Fox.Turn(mood, seconds);
            foxWatched = foxQuiet = foxWith = leadFor = 0f;
            foxMeal = null;
            foxMoves = false;
            Leads = null;
        }

        /// <summary>Does the walker look at it?</summary>
        internal bool Watched(Beast b, float within = 24f) =>
            !Walker.Away && Mathf.Abs(Mathf.DeltaAngle(Walker.Yaw, Toward(b.At.x - Walker.At.x, b.At.z - Walker.At.z))) < within;

        private void FoxAct(Beast b, float dt)
        {
            foxStay -= dt;
            b.Call -= dt;
            if (b.Mood == Mood.Eyes)
            {
                Rest(b, dt);
                if (Watched(b)) foxWatched += dt;
                if (foxWatched > 2.2f && !Friends.Known)
                {
                    Friends.Saw();
                    Say("eyes", b);
                    b.Timer = Mathf.Min(b.Timer, 3.5f);
                }
                if (b.Far < 16f || Walker.Running && b.Far < 24f || Walker.Away) b.Timer = Mathf.Min(b.Timer, .35f);
                if (b.Timer > 0f) return;
                b.Gone = true;
                foxIn = Range(45f, 90f);
                return;
            }

            b.Unease = Mathf.Max(0f, b.Unease - .15f * dt);
            bool runAt = Walker.Running && !Walker.Away && b.Mood != Mood.Follow && Leads == null && !Friends.WillFollow && b.Far < 12f;
            if ((runAt || b.Unease >= 1f) && b.Mood != Mood.Flee)
            {
                if (runAt)
                {
                    Friends.Scared();
                    threat = Walker.At;
                }
                foxMeal = null;
                Leads = null;
                b.Turn(Mood.Flee, Range(3f, 4.5f));
                Say("ran", b);
            }
            if (b.Mood == Mood.Flee)
            {
                Go(b, Toward(b.At.x - threat.x, b.At.z - threat.z), b.Nature.Hurry, dt);
                if (b.Timer > 0f || (Flat(b.At) - Flat(threat)).magnitude < b.Nature.Safe * .8f) return;
                b.Unease = 0f;
                if (!Friends.WillFollow) foxStay = 0f;
                b.Turn(Mood.Look, 3f);
                return;
            }

            if (b.Mood == Mood.Curl)
            {
                bool bed = Footing.HasHome && (Flat(b.At) - Footing.Home).magnitude < 10f;
                bool wakes = bed ? !FoxSleeps && b.Timer < 0f || Between(5.5f, 21f) && !Walker.Away && b.Far < 6f && b.For > 2f : b.Timer < 0f;
                if (!wakes)
                {
                    Settle(b, "LieDown", dt);
                    return;
                }
                if (!Rise(b, dt)) return;
                foxStay = Mathf.Max(foxStay, 200f);
                b.Turn(Mood.Look, 2f);
                return;
            }
            if (b.Mood == Mood.Play)
            {
                if (Rise(b, dt)) Rest(b, dt);
                else b.Timer = 2f;
                if (b.Timer < 0f) b.Turn(Mood.Look, 1f);
                return;
            }

            if (FoxEats(b, dt)) return;
            if (Leads.HasValue && FoxLeads(b, dt)) return;

            if (foxStay < 0f || Walker.Away && b.Far > 12f)
            {
                // Off into the woods again, at an easy trot.
                if (b.Mood != Mood.Leave) b.Turn(Mood.Leave, 40f);
                Go(b, ToWalker(b) + 180f + (b.Seed - .5f) * 80f, b.Nature.Trot, dt);
                if (b.Far > 62f || b.Far > 30f && Unseen(b.At.x, b.At.z) || b.Timer < 0f && b.Far > 26f)
                {
                    b.Gone = true;
                    foxIn = Range(60f, 140f);
                }
                return;
            }
            if (Friends.WillFollow)
            {
                foxWith += b.Far < 14f ? dt : 0f;
                if (Friends.AtHome && !Friends.LedToday && foxWith > 14f && Between(6.5f, 19f) && Secret(out MapPlace place))
                {
                    Leads = place;
                    leadFor = 0f;
                    foxMoves = false;
                    Say("yip", b);
                    return;
                }
                if (!Walker.Still || b.Far > 9f || foxMoves)
                {
                    foxMoves = b.Far > (Walker.Still ? 3.4f : 4.6f);
                    if (foxMoves)
                    {
                        b.Mood = Mood.Follow;
                        // Beside and a little behind, never under one's feet.
                        Vector2 side = Flat(Walker.At) + Way(Walker.Yaw + (b.Seed < .5f ? -125f : 125f)) * 2.4f;
                        float pace = Mathf.Clamp(Walker.Speed + (b.Far - 5f) * .35f, b.Nature.Walk * 1.2f, b.Nature.Hurry);
                        Go(b, Toward(side.x - b.At.x, side.y - b.At.z), pace, dt);
                        return;
                    }
                    if (!Walker.Still)
                    {
                        b.Mood = Mood.Follow;
                        if (Rise(b, dt)) Rest(b, dt);
                        return;
                    }
                }
            }
            Watches(b, dt);
        }

        /// <summary>It keeps its distance, comes a little nearer when it may, and sits and looks.</summary>
        private void Watches(Beast b, float dt)
        {
            float keeps = Friends.Keeps(Walker.Low) * (1f - .3f * Mathf.Clamp01(Calm));
            if (b.Far < keeps * .62f && !Friends.AtHome)
            {
                b.Turn(Mood.Walk, 1f);
                Go(b, ToWalker(b) + 180f, b.Far < keeps * .35f || Walker.Speed > 2f ? b.Nature.Trot : .7f, dt);
                return;
            }
            foxMoves = b.Far > keeps * (foxMoves ? 1.08f : 1.4f);
            if (foxMoves)
            {
                b.Turn(Mood.Walk, 1f);
                Go(b, ToWalker(b), b.Far > keeps + 11f ? b.Nature.Trot : .65f, dt);
                return;
            }
            float off = Mathf.Abs(Mathf.DeltaAngle(b.Yaw, ToWalker(b)));
            if (b.Mood != Mood.Sit && b.Mood != Mood.Beg)
            {
                // First it turns to the walker, then it sits.
                if (b.Mood != Mood.Look) b.Turn(Mood.Look, .8f);
                if (!Rise(b, dt)) return;
                Rest(b, dt, ToWalker(b));
                if (b.Timer < 0f && off < 30f && b.Speed < .02f) b.Turn(Mood.Sit, 10f);
                return;
            }
            if (off > 80f)
            {
                if (Rise(b, dt)) b.Turn(Mood.Look, .4f);
                return;
            }
            bool sits = Settle(b, "Sit", dt);
            b.Mood = sits && Friends.Close && b.Far < 3f && Walker.Still ? Mood.Beg : Mood.Sit;
            if (sits && Walker.Low && b.Far < keeps * 1.7f + 2f && (foxQuiet += dt) > 15f)
            {
                foxQuiet = -999f;
                Friends.Quiet();
                Say("sat", b);
            }
        }

        private bool FoxEats(Beast b, float dt)
        {
            if (b.Mood == Mood.Eat)
            {
                Rest(b, dt);
                if (foxMeal != null) foxMeal.Left = Mathf.Min(foxMeal.Left, Mathf.Max(0f, b.Timer / 4.5f));
                if (b.Timer > 0f) return true;
                if (foxMeal != null)
                {
                    foxMeal.Left = 0f;
                    foxMeal.Eaten = true;
                }
                foxMeal = null;
                Friends.Fed();
                foxStay = Mathf.Max(foxStay, 45f);
                Say("ate", b);
                b.Turn(Friends.Trust > .3 ? Mood.Play : Mood.Look, 2f);
                return true;
            }
            foxSmells -= dt;
            if (foxMeal == null && foxSmells <= 0f)
            {
                foxSmells = .5f;
                foxMeal = Smells(b.At, 48f);
                if (foxMeal != null && !MayStand(b, foxMeal.At.x, foxMeal.At.z)) foxMeal = null;
            }
            if (foxMeal == null) return false;
            if (foxMeal.Left <= 0f)
            {
                foxMeal = null;
                return false;
            }
            float near = Walker.Away ? 99f : (Flat(foxMeal.At) - Flat(Walker.At)).magnitude;
            float bold = Mathf.Lerp(9f, .8f, (float)Friends.Trust / .6f) * (Walker.Low ? .55f : 1f);
            // Too near to the food for its taste: it waits and looks from one to the other.
            if (near < bold) return false;
            foxStay = Mathf.Max(foxStay, 20f);
            float far = (Flat(foxMeal.At) - Flat(b.At)).magnitude;
            if (far < .5f)
            {
                b.Turn(Mood.Eat, 4.5f);
                return true;
            }
            b.Mood = Mood.Walk;
            bool way = Go(b, Toward(foxMeal.At.x - b.At.x, foxMeal.At.z - b.At.z), far > 9f ? b.Nature.Trot : far > 3f ? .75f : .5f, dt);
            if (!way && b.Stuck > 1.2f)
            {
                foxMeal = null;
                foxSmells = 15f;
            }
            return true;
        }

        /// <summary>The nearest place of the map the walker has not been to, best one that can be reached dry.</summary>
        internal bool Secret(out MapPlace best)
        {
            best = default;
            Vector2 me = Flat(Walker.At);
            float least = float.PositiveInfinity;
            foreach (MapPlace place in world.Spots)
            {
                if (System.Array.IndexOf(secrets, place.Type) < 0) continue;
                var at = new Vector2(place.X, place.Z);
                float far = (at - me).magnitude;
                if (far < 35f || far > 420f || Been(at)) continue;
                if (!Footing.Straight(me, at)) far += 500f;
                if (far >= least) continue;
                least = far;
                best = place;
            }
            return least < 500f;
        }

        private bool Been(Vector2 at) =>
            world.WasSeen(Mathf.FloorToInt((at.x + world.Half) / WorldData.SeenCell), Mathf.FloorToInt((at.y + world.Half) / WorldData.SeenCell));

        private bool FoxLeads(Beast b, float dt)
        {
            MapPlace place = Leads.Value;
            var at = new Vector2(place.X, place.Z);
            float left = (at - Flat(b.At)).magnitude, near = Mathf.Max(6f, place.Radius + 3f);
            leadFor += dt;
            foxStay = Mathf.Max(foxStay, 60f);
            if (left < near)
            {
                if (b.Far > 12f)
                {
                    Waits(b, dt);
                    return true;
                }
                Friends.Led();
                Arrived = place;
                Leads = null;
                Say("arrived", b);
                if (Rise(b, dt)) b.Turn(Mood.Play, 4f);
                return true;
            }
            if (leadFor > 480f || b.Far > 70f)
            {
                Leads = null;
                foxWith = -120f;
                return false;
            }
            // Some way ahead, then it waits and looks back until one has come.
            foxMoves = b.Far < (foxMoves ? 13f : 7.5f);
            if (!foxMoves)
            {
                Waits(b, dt);
                return true;
            }
            b.Mood = Mood.Lead;
            Go(b, Toward(at.x - b.At.x, at.y - b.At.z), Mathf.Clamp(Walker.Speed + .7f, b.Nature.Trot, 5f), dt);
            return true;
        }

        /// <summary>Where it has just led to.</summary>
        public MapPlace Arrived { get; private set; }

        private void Waits(Beast b, float dt)
        {
            if (b.Mood != Mood.Look) b.Turn(Mood.Look, 6f);
            if (Rise(b, dt)) Rest(b, dt, ToWalker(b));
            if (b.Call > 0f || b.For < 5f) return;
            b.Call = 11f;
            Say("yip", b);
        }

        /// <summary>May one touch it now?</summary>
        public bool Touchable => Fox != null && Friends.Close && Fox.Far < 2.4f && Fox.Speed < .1f && Fox.Mood != Mood.Flee && Fox.Mood != Mood.Eat;

        /// <summary>A hand on its back: it lies down and curls up beside one.</summary>
        public void Stroke()
        {
            if (Fox == null) return;
            Friends.Stroked();
            foxStay = Mathf.Max(foxStay, 60f);
            Fox.Turn(Mood.Curl, 16f);
            Say("sat", Fox);
        }
    }
}
