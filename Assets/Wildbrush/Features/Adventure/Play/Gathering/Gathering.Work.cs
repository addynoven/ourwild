using UnityEngine;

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
            if (one.By == GrownBy.Axe) TellDeadOnly();
            var hands = Play.Get<IHands>();
            if (hands != null && hands.Held != tool) hands.Hold(tool);
            work = new Job { On = one };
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
            Vector3 feet = Play.Walker.Position, at = one.Point(feet), back = feet - at;
            back.y = 0f;
            chips.Burst(one.By == GrownBy.Axe ? ChipKind.Wood : ChipKind.Stone, at, back.normalized, feet.y, 9);
            view.Shake(one);
            // A strong meal saves a stroke, by the same count as the hands have.
            if (++one.Hits < Mathf.Clamp(Mathf.FloorToInt(Strokes * (1f - Play.Kind("strong")) + .001f), 1, Strokes)) return;
            one.Hits = 0;
            work = null;
            Give(one, at, back.normalized);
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
