// What fingers mean, without any engine: the same rules as the web page's touch.js.
using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// One finger paints, two move, turn and zoom. The brush waits a moment, so that two fingers coming
    /// down one after the other leave no dab. Places are pixels, times seconds.
    /// </summary>
    public sealed class PaintGesture
    {
        private const float Wait = .11f;

        /// <summary>How far a finger may slip and still not be a brush.</summary>
        public float Slip = 9f;

        /// <summary>"down", "drag", "up" with a place.</summary>
        public Action<string, float, float> Pointer;
        /// <summary>Moved by x and y, spread by a factor, turned by degrees (clockwise with y downward).</summary>
        public Action<float, float, float, float> Pinch;

        private readonly List<int> ids = new List<int>();
        private readonly Dictionary<int, (float x, float y)> fingers = new Dictionary<int, (float, float)>();
        private int first = -1;
        private (float x, float y) came;
        private float cameAt;
        private bool painting, two;
        private (float x, float y, float far, float turn) last;

        private (float x, float y, float far, float turn) Pair()
        {
            (float x, float y) a = fingers[ids[0]], b = fingers[ids[1]];
            float dx = b.x - a.x, dy = b.y - a.y;
            return ((a.x + b.x) / 2f, (a.y + b.y) / 2f, (float)Math.Sqrt(dx * dx + dy * dy), (float)Math.Atan2(dy, dx));
        }

        private void Start()
        {
            painting = true;
            Pointer("down", came.x, came.y);
            if (fingers.TryGetValue(first, out var p) && (p.x != came.x || p.y != came.y)) Pointer("drag", p.x, p.y);
        }

        public void Down(int id, float x, float y, float now)
        {
            if (!fingers.ContainsKey(id)) ids.Add(id);
            fingers[id] = (x, y);
            if (ids.Count == 1)
            {
                first = id;
                came = (x, y);
                cameAt = now;
                two = false;
                return;
            }
            if (painting)
            {
                if (fingers.TryGetValue(first, out var p)) Pointer("up", p.x, p.y);
                painting = false;
            }
            two = true;
            first = -1;
            last = Pair();
        }

        public void Move(int id, float x, float y, float now)
        {
            if (!fingers.TryGetValue(id, out var had) || (had.x == x && had.y == y)) return;
            fingers[id] = (x, y);
            if (two)
            {
                if (ids.Count < 2) return;
                var next = Pair();
                float turn = next.turn - last.turn;
                turn = (float)Math.Atan2(Math.Sin(turn), Math.Cos(turn));
                Pinch(next.x - last.x, next.y - last.y, last.far > 0f ? next.far / last.far : 1f, turn * 180f / (float)Math.PI);
                last = next;
            }
            else if (painting) Pointer("drag", x, y);
            else if (first == id && (now - cameAt >= Wait || (x - came.x) * (x - came.x) + (y - came.y) * (y - came.y) > Slip * Slip)) Start();
        }

        /// <summary>A finger held still paints too.</summary>
        public void Tick(float now)
        {
            if (first >= 0 && !painting && !two && now - cameAt >= Wait * 2f) Start();
        }

        public void Up(int id, float x, float y, bool cancelled = false)
        {
            if (!fingers.Remove(id)) return;
            ids.Remove(id);
            if (two)
            {
                if (ids.Count == 0) two = false;
                else if (ids.Count >= 2) last = Pair();
                return;
            }
            if (cancelled && !painting)
            {
                first = -1;
                return;
            }
            if (first == id && !painting) Start(); // a tap is a dab
            if (painting) Pointer("up", x, y);
            painting = false;
            first = -1;
        }
    }

    /// <summary>The stick: where the thumb is from where the stick lies. Far out runs.</summary>
    public static class ThumbStick
    {
        /// <summary>dy grows downward, as on a screen; the answer's y is forward.</summary>
        public static (float x, float y, bool run, float knobX, float knobY) Of(float dx, float dy, float reach)
        {
            float far = (float)Math.Sqrt(dx * dx + dy * dy) / reach;
            if (far < .18f) return (0f, 0f, false, dx, dy);
            float k = far > 1f ? 1f / far : 1f;
            return (dx * k / reach, -dy * k / reach, far > .95f, dx * k, dy * k);
        }
    }
}
