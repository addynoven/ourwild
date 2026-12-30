using System;
using System.Collections;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// One step of the player: runs a routine, and the routines it yields, within a time limit. A routine ends
    /// the step as failed with <c>yield return new Trial.Failed("why")</c>; so does anything it throws.
    /// </summary>
    public sealed class Trial
    {
        public sealed class Failed
        {
            public readonly string Why;
            public Failed(string why) => Why = why;
        }

        private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        private readonly float limit;
        private float began = float.NaN;

        public Trial(IEnumerator body, float limit)
        {
            stack.Push(body);
            this.limit = limit;
        }

        public bool Ok { get; private set; }
        public string Why { get; private set; } = "";
        public float Seconds { get; private set; }
        /// <summary>What was thrown, if anything.</summary>
        public Exception Thrown { get; private set; }
        /// <summary>What to hand on to the engine after <see cref="Next"/> said true.</summary>
        public object Current { get; private set; }

        /// <summary>One frame at this time in seconds. False when the step is over.</summary>
        public bool Next(float now)
        {
            if (float.IsNaN(began)) began = now;
            Seconds = now - began;
            if (stack.Count == 0) return false;
            if (Seconds > limit) return End(false, $"took longer than {(int)limit} s");
            while (true)
            {
                IEnumerator top = stack.Peek();
                bool moved;
                try
                {
                    moved = top.MoveNext();
                }
                catch (Exception e)
                {
                    Thrown = e;
                    return End(false, e.GetType().Name + ": " + e.Message);
                }
                if (!moved)
                {
                    stack.Pop();
                    if (stack.Count == 0) return End(true, Why);
                    continue;
                }
                switch (top.Current)
                {
                    case Failed failed: return End(false, failed.Why);
                    case IEnumerator inner:
                        stack.Push(inner);
                        continue;
                    default:
                        Current = top.Current;
                        return true;
                }
            }
        }

        private bool End(bool ok, string why)
        {
            Ok = ok;
            Why = why;
            stack.Clear();
            Current = null;
            return false;
        }
    }
}
