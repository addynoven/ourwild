using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A thing somebody put down. It stays until it is picked up, and is saved.</summary>
    internal sealed class Dropped
    {
        /// <summary>Which one it is, the same for all who play together. Not saved.</summary>
        public int Id;
        public string Item;
        public int Count;
        public Vector3 At;
        public float Yaw;

        /// <summary>The nearest of this kind, or null.</summary>
        public static Dropped Nearest(List<Dropped> drops, string item, Vector3 from, float within)
        {
            Dropped best = null;
            foreach (Dropped drop in drops)
            {
                if (drop.Item != item) continue;
                float far = new Vector2(drop.At.x - from.x, drop.At.z - from.z).magnitude;
                if (far >= within) continue;
                within = far;
                best = drop;
            }
            return best;
        }

        /// <summary>One less of what lies here; with the last one the heap is gone. Null: nothing of the kind lies here.</summary>
        public static Dropped TakeOne(List<Dropped> drops, string item, Vector3 at)
        {
            Dropped drop = Nearest(drops, item, at, .5f);
            if (drop != null && --drop.Count <= 0) drops.Remove(drop);
            return drop;
        }
    }

    /// <summary>How a picked or used up thing leaves.</summary>
    internal enum Leaving
    {
        No,
        ToHand,
        Sinks,
        Falls
    }

    /// <summary>One thing near the walker as it stands in the world now: grown, put down, or on its way out.</summary>
    internal sealed class Lying
    {
        public const float HopTime = .62f, ToHandTime = .24f, SinkTime = 1.6f, FallTime = 1.9f;

        public string Item;
        public int Count = 1, Times = 1, Used, Hits;
        public GrownBy By;
        /// <summary>Its <see cref="Growth.Key"/>, or -1 for what was put down.</summary>
        public int Key = -1;
        public Dropped Drop;
        public Vector2Int Cell;
        /// <summary>Nothing more to take here until it has come back.</summary>
        public bool Empty;

        public Model Model;
        public Vector3 At;
        public float Yaw, Scale = 1f;
        /// <summary>Beyond this it is not there to be seen.</summary>
        public float Reach;
        /// <summary>Half the length of a lying trunk and how it leans with the ground, degrees.</summary>
        public float Half, Lean;
        /// <summary>Bends when looked at: stalks and leaves, not stones.</summary>
        public bool Soft;

        // ---- how it moves; a thing with nothing to do is drawn with all the others at once ----
        public bool Moving;
        public float Grow, Want, Look, Shake, Size = 1f;
        public bool Looked;
        public Vector3 From;
        public float Since;
        public bool Hops;
        public Leaving Leaving;
        public float FallYaw;

        // ---- a standing dead tree, and its trunk once it is down (see DeadTree) ----
        public bool Dead, Felled, Falling, Cracked, Thumped;
        /// <summary>A tree of the woods: the forest draws it while it stands, so here it is only a place to hit.</summary>
        public bool Living, Young;
        /// <summary>Its model's name and how thick its trunk is.</summary>
        public string Name;
        public float Trunkwide;
        /// <summary>How high it is cut, at scale 1, and how thick it is there beside the dead pine.</summary>
        public float CutAt = DeadTree.CutHeight, Thick = 1f;
        /// <summary>A tree of the woods that lay already: two presses, no fall.</summary>
        public bool Lies;
        /// <summary>Taken from the forest's drawing: ours is drawn once more after it is given back.</summary>
        public bool Borrowed;
        public bool Hidden => Living && !Felled && !Empty && !(Lies && Used > 0);
        /// <summary>This player felled it: theirs is the noise.</summary>
        public bool Mine;
        /// <summary>Where it stood, how its model was turned there, and how far over it goes.</summary>
        public Vector3 Foot;
        public float FootYaw, Final;
        /// <summary>How high the middle of the cut end lies, from the foot.</summary>
        public float EndUp;
        /// <summary>A trunk that goes into the ground keeps lying as it lay.</summary>
        public Quaternion? Sinking;
        /// <summary>Which way the notch looks before the first press is done, and the strokes a press takes.</summary>
        public float CutYaw;
        public int Strokes = 3;
        public bool Spent => Dead ? DeadTree.IsGone(Used) : Lies ? Used >= DeadTree.Gone : Used >= Times;

        public bool Shown => Model != null && Grow > .001f;
        public float High => Model == null ? 0f : Felled ? .9f * Scale * Mathf.Max(.3f, Thick) : Model.Bounds.size.y * Scale * Size;
        /// <summary>The length of the trunk, standing or lying.</summary>
        public float Long => Model == null ? 0f : Model.Bounds.max.y * Scale;
        public float WantSize => By == GrownBy.Hand || Empty || Dead || Lies ? 1f : 1f - .06f * Used;

        /// <summary>One step further. False when it has come to rest (or, leaving, is gone).</summary>
        public bool Tick(float step, Vector3 hand)
        {
            Since += step;
            if (Leaving != Leaving.No)
            {
                From = hand;
                return Since < (Leaving == Leaving.ToHand ? ToHandTime : Leaving == Leaving.Sinks ? SinkTime : FallTime + SinkTime);
            }
            Grow = Mathf.MoveTowards(Grow, Want, step / 1.1f);
            Look = Mathf.MoveTowards(Look, Looked ? 1f : 0f, step * 3f);
            Shake = Mathf.MoveTowards(Shake, 0f, step * 2.2f);
            Size = Mathf.MoveTowards(Size, WantSize, step * .1f);
            if (Hops && Since >= HopTime) Hops = false;
            if (Falling && Since >= DeadTree.Total) Falling = false;
            return Grow != Want || Look > 0f || Shake > 0f || Hops || Falling || Size != WantSize;
        }

        /// <summary>Where and how it is drawn right now.</summary>
        public Matrix4x4 Place(float now)
        {
            Vector3 at = At;
            float scale = Scale * Size, grown = Mathf.SmoothStep(0f, 1f, Grow);
            Quaternion turn = Quaternion.Euler(0f, Yaw, Lean);
            if (Sinking.HasValue) return Matrix4x4.TRS(at + Vector3.down * (Mathf.Clamp01(Since / SinkTime) * 1.1f), Sinking.Value * turn, Vector3.one * scale);
            switch (Leaving)
            {
                case Leaving.ToHand:
                {
                    float t = Mathf.Clamp01(Since / ToHandTime);
                    at = Vector3.Lerp(At, From, t * t * (3f - 2f * t));
                    return Matrix4x4.TRS(at, turn, Vector3.one * scale * Mathf.Lerp(1f, .15f, t * t));
                }
                case Leaving.Sinks:
                    return Matrix4x4.TRS(at + Vector3.down * Sunk(Since / SinkTime), turn, Vector3.one * scale);
                case Leaving.Falls:
                {
                    // Slowly over, then faster, and it lies.
                    float t = Mathf.Clamp01(Since / FallTime);
                    turn = Quaternion.AngleAxis(86f * t * t * t, Quaternion.Euler(0f, FallYaw, 0f) * Vector3.right) * turn;
                    return Matrix4x4.TRS(at + Vector3.down * Sunk((Since - FallTime) / SinkTime), turn, Vector3.one * scale);
                }
            }
            if (Felled) return Trunk(grown);
            if (Hops)
            {
                float a = Since / .38f, b = (Since - .38f) / (HopTime - .38f);
                at = Vector3.Lerp(From, At, Mathf.Clamp01(a));
                at.y = a < 1f ? Mathf.Lerp(From.y, At.y, a * a) + .5f * a * (1f - a) : At.y + .28f * b * (1f - b);
            }
            float sway = Look * (Soft ? 2.6f : 0f) + Shake * Shake * (Soft ? 9f : .7f);
            if (sway > 0f)
            {
                float pace = Shake > 0f ? 17f : 2.3f, phase = At.x * 1.7f + At.z;
                turn = Quaternion.Euler(Mathf.Sin(now * pace + phase) * sway, 0f, Mathf.Sin(now * pace * .83f + phase * 2f) * sway) * turn;
            }
            // Trunks rise out of the moss; smaller things grow.
            if (Half > 0f || By == GrownBy.Pick) at.y -= (1f - grown) * High;
            else scale *= grown;
            return Matrix4x4.TRS(at, turn, Vector3.one * scale);
        }

        /// <summary>Over about its foot, and there it lies.</summary>
        private Matrix4x4 Trunk(float grown)
        {
            float angle = Falling ? DeadTree.Angle(Since, Final) : Final;
            float over = Final > 0f ? Mathf.Clamp01(angle / Final) : 1f;
            Quaternion way = Quaternion.Euler(0f, FallYaw, 0f);
            Quaternion turn = Quaternion.AngleAxis(angle + (Falling ? DeadTree.Tremble(Since) : 0f), way * Vector3.right) * Quaternion.Euler(0f, FootYaw, 0f);
            Vector3 at = Origin(turn, over) + Vector3.up * (.04f * Shake * Mathf.Abs(Mathf.Sin(Shake * 23f)));
            at.y -= (1f - grown) * High;
            return Matrix4x4.TRS(at, turn, Vector3.one * Scale);
        }

        /// <summary>True once, as the fall begins.</summary>
        public bool Cracks()
        {
            if (!Falling || Cracked) return false;
            return Cracked = true;
        }

        /// <summary>True once, as it meets the ground.</summary>
        public bool Lands()
        {
            if (!Cracked || Thumped || Since < DeadTree.Land) return false;
            return Thumped = true;
        }

        /// <summary>Where the trunk's model has its origin, so that its cut end is where it should be by now.</summary>
        public Vector3 Origin(Quaternion turn, float over)
        {
            DeadTree.CutEnd(over, EndUp / Scale, out float far, out float up, CutAt, DeadTree.EndOut * Thick);
            Vector3 end = Foot + Quaternion.Euler(0f, FallYaw, 0f) * Vector3.forward * (far * Scale) + Vector3.up * (up * Scale);
            return end - turn * Vector3.up * (CutAt * Scale);
        }

        private float Sunk(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (Leaving == Leaving.Falls ? 1.4f : High + .1f);
        }

        /// <summary>The spot of it a hand would reach for from here.</summary>
        public Vector3 Point(Vector3 feet)
        {
            var to = new Vector3(feet.x - At.x, 0f, feet.z - At.z);
            if (Half > 0f)
            {
                Growth.Along(Yaw, out float ax, out float az);
                float along = Mathf.Clamp(to.x * ax + to.z * az, -Half, Half);
                return At + new Vector3(ax * along, along * Mathf.Sin(Lean * Mathf.Deg2Rad) + Mathf.Min(.45f, High * .6f), az * along);
            }
            if (By == GrownBy.Hand) return At + Vector3.up * Mathf.Min(.85f, High * .6f);
            return At + Vector3.ClampMagnitude(to, Girth) + Vector3.up * Mathf.Min(1.1f, High * .6f);
        }

        /// <summary>How far it reaches from its middle, for things too big to walk through.</summary>
        public float Girth => Model == null ? 0f : Living && !Felled && !Lies ? Trunkwide : By == GrownBy.Pick ? Mathf.Min(Model.Bounds.extents.x, Model.Bounds.extents.z) * Scale * Size * .9f : .45f * Scale * Mathf.Max(.3f, Thick);

        /// <summary>Metres from its side to this point on the ground, below 0 inside.</summary>
        public float Away(float x, float z)
        {
            float dx = x - At.x, dz = z - At.z;
            if (Half > 0f)
            {
                Growth.Along(Yaw, out float ax, out float az);
                float along = Mathf.Clamp(dx * ax + dz * az, -Half, Half);
                dx -= ax * along;
                dz -= az * along;
            }
            return Mathf.Sqrt(dx * dx + dz * dz) - Girth;
        }
    }
}
