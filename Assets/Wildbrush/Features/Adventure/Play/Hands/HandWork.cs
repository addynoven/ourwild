using System;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// What the hands are at: which thing is up, which deed runs, when it meets what it is done to, and what
    /// may end it. No scene, only time: <see cref="Hands"/> shows it.
    /// </summary>
    public sealed class HandWork
    {
        /// <summary>One thing goes down and the next comes up in 0.35 s together.</summary>
        public const float Down = .15f, Up = .2f;
        private const float Blend = .15f;
        /// <summary>Someone who came walking and presses E does not walk away yet.</summary>
        private const float Grace = .3f;

        private Action touch, done;
        private bool begun, goesOn;
        private int hits, strokes;
        private float end;
        private float walked;
        private string with;

        /// <summary>The thing now seen in the hand, or null.</summary>
        public string Shown { get; private set; }
        /// <summary>0 out of sight to 1 before the eye.</summary>
        public float Raised { get; private set; }
        /// <summary>The deed that runs, or null.</summary>
        public Deed Now { get; private set; }
        /// <summary>The deed the arms show: the last one too, while it fades.</summary>
        public Deed Acting { get; private set; }
        /// <summary>Seconds into its action, and how much of it shows.</summary>
        public float Clip { get; private set; }
        public float Weight { get; private set; }
        public bool Busy => Now != null;
        public bool Rooted => Now != null && Now.Roots;

        /// <summary>With every hit, before the deed's own touch.</summary>
        public event Action<Deed> Met;

        /// <summary>
        /// Begin a deed. <paramref name="touch"/> runs with every hit of it, <paramref name="done"/> once at its end,
        /// also when it ends early. False while another runs.
        /// </summary>
        /// <param name="strong">Arms so much stronger than always need fewer strokes: 0, or a share like .25.</param>
        /// <param name="with">In the hand meanwhile, instead of the deed's own tool: the meal one eats.</param>
        public bool Begin(Deed deed, Action touch = null, Action done = null, float strong = 0f, string with = null)
        {
            if (deed == null || Now != null) return false;
            Now = deed;
            this.touch = touch;
            this.done = done;
            this.with = with ?? deed.Tool;
            begun = false;
            hits = 0;
            strokes = deed.Strokes(strong);
            end = strokes < deed.Hits.Length ? deed.From + strokes * deed.Stroke : deed.End;
            walked = 0f;
            return true;
        }

        /// <summary>End a deed that may be left. False when it may not.</summary>
        public bool Leave()
        {
            if (Now == null) return true;
            if (!Now.Leaves) return false;
            Finish();
            return true;
        }

        /// <param name="wanted">The tool that is to be in the hand, or null.</param>
        /// <param name="walking">On the move by one's own feet.</param>
        public void Tick(float step, string wanted, bool walking)
        {
            walked = walking ? walked + step : 0f;
            if (Now != null && Now.Leaves && walked > Grace) Finish();

            string carry = Now != null ? with : wanted;
            if (Shown != carry)
            {
                // The old thing goes down first.
                Raised = Mathf.MoveTowards(Raised, 0f, step / Down);
                if (Raised > 0f)
                {
                    Weight = Mathf.MoveTowards(Weight, 0f, step / Blend);
                    return;
                }
                Shown = carry;
                Weight = 0f;
            }
            Raised = Mathf.MoveTowards(Raised, Shown != null || Now != null ? 1f : 0f, step / Up);

            if (Now == null)
            {
                Weight = Mathf.MoveTowards(Weight, 0f, step / Blend);
                return;
            }
            if (!begun)
            {
                // The deed before fades out first, unless this one goes on where it ended.
                if (Weight > 0f && !(Acting == Now && Now.Loops))
                {
                    Weight = Mathf.MoveTowards(Weight, 0f, step / Blend);
                    return;
                }
                begun = true;
                goesOn = Weight > 0f;
                Acting = Now;
                Clip = Now.From;
            }
            Weight = Mathf.MoveTowards(Weight, 1f, step / Blend);
            Clip = Mathf.Min(Clip + step * Now.Speed, end);
            Deed deed = Now;
            while (hits < strokes && Clip >= deed.Hits[hits])
            {
                hits++;
                Met?.Invoke(deed);
                touch?.Invoke();
                if (Now != deed) return;
            }
            if (Clip >= end) Finish();
        }

        private void Finish()
        {
            Action after = done;
            Now = null;
            touch = done = null;
            after?.Invoke(); // may begin the next deed
        }

        /// <summary>
        /// How far the hand is on its way to the thing: 0 at the start, 1 when it meets it, and back to 0.
        /// </summary>
        public float Toward
        {
            get
            {
                if (Acting == null || Acting.Hits.Length == 0) return 0f;
                float first = Acting.Hits[0];
                if (Acting.Stays || Acting.Hits.Length > 1) return goesOn ? Weight : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Acting.From, first, Clip)) * Weight;
                float there = Mathf.InverseLerp(Acting.From, first, Clip), back = Mathf.InverseLerp(first + .08f, Acting.End, Clip);
                return Mathf.SmoothStep(0f, 1f, there) * (1f - Mathf.SmoothStep(0f, 1f, back)) * Weight;
            }
        }
    }
}
