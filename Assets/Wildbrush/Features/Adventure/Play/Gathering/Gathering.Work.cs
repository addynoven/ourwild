using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // Dead wood under the axe, boulders under the pick: one press, three strokes, and it lies there.
    public sealed partial class Gathering
    {
        private const int Strokes = 3;
        /// <summary>Without hands a stroke takes this long; with hands one waits at most so long for them.</summary>
        private const float StrokeTime = .55f, Patience = 3f, TooFar = 4.5f;

        private sealed class Job
        {
            public Lying On;
            public bool Swinging;
            public float Waits;
            /// <summary>A dead tree's count as this press began.</summary>
            public int Used;
        }

        private Job work;

        private static string ToolFor(GrownBy by) => by == GrownBy.Axe ? "axe" : "pick";

        private bool Has(string tool) => Play.Me.Held == tool || Play.Me.Bag.Count(tool) > 0 || Play.Get<IHands>()?.Held == tool;

        private void Begin(Lying one)
        {
            string tool = ToolFor(one.By);
            if (!Has(tool))
            {
                Play.Say(tool == "axe" ? "Dry and dead. An axe would do it." : "Too big to carry. A pick would split it.", 3f);
                return;
            }
            var hands = Play.Get<IHands>();
            if (hands != null && hands.Held != tool) hands.Hold(tool);
            work = new Job { On = one, Used = one.Used };
        }

        private void Work(float step, Vector3 feet)
        {
            Job job = work;
            if (job == null) return;
            if (job.On.Empty || job.On.Away(feet.x, feet.z) > TooFar)
            {
                work = null;
                return;
            }
            if (job.Swinging) return;
            job.Waits += step;
            var hands = Play.Get<IHands>();
            if (hands == null)
            {
                if (job.Waits < StrokeTime) return;
                job.Waits = 0f;
                Hit(job);
                return;
            }
            // The hands may still be taking the tool: ask again until they are free. One deed is all the
            // strokes: touch comes at each of them, done once at the end, also when it was broken off.
            job.Swinging = true;
            if (hands.Do(job.On.By == GrownBy.Axe ? "chop" : "mine", job.On.Point(feet), () => Hit(job), () => Ended(job))) return;
            job.Swinging = false;
            if (job.Waits > Patience) work = null;
        }

        /// <summary>Broken off before it gave: the strokes so far stay in the wood.</summary>
        private void Ended(Job job)
        {
            if (work == job) work = null;
        }

        private void Hit(Job job)
        {
            if (work != job) return;
            Lying one = job.On;
            // Somebody else finished this very press: two who chop at once count once.
            if (one.Dead && one.Used != job.Used)
            {
                work = null;
                one.Hits = 0;
                return;
            }
            Vector3 feet = Play.Walker.Position, at = one.Point(feet), back = feet - at;
            back.y = 0f;
            chips.Burst(one.By == GrownBy.Axe ? ChipKind.Wood : ChipKind.Stone, at, back.normalized, feet.y, 9);
            view.Shake(one);
            bool tree = one.Dead && !one.Felled;
            // The notch is on the side of whoever began it.
            if (tree && one.Hits == 0 && DeadTree.Done(one.Used) == 0) one.CutYaw = Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg;
            // A strong meal saves a stroke, by the same count as the hands have.
            one.Strokes = Mathf.Clamp(Mathf.FloorToInt(Strokes * (1f - Play.Kind("strong")) + .001f), 1, Strokes);
            bool gives = ++one.Hits >= one.Strokes;
            if (tree) view.Notch(one);
            if (!gives) return;
            one.Hits = 0;
            work = null;
            if (one.Dead && !DeadTree.Old(one.Used)) PressDone(one, at, back.normalized);
            else Give(one, at, back.normalized);
        }

        /// <summary>One press done on a dead tree: three into the standing one, then it falls; two on the trunk.</summary>
        private void PressDone(Lying one, Vector3 at, Vector3 back)
        {
            int done = DeadTree.Done(one.Used);
            float way = done == 0 ? one.CutYaw : done == DeadTree.Standing - 1 ? FallWay(one, back) : DeadTree.Way(one.Used);
            one.Used = DeadTree.Next(one.Used, way);
            picks.Set(one.Key, Play.State.Day, one.Used);
            if (done < DeadTree.Standing)
            {
                // No wood has given way, whatever the ear made of the strokes.
                Sounds.Cue("wood_holds");
                if (done == DeadTree.Standing - 1)
                {
                    if (looked == one) looked = null;
                    solids.Near.Remove(one);
                    view.Fall(one, true);
                    // In the same frame the forest lets go of it.
                    if (one.Living) Refell();
                }
            }
            else
            {
                Logs(one, at, back);
                if (DeadTree.IsGone(one.Used))
                {
                    if (looked == one) looked = null;
                    solids.Near.Remove(one);
                    view.Clear(one);
                }
                else view.Shake(one);
            }
            Play.Studio.KeepSoon();
        }

        /// <summary>What one press on a lying trunk gives, thrown to the side one stands on.</summary>
        private void Logs(Lying one, Vector3 at, Vector3 back)
        {
            Vector3 along = Quaternion.Euler(0f, one.FallYaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, along);
            if (Vector3.Dot(side, back) < 0f) side = -side;
            int pieces = Mathf.Max(1, Mathf.FloorToInt(DeadTree.Wood(one.Count, Perks.Yield(Play.State, one.Item)) * (one.Young ? .5f : 1f) + (float)Play.Random.NextDouble()));
            for (int i = 0; i < pieces; i++)
            {
                Vector3 to = at + side * (.75f + .3f * (i % 2)) + along * ((i - (pieces - 1) / 2f) * .3f);
                Drop(one.Item, 1, to, at + Vector3.up * .25f);
            }
        }

        /// <summary>
        /// For the film: one press of a friend's axe at a standing tree, as <see cref="PressDone"/> counts them, the
        /// last of which takes it down the way told. True once it falls.
        /// </summary>
        internal bool ChoppedFor(Lying one, Vector3 feet, float way)
        {
            if (!one.Dead || one.Felled) return false;
            Vector3 at = one.Point(feet), back = feet - at;
            back.y = 0f;
            chips.Burst(ChipKind.Wood, at, back.normalized, feet.y, 9);
            view.Shake(one);
            int done = DeadTree.Done(one.Used);
            if (done == 0) one.CutYaw = Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg;
            view.Notch(one);
            one.Used = DeadTree.Next(one.Used, done == DeadTree.Standing - 1 ? way : one.CutYaw);
            picks.Set(one.Key, Play.State.Day, one.Used);
            if (done < DeadTree.Standing - 1) return false;
            solids.Near.Remove(one);
            view.Fall(one, true);
            if (one.Living) Refell();
            return true;
        }

        /// <summary>Away from the player and to the side where less stands in the way.</summary>
        private float FallWay(Lying one, Vector3 back)
        {
            float away = Mathf.Atan2(-back.x, -back.z) * Mathf.Rad2Deg, length = one.Long;
            living.Clear();
            Scatter.Trees(Play.World, one.At.x - length - 2f, one.At.z - length - 2f, length * 2f + 4f, living);
            bool cabin = Spots.First(Play.World, PlaceType.Cabin, out MapPlace home);
            float house = cabin ? Mathf.Max(9.5f, home.Radius) : 0f;
            bool Blocked(float x, float z)
            {
                if (Play.World.Underwater(x, z) || (cabin && (x - home.X) * (x - home.X) + (z - home.Z) * (z - home.Z) < house * house)) return true;
                foreach (Thing thing in Play.World.Things)
                    if (thing.Kind == ThingKind.Pier && Things.OnDeck(thing, x, z))
                        return true;
                foreach (Plant tree in living)
                    if ((tree.X - x) * (tree.X - x) + (tree.Z - z) * (tree.Z - z) < .8f)
                        return true;
                return false;
            }
            return DeadTree.Side(away, way => DeadTree.Free(one.At.x, one.At.z, way, length, Blocked), (one.Key & 1) == 0);
        }

        /// <summary>It gives: three pieces lie there to be picked up, and in the end only the stump is left.</summary>
        private void Give(Lying one, Vector3 at, Vector3 back)
        {
            picks.Take(one.Key, Play.State.Day);
            one.Used++;
            Vector3 aside = Vector3.Cross(Vector3.up, back);
            // A finer axe or pick brings more.
            int pieces = Mathf.Max(1, Mathf.FloorToInt(one.Count * Perks.Yield(Play.State, one.Item) + (float)Play.Random.NextDouble()));
            for (int i = 0; i < pieces; i++)
            {
                Vector3 to = at + back * (.55f + .12f * (i % 2)) + aside * ((i - (pieces - 1) / 2f) * .5f);
                Drop(one.Item, 1, to, at + Vector3.up * .25f);
            }
            if (one.Used < one.Times) view.Shake(one);
            else
            {
                if (looked == one) looked = null;
                solids.Near.Remove(one);
                view.Leave(one, one.By == GrownBy.Axe && one.Half <= 0f ? Leaving.Falls : Leaving.Sinks, Play.Walker.Position);
            }
            Play.Studio.KeepSoon();
        }
    }
}
