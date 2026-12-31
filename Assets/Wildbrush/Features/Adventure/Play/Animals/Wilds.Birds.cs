using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>Ducks on the lakes, small birds from bush to bush, and the owl of the night.</summary>
    internal sealed partial class Wilds
    {
        private const int MostSongbirds = 3;
        private readonly List<Plant> plants = new List<Plant>();
        private float birdsIn = 1f, owlIn = 6f;

        private void BirdsCome(float dt)
        {
            birdsIn -= dt;
            owlIn -= dt;
            if (Walker.Away) return;
            Vector2 me = Flat(Walker.At);
            if (birdsIn <= 0f)
            {
                birdsIn = 2.5f;
                if (Between(5f, 20f) && Room > 0 && !Without.Contains(Species.Songbird) && Same(Species.Songbird) < MostSongbirds &&
                    Bush(me + Way(Walker.Yaw + Range(-110f, 110f)) * Range(12f, 28f), out Vector3 to))
                {
                    // It comes flying from somewhere behind the trees.
                    Vector2 from = Flat(to) + Way(Range(0f, 360f)) * Range(34f, 46f);
                    Beast b = Add(Species.Songbird, from.x, from.y);
                    b.At.y += 9f;
                    TakeWing(b, to, 1.5f);
                    b.For = 2f;
                    b.Speed = 6f;
                }
            }
            if (owlIn > 0f) return;
            owlIn = 4f;
            if (!Between(20f, 5f) || Room <= 0 || Without.Contains(Species.Owl) || Same(Species.Owl) > 0) return;
            if (!Branch(me + Way(Range(0f, 360f)) * Range(24f, 44f), out Vector3 perch) || !Unseen(perch.x, perch.z, 34f)) return;
            Beast owl = Add(Species.Owl, perch.x, perch.z);
            owl.At = perch;
            owl.Yaw = ToWalker(owl);
            owl.Call = Range(2f, 6f);
        }

        /// <summary>The ground right beside a bush near here.</summary>
        private bool Bush(Vector2 near, out Vector3 at)
        {
            at = default;
            plants.Clear();
            Scatter.Plants(world, near.x - 5f, near.y - 5f, 10f, plants);
            int start = plants.Count > 0 ? random.Next(plants.Count) : 0;
            for (int i = 0; i < plants.Count; i++)
            {
                Plant plant = plants[(start + i) % plants.Count];
                if (plant.Kind != PlantKind.Bush && plant.Kind != PlantKind.Fern) continue;
                Vector2 beside = new Vector2(plant.X, plant.Z) + Way(Range(0f, 360f)) * (plant.Width * .5f + .15f);
                if (!Footing.Open(beside.x, beside.y, .1f)) continue;
                at = new Vector3(beside.x, world.Height(beside.x, beside.y), beside.y);
                return true;
            }
            if (!Footing.Open(near.x, near.y, .1f)) return false;
            at = new Vector3(near.x, world.Height(near.x, near.y), near.y);
            return true;
        }

        /// <summary>A place high at the trunk of a tall tree near here.</summary>
        private bool Branch(Vector2 near, out Vector3 at)
        {
            at = default;
            plants.Clear();
            Scatter.Trees(world, near.x - 7f, near.y - 7f, 14f, plants);
            foreach (Plant tree in plants)
            {
                if (tree.Height < 6f) continue;
                Vector2 way = (Flat(Walker.At) - new Vector2(tree.X, tree.Z)).normalized;
                float side = .16f + tree.Height * .008f;
                at = new Vector3(tree.X + way.x * side, tree.Y + Mathf.Clamp(tree.Height * .42f, 3.2f, 5.5f), tree.Z + way.y * side);
                return true;
            }
            return false;
        }

        // ---- flying ----

        private void TakeWing(Beast b, Vector3 to, float peak)
        {
            b.From = b.At;
            b.To = to;
            b.Peak = peak;
            b.Air = 0f;
            b.AirWay = Mathf.Max(1f, (Flat(to) - Flat(b.At)).magnitude);
            b.Bend = (b.Seed - .5f) * b.AirWay * .3f;
            b.AirLeft = 9f;
            b.Down = 0f;
            b.FleeIn = -1f;
            b.For = 0f;
            b.Turn(Mood.Fly, 60f);
        }

        /// <summary>Up, along a bow and down again; slow at both ends, never through the ground.</summary>
        private void Airborne(Beast b, float dt)
        {
            float pace = b.Species == Species.Duck ? 9.5f : b.Species == Species.Owl ? 5.5f : 6.5f;
            float left = (1f - b.Air) * b.AirWay;
            float want = pace * Mathf.Min(Mathf.Clamp(.12f + b.For * .9f, .12f, 1f), Mathf.Clamp(.16f + left * .09f, .16f, 1f));
            b.Speed = Mathf.MoveTowards(b.Speed, want, 14f * dt);
            b.Air = Mathf.Min(1f, b.Air + b.Speed * dt / b.AirWay);
            b.AirLeft = left / Mathf.Max(.5f, b.Speed);
            float t = b.Air, up = Mathf.SmoothStep(0f, 1f, t / .3f) * (1f - Mathf.SmoothStep(0f, 1f, (t - .55f) / .45f));
            Vector2 along = (Flat(b.To) - Flat(b.From)) / b.AirWay, side = new Vector2(along.y, -along.x);
            Vector2 at = Vector2.Lerp(Flat(b.From), Flat(b.To), t) + side * (Mathf.Sin(t * Mathf.PI) * b.Bend);
            float y = Mathf.Lerp(b.From.y, b.To.y, Mathf.SmoothStep(0f, 1f, t)) + up * b.Peak;
            y = Mathf.Max(y, Mathf.Max(world.Height(at.x, at.y), WorldData.WaterLevel) + up * 2f);
            var next = new Vector3(at.x, y, at.y);
            Vector2 moved = Flat(next) - Flat(b.At);
            if (moved.sqrMagnitude > 1e-6f) b.Yaw = Mathf.MoveTowardsAngle(b.Yaw, Toward(moved.x, moved.y), 260f * dt);
            b.At = next;
            b.Up = Vector3.up;
            if (b.Air < 1f) return;
            b.At = b.To;
            b.Speed = 0f;
            b.Bend = 0f;
            b.Unease = 0f;
            b.Heading = b.Yaw;
            b.Turn(Mood.Idle, Range(2f, 6f));
            Say("landed", b);
        }

        // ---- ducks ----

        private void Duck(Beast b, float dt)
        {
            Sense(b, dt);
            // One who walks makes them paddle off; only one who runs, or stands at the very edge, makes them fly.
            bool flush = Walker.Running && b.Far < 24f && !Walker.Away || b.Far < ShyAt(b);
            if (!flush && b.FleeIn < 0f) b.Unease = Mathf.Min(b.Unease, .95f);
            else if (flush && b.FleeIn < 0f) FlushDucks(b);
            if (b.FleeIn >= 0f && (b.FleeIn -= dt) < 0f)
            {
                Vector2 spot = b.Band.Spot;
                for (int i = 0; i < 6; i++)
                {
                    Vector2 near = b.Band.Spot + Way(Range(0f, 360f)) * Range(1f, 6f);
                    if (!Footing.Wet(near.x, near.y)) continue;
                    spot = near;
                    break;
                }
                TakeWing(b, new Vector3(spot.x, WorldData.WaterLevel, spot.y), 7f + 3f * b.Seed);
                Say("flew", b);
                return;
            }
            if (b.Unease > .4f)
            {
                b.Turn(Mood.Walk, 1.5f);
                Go(b, ToWalker(b) + 180f, .8f, dt);
                return;
            }
            if (b.Mood == Mood.Walk)
            {
                bool way = Go(b, ToGoal(b), b.Nature.Walk * (.8f + .5f * b.Seed), dt);
                if (Reached(b, .7f) || b.Timer < 0f || !way) b.Turn(Mood.Idle, Range(4f, 12f));
                return;
            }
            Rest(b, dt);
            b.Call -= dt;
            if (b.Call < 0f)
            {
                b.Call = Range(18f, 55f);
                if (b.For > .5f && !Dark) Say("quack", b);
            }
            if (b.Timer > 0f) return;
            // At night they only drift.
            if (Between(21f, 5f))
            {
                b.Timer = 10f;
                return;
            }
            Vector2 at = b.Band.Spot + Way(Range(0f, 360f)) * Range(1f, 9f);
            b.Timer = 1f;
            if (!Footing.Wet(at.x, at.y) || Crowded(at, .7f, b)) return;
            b.Goal = at;
            b.Turn(Mood.Walk, 20f);
        }

        private void FlushDucks(Beast first)
        {
            // Not again at once when there was none.
            if (first.SteerIn > .4f) return;
            first.SteerIn = 1.5f;
            // Open water well away from the walker: the other side, or the next lake.
            Vector2 me = Flat(first.At), walker = Flat(Walker.At), best = default;
            float good = 0f;
            for (int i = 0; i < 40; i++)
            {
                float far = Range(26f, 115f);
                Vector2 at = me + Way(Range(0f, 360f)) * far;
                if (!Footing.Wet(at.x, at.y) || !Footing.Wet(at.x + 3f, at.y) || !Footing.Wet(at.x, at.y + 3f)) continue;
                float value = Mathf.Min((at - walker).magnitude, 90f) - far * .3f;
                if ((at - walker).magnitude < 28f || value <= good) continue;
                good = value;
                best = at;
            }
            if (good <= 0f) return; // too small a pond: they paddle off instead
            first.Band.Spot = best;
            foreach (Beast b in Beasts)
                if (b.Band == first.Band && b.Mood != Mood.Fly)
                    b.FleeIn = b == first ? .05f : .15f + .6f * b.Seed;
        }

        // ---- small birds ----

        private void Songbird(Beast b, float dt)
        {
            bool late = !Between(5f, 20.2f);
            bool scared = !Walker.Away && b.Far < (Walker.Running ? 11f : Walker.Low ? 2.4f : b.Nature.Shy);
            b.SteerIn -= dt;
            if (b.SteerIn < 0f && (scared || late && b.Timer < 0f || b.Far > 60f || b.Unease >= 1f))
            {
                b.SteerIn = .4f;
                float yaw = b.Far < 60f ? ToWalker(b) + 180f + Range(-60f, 60f) : ToWalker(b) + Range(-40f, 40f);
                for (int i = 0; i < 5; i++)
                {
                    if (!Bush(Flat(b.At) + Way(yaw + Range(-30f, 30f)) * Range(14f, 26f), out Vector3 to)) continue;
                    if (scared || b.Unease >= 1f) Say("flew", b);
                    b.Unease = 0f;
                    TakeWing(b, to, 2.2f + 2f * b.Seed);
                    break;
                }
                if (b.Mood != Mood.Fly || late || b.Far > 70f) b.Gone |= b.Far > 34f;
                return;
            }
            b.Call -= dt;
            if (b.Call < 0f)
            {
                b.Call = Range(6f, 18f);
                Say("sing", b);
            }
            if (b.Mood == Mood.Hop)
            {
                // The clip leaves the ground after a fifth of its time and is down again at four fifths.
                float t = b.For / .6f;
                b.Speed = t > .2f && t < .8f ? .62f : 0f;
                Vector2 way = Way(b.Yaw);
                float x = b.At.x + way.x * b.Speed * dt, z = b.At.z + way.y * b.Speed * dt;
                if (Footing.Open(x, z, .05f)) b.At = new Vector3(x, world.Height(x, z), z);
                if (t < 1f) return;
                b.Speed = 0f;
                b.Turn(Mood.Idle, random.NextDouble() < .6 ? Range(.15f, .6f) : Range(2f, 5f));
                return;
            }
            Rest(b, dt, b.Heading);
            if (b.Timer > 0f) return;
            if (random.NextDouble() < .12)
            {
                if (Bush(Flat(b.At) + Way(Range(0f, 360f)) * Range(7f, 17f), out Vector3 to) && (Flat(to) - Flat(Walker.At)).magnitude > 6f) TakeWing(b, to, 1.4f + b.Seed);
                else b.Timer = 1f;
                return;
            }
            b.Heading = b.Yaw + Range(-20f, 20f);
            b.Turn(Mood.Hop, .6f);
        }

        // ---- the owl ----

        private void Owl(Beast b, float dt)
        {
            if (b.Far > 5f) b.Unease = Mathf.Max(0f, b.Unease - .1f * dt);
            bool day = !Between(19.8f, 5.3f), scared = b.Far < ShyAt(b) || b.Unease >= 1f;
            b.SteerIn -= dt;
            if (b.SteerIn < 0f && (scared || day || b.Far > 75f))
            {
                b.SteerIn = .5f;
                for (int i = 0; i < 6; i++)
                {
                    if (!Branch(Flat(Walker.At) + Way(Range(0f, 360f)) * Range(24f, 48f), out Vector3 to)) continue;
                    if ((Flat(to) - Flat(b.At)).magnitude < 12f) continue;
                    b.Unease = 0f;
                    TakeWing(b, to, 1.2f); // without a sound
                    break;
                }
                b.Gone |= day && b.Far > 30f;
                b.Call = Range(9f, 20f);
                return;
            }
            // It turns to who comes near, and calls while they are still far.
            Rest(b, dt, b.Far < 16f ? ToWalker(b) : (float?)null);
            b.Speed = 0f;
            b.Call -= dt;
            if (b.Call > 0f) return;
            b.Call = Range(11f, 26f);
            if (b.Far > 10f) Say("hoot", b);
        }
    }
}
