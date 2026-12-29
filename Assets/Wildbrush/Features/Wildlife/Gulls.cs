// Seagulls over a coast: wide slow turns, glides, the odd flap, and a bird now and then sitting on a post, rail or rock.
// Our own code (Shadeland has no gulls). They fly over the sea and the land, never through the lighthouse, and are
// gone at night. No scene access and no Unity types: the caller gives the perches, the tower and the coast.

using System;
using System.Collections.Generic;

namespace Wildbrush.Wildlife
{
    public enum PerchKind
    {
        Post,
        Rail,
        Rock
    }

    /// <summary>A place a gull can sit: a pier post, the lighthouse rail or a rock. Its point is the top of it.</summary>
    public struct Perch
    {
        public Point3 At;
        public PerchKind Kind;

        public Perch(Point3 at, PerchKind kind)
        {
            At = at;
            Kind = kind;
        }
    }

    /// <summary>A round tower that no gull ever flies through: its axis, the radius of its wall and its height.</summary>
    public struct Tower
    {
        public float X, Z, Radius, Top;

        public Tower(float x, float z, float radius, float top)
        {
            X = x;
            Z = z;
            Radius = radius;
            Top = top;
        }

        /// <summary>True when there is a tower at all (a zero radius means none).</summary>
        public bool Any => Radius > 0f;
    }

    public enum GullMood
    {
        /// <summary>A wide slow turn round a centre over the water.</summary>
        Circling,
        /// <summary>A straight run, sometimes with a few flaps.</summary>
        Gliding,
        /// <summary>Coming down onto a perch.</summary>
        Landing,
        /// <summary>Sitting on a perch.</summary>
        Perched,
        /// <summary>Rising off a perch, flying away from whatever scared it.</summary>
        Lifting,
        /// <summary>Flying off out to sea; removed once it is far enough or the day is over.</summary>
        Leaving
    }

    public sealed class Gull
    {
        public GullMood Mood;
        public Point3 At;
        /// <summary>Direction of flight in the sea plane, radians from +x.</summary>
        public float Heading;
        public float Speed;
        /// <summary>Seconds left in this mood.</summary>
        public float Timer;
        /// <summary>Whether the wings are beating now.</summary>
        public bool Flapping;
        /// <summary>Seconds since it came.</summary>
        public float Age;
        /// <summary>Index of the perch it sits on or is coming to; -1 when none.</summary>
        public int Perch = -1;
        /// <summary>Centre and radius of a circling turn, and the angle on it.</summary>
        public float CentreX, CentreZ, Radius, Angle;
        /// <summary>+1 for an anticlockwise turn, -1 for a clockwise one.</summary>
        public int Direction;
        /// <summary>Height above the sea while in the air.</summary>
        public float Height;
        public float Seed;
    }

    /// <summary>
    /// The gulls near one coast: a flock of 3 to 6 by day, of which one or two may sit on a perch. Calls are rare and far.
    /// The same seed and the same ticks give the same flight.
    /// </summary>
    public sealed class Gulls
    {
        public const int MinFlock = 3, MaxFlock = 6, MaxSitting = 2;

        /// <summary>A gull sitting this close (metres) to the walker lifts off.</summary>
        public const float Flee = 5f;

        /// <summary>A call is heard only from a gull this far (metres) from the walker, at least, and no further than the far limit.</summary>
        public const float CallNear = 25f, CallFar = 90f;

        /// <summary>Flight speed, metres per second; a landing comes in slower.</summary>
        private const float Cruise = 7f, Coming = 6f;

        /// <summary>How close to the tower a gull may fly, beyond its wall, metres.</summary>
        private const float Keep = .6f;

        /// <summary>The flock, including any that are leaving.</summary>
        public readonly List<Gull> Flock = new List<Gull>();

        /// <summary>A gull called: where it is, and which of the three calls (0 to 2).</summary>
        public event Action<Point3, int> Call;

        /// <summary>The time of day in hours; below zero means always day. Gulls are about from 6.5 to 19.5.</summary>
        public float Hour = -1f;

        private readonly Random random;
        private readonly IReadOnlyList<Perch> perches;
        private readonly bool[] taken;
        private readonly Tower tower;
        private readonly float coastX, coastZ, level;
        private readonly int target;
        private float spawnIn, callIn;

        /// <param name="seed">Seed of this coast.</param>
        /// <param name="perches">Places a gull can sit.</param>
        /// <param name="tower">The lighthouse; a tower with radius 0 means none.</param>
        /// <param name="coastX">Middle of the sea in view, x and z: where the gulls turn.</param>
        /// <param name="level">Sea level; the gulls fly above it.</param>
        public Gulls(int seed, IReadOnlyList<Perch> perches, Tower tower, float coastX, float coastZ, float level)
        {
            random = new Random(seed);
            this.perches = perches ?? new List<Perch>();
            taken = new bool[this.perches.Count];
            this.tower = tower;
            this.coastX = coastX;
            this.coastZ = coastZ;
            this.level = level;
            target = MinFlock + random.Next(MaxFlock - MinFlock + 1);
        }

        /// <summary>Whether gulls are about at this hour (below zero means always).</summary>
        public static bool Day(float hour) => hour < 0f || (hour >= 6.5f && hour < 19.5f);

        /// <summary>How many gulls are in the air, not counting those leaving.</summary>
        public int Flying()
        {
            int n = 0;
            foreach (Gull g in Flock)
                if (g.Mood != GullMood.Leaving) n++;
            return n;
        }

        /// <summary>How many gulls are sitting on a perch.</summary>
        public int Sitting()
        {
            int n = 0;
            foreach (Gull g in Flock)
                if (g.Mood == GullMood.Perched) n++;
            return n;
        }

        /// <summary>Moves the flock on by dt seconds. The walker is the one they keep clear of when sitting.</summary>
        public void Tick(float dt, Point3 walker)
        {
            dt = Math.Min(Math.Max(dt, 0f), .05f);
            if (!Day(Hour)) Leave();
            else
            {
                spawnIn -= dt;
                if (spawnIn <= 0f && Flying() < target)
                {
                    Spawn();
                    spawnIn = 2f + 3f * (float)random.NextDouble();
                }
            }

            for (int i = Flock.Count - 1; i >= 0; i--)
            {
                Gull g = Flock[i];
                g.Age += dt;
                Act(g, walker, dt);
                if (g.Mood == GullMood.Leaving && g.Timer <= 0f) Remove(i);
            }

            callIn -= dt;
            if (callIn <= 0f)
            {
                callIn = 25f + 45f * (float)random.NextDouble();
                TryCall(walker);
            }
        }

        private void Spawn()
        {
            var g = new Gull { Seed = (float)random.NextDouble(), Direction = random.Next(2) == 0 ? 1 : -1 };
            int free = FreePerch();
            if (free >= 0 && Sitting() + Holding() < MaxSitting && random.NextDouble() < .4)
            {
                // Some come in already sitting, as if they had been there before anyone looked.
                Sit(g, free);
            }
            else
            {
                float angle = (float)(random.NextDouble() * Math.PI * 2), far = 6f + 26f * (float)random.NextDouble();
                float radius = 12f + 14f * (float)random.NextDouble();
                g.Height = level + 12f + 16f * (float)random.NextDouble();
                Circle(g, coastX + (float)Math.Cos(angle) * far, coastZ + (float)Math.Sin(angle) * far, radius, (float)(random.NextDouble() * Math.PI * 2));
                g.Timer = 8f + 10f * (float)random.NextDouble();
            }
            Flock.Add(g);
        }

        /// <summary>Gulls sitting, coming in or lifting off: each holds a perch.</summary>
        private int Holding()
        {
            int n = 0;
            foreach (Gull g in Flock)
                if (g.Mood == GullMood.Perched || g.Mood == GullMood.Landing || g.Mood == GullMood.Lifting) n++;
            return n;
        }

        private void Sit(Gull g, int perch)
        {
            taken[perch] = true;
            g.Perch = perch;
            g.Mood = GullMood.Perched;
            g.At = perches[perch].At;
            g.Height = g.At.Y;
            g.Timer = 40f + 60f * (float)random.NextDouble();
        }

        private int FreePerch()
        {
            for (int i = 0; i < perches.Count; i++)
                if (!taken[i]) return i;
            return -1;
        }

        /// <summary>Puts the gull on a circle; the centre is pushed out so the whole circle lies clear of the tower.</summary>
        private void Circle(Gull g, float cx, float cz, float radius, float angle)
        {
            if (tower.Any)
            {
                float dx = cx - tower.X, dz = cz - tower.Z, d = Hypot(dx, dz), min = tower.Radius + Keep + radius;
                if (d < min)
                {
                    if (d < 1e-3f)
                    {
                        dx = 1f;
                        dz = 0f;
                        d = 1f;
                    }
                    cx = tower.X + dx / d * min;
                    cz = tower.Z + dz / d * min;
                }
            }
            g.Mood = GullMood.Circling;
            g.CentreX = cx;
            g.CentreZ = cz;
            g.Radius = radius;
            g.Angle = angle;
            g.Speed = Cruise;
            g.Flapping = false;
            PlaceCircling(g);
        }

        /// <summary>Puts a circling gull where its angle says, and turns it to the way it flies.</summary>
        private static void PlaceCircling(Gull g)
        {
            g.At.X = g.CentreX + g.Radius * (float)Math.Cos(g.Angle);
            g.At.Z = g.CentreZ + g.Radius * (float)Math.Sin(g.Angle);
            g.At.Y = g.Height + Bob(g);
            // The tangent of the turn, in the direction of flight.
            g.Heading = (float)Math.Atan2(g.Direction * Math.Cos(g.Angle), -g.Direction * Math.Sin(g.Angle));
        }

        private static float Bob(Gull g) => 1.5f * (float)Math.Sin(g.Age * .7 + g.Seed * 6.28);

        private void Act(Gull g, Point3 walker, float dt)
        {
            g.Timer -= dt;
            switch (g.Mood)
            {
                case GullMood.Circling:
                    g.Angle += g.Direction * g.Speed / g.Radius * dt;
                    PlaceCircling(g);
                    if (g.Timer <= 0f) EndCircle(g);
                    break;

                case GullMood.Gliding:
                    Fly(g, Cruise * dt);
                    g.At.Y = g.Height + Bob(g);
                    if (g.Timer <= 0f) TurnBack(g);
                    break;

                case GullMood.Landing:
                    Descend(g, dt);
                    break;

                case GullMood.Perched:
                    g.At = perches[g.Perch].At;
                    if (Near2(g.At, walker) <= Flee * Flee) Lift(g, g.At.X - walker.X, g.At.Z - walker.Z);
                    else if (g.Timer <= 0f) Lift(g, g.At.X - coastX, g.At.Z - coastZ);
                    break;

                case GullMood.Lifting:
                    g.At.Y += 3.5f * dt;
                    Fly(g, Cruise * dt);
                    if (g.At.Y >= g.Height || g.Timer <= 0f)
                    {
                        Release(g);
                        g.Height = g.At.Y;
                        TurnBack(g);
                    }
                    break;

                case GullMood.Leaving:
                    // Out to sea, away from the coast, climbing a little.
                    g.Heading = (float)Math.Atan2(g.At.Z - coastZ, g.At.X - coastX);
                    Fly(g, 12f * dt);
                    g.At.Y += 2f * dt;
                    g.Height = g.At.Y;
                    break;
            }
            KeepClear(g);
        }

        /// <summary>A circling gull that has turned long enough: lands, or glides off on its heading.</summary>
        private void EndCircle(Gull g)
        {
            if (random.NextDouble() < .3 && Sitting() + Holding() < MaxSitting)
            {
                int free = FreePerch();
                if (free >= 0)
                {
                    taken[free] = true;
                    g.Perch = free;
                    g.Mood = GullMood.Landing;
                    return;
                }
            }
            Glide(g);
        }

        private void Glide(Gull g)
        {
            g.Mood = GullMood.Gliding;
            g.Speed = Cruise;
            g.Height = g.At.Y;
            g.Flapping = random.NextDouble() < .5;
            g.Timer = 3f + 3f * (float)random.NextDouble();
        }

        /// <summary>A glide turns into a new circle from where it is now: the circle is tangent to its heading. If that circle would cut the tower, it just goes on gliding.</summary>
        private void TurnBack(Gull g)
        {
            float r = 14f + 10f * (float)random.NextDouble();
            float a = (float)Math.Atan2(-g.Direction * Math.Cos(g.Heading), g.Direction * Math.Sin(g.Heading));
            float cx = g.At.X - r * (float)Math.Cos(a), cz = g.At.Z - r * (float)Math.Sin(a);
            if (tower.Any && Hypot(cx - tower.X, cz - tower.Z) < tower.Radius + Keep + r)
            {
                Glide(g);
                g.Timer = 3f + 3f * (float)random.NextDouble();
                return;
            }
            g.Radius = r;
            g.Height = g.At.Y;
            g.Timer = 8f + 10f * (float)random.NextDouble();
            g.CentreX = cx;
            g.CentreZ = cz;
            g.Angle = a;
            g.Mood = GullMood.Circling;
            g.Speed = Cruise;
            g.Flapping = false;
            PlaceCircling(g);
        }

        /// <summary>Starts a lift off a perch, flying on the given direction (x, z) for a few seconds.</summary>
        private void Lift(Gull g, float dirX, float dirZ)
        {
            float d = Hypot(dirX, dirZ);
            g.Heading = d > 1e-3f ? (float)Math.Atan2(dirZ, dirX) : 0f;
            g.Mood = GullMood.Lifting;
            g.Timer = 6f;
            g.Flapping = true;
            g.Height = perches[g.Perch].At.Y + 6f;
        }

        private void Descend(Gull g, float dt)
        {
            Point3 to = perches[g.Perch].At;
            float dx = to.X - g.At.X, dz = to.Z - g.At.Z, d = Hypot(dx, dz), step = Coming * dt;
            if (d <= step + .6f)
            {
                g.At = to;
                g.Mood = GullMood.Perched;
                g.Height = to.Y;
                g.Timer = 40f + 60f * (float)random.NextDouble();
                g.Flapping = false;
                return;
            }
            g.Heading = (float)Math.Atan2(dz, dx);
            g.At.X += dx / d * step;
            g.At.Z += dz / d * step;
            g.At.Y += (to.Y - g.At.Y) * Math.Min(1f, dt * 2f);
            g.Flapping = true;
        }

        private void Release(Gull g)
        {
            if (g.Perch >= 0) taken[g.Perch] = false;
            g.Perch = -1;
        }

        /// <summary>Night: every gull that is not already going turns out to sea.</summary>
        private void Leave()
        {
            foreach (Gull g in Flock)
            {
                if (g.Mood == GullMood.Leaving) continue;
                Release(g);
                g.Mood = GullMood.Leaving;
                g.Timer = 25f;
                g.Flapping = true;
                g.Height = g.At.Y;
            }
        }

        private void TryCall(Point3 walker)
        {
            var listening = new List<Gull>();
            foreach (Gull g in Flock)
            {
                float d = (float)Math.Sqrt(Near2(g.At, walker));
                if (d >= CallNear && d <= CallFar) listening.Add(g);
            }
            if (listening.Count == 0)
            {
                callIn = 5f;
                return;
            }
            Gull pick = listening[random.Next(listening.Count)];
            Call?.Invoke(pick.At, random.Next(3));
        }

        private void Remove(int i)
        {
            Release(Flock[i]);
            Flock.RemoveAt(i);
        }

        /// <summary>Flies the gull on along its heading by a distance, in the sea plane.</summary>
        private static void Fly(Gull g, float distance)
        {
            g.At.X += (float)Math.Cos(g.Heading) * distance;
            g.At.Z += (float)Math.Sin(g.Heading) * distance;
        }

        /// <summary>Keeps a flying gull out of the tower: it is pushed out to the wall and turned to fly round it. A circle never gets here: it was set clear.</summary>
        private void KeepClear(Gull g)
        {
            if (!tower.Any || g.Mood == GullMood.Perched || g.Mood == GullMood.Circling) return;
            float dx = g.At.X - tower.X, dz = g.At.Z - tower.Z, d = Hypot(dx, dz), min = tower.Radius + Keep;
            if (d >= min) return;
            if (d < 1e-3f)
            {
                dx = 1f;
                dz = 0f;
                d = 1f;
            }
            g.At.X = tower.X + dx / d * min;
            g.At.Z = tower.Z + dz / d * min;
            // Round the tower on the side the gull was already turning to.
            float tx = -dz / d, tz = dx / d;
            if (Math.Cos(g.Heading) * tx + Math.Sin(g.Heading) * tz < 0f)
            {
                tx = -tx;
                tz = -tz;
            }
            g.Heading = (float)Math.Atan2(tz, tx);
        }

        private static float Hypot(float x, float z) => (float)Math.Sqrt(x * x + z * z);

        private static float Near2(Point3 a, Point3 b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return dx * dx + dz * dz;
        }
    }
}
