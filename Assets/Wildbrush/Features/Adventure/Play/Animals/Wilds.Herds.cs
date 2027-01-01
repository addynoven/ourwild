using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>Deer and rabbits: they eat, look up, walk on, drink at dusk, lie down, and run together.</summary>
    internal sealed partial class Wilds
    {
        /// <summary>Deer lie in the middle of the day and of the night.</summary>
        private bool LyingHours => Between(11f, 14.5f) || Between(22.5f, 4f);

        /// <summary>What a herd does as one: who watches, where it moves, the way to the water and back.</summary>
        private void BandTick(Band band, float dt)
        {
            if (band.Species == Species.Duck) return;
            band.WatchFor -= dt;
            if (band.Watcher == null || band.WatchFor <= 0f)
            {
                band.WatchFor = Range(10f, 20f);
                Beast next = null;
                int pick = random.Next(Mathf.Max(1, band.Count));
                foreach (Beast b in Beasts)
                    if (b.Band == band && b != band.Watcher && (next == null || pick-- > 0))
                        next = b;
                if (next != null) band.Watcher = next;
                if (band.Watcher != null && band.Watcher.Mood == Mood.Graze) band.Watcher.Turn(Mood.Look, 4f);
            }
            band.StayFor -= dt;
            if (band.Species == Species.Deer)
            {
                if (!Between(17f, 21f)) band.Drank = false;
                else if (!band.Drank && !band.Drinking && band.StayFor < 45f)
                {
                    if (!band.Sought)
                    {
                        band.Sought = true;
                        band.HasShore = Shore(band.Home, 130f, out band.Shore, out band.Water);
                    }
                    if (band.HasShore)
                    {
                        band.Drinking = true;
                        band.Spot = band.Shore;
                        band.StayFor = 170f;
                    }
                    else band.Drank = true;
                }
                if (band.Drinking && band.StayFor <= 0f)
                {
                    band.Drinking = false;
                    band.Drank = true;
                    band.Spot = band.Home;
                    band.StayFor = 60f;
                }
            }
            if (band.StayFor > 0f) return;
            band.StayFor = Range(50f, 110f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 at = band.Home + Way(Range(0f, 360f)) * Range(4f, band.Species == Species.Deer ? 24f : 9f);
                if (!Footing.Open(at.x, at.y, .5f)) continue;
                band.Spot = at;
                break;
            }
        }

        /// <summary>The nearest place to drink: dry ground with water before it.</summary>
        internal bool Shore(Vector2 from, float within, out Vector2 dry, out Vector2 water)
        {
            dry = water = default;
            float best = within;
            for (int i = 0; i < 24; i++)
            {
                Vector2 way = Way(i * 15f);
                Vector2 last = from;
                for (float d = 3f; d < best; d += 2f)
                {
                    Vector2 at = from + way * d;
                    if (world.Height(at.x, at.y) < WorldData.WaterLevel - .02f)
                    {
                        // Back in small steps to where the feet stay dry.
                        for (float back = 0f; back < 4f; back += .25f)
                        {
                            Vector2 edge = at - way * back;
                            if (!Footing.Open(edge.x, edge.y, .3f)) continue;
                            best = d;
                            dry = edge;
                            water = at + way * 2f;
                            break;
                        }
                        break;
                    }
                    if (d - (last - from).magnitude > 2.5f || !(at.sqrMagnitude < world.WalkRadius * world.WalkRadius)) break;
                    last = at;
                }
            }
            return best < within;
        }

        /// <summary>One took fright: it runs, the others a breath later.</summary>
        private void Startle(Beast first)
        {
            foreach (Beast b in Beasts)
            {
                if (b != first && (b.Band == null || b.Band != first.Band)) continue;
                if (b.Mood == Mood.Flee || b.FleeIn >= 0f) continue;
                b.FleeIn = b == first ? 0f : .1f + .6f * b.Seed;
                b.Unease = Mathf.Max(b.Unease, 1f);
            }
            Say("ran", first);
        }

        private void Grazer(Beast b, float dt)
        {
            Band band = b.Band;
            bool rabbit = b.Species == Species.Rabbit;
            Sense(b, dt);
            if (b.Unease >= 1f && b.Mood != Mood.Flee && b.FleeIn < 0f) Startle(b);
            if (b.FleeIn >= 0f)
            {
                b.FleeIn -= dt;
                if (b.FleeIn < 0f)
                {
                    b.Turn(Mood.Flee, Range(3f, 5f));
                    b.HasGoal = false;
                }
            }
            float danger = Toward(threat.x - b.At.x, threat.z - b.At.z);
            switch (b.Mood)
            {
                case Mood.Flee:
                {
                    float from = (Flat(b.At) - Flat(threat)).magnitude;
                    // Rabbits in zigzag, deer in one long line that bends a little apart.
                    float wish = danger + 180f + (rabbit ? Mathf.Sin(b.For * 3.1f + b.Seed * 6f) * 48f : (b.Seed - .5f) * 34f);
                    bool hard = b.Timer > 0f || from < b.Nature.Shy * 1.6f;
                    Go(b, wish, hard ? b.Nature.Hurry : rabbit ? 2.2f : b.Nature.Trot, dt);
                    if (from < b.Nature.Safe || b.Timer > 0f) break;
                    // Safe: they stop, look back, and stay here a while before they go home.
                    b.Unease = .5f;
                    b.Turn(Mood.Look, Range(3f, 6f));
                    if (band != null)
                    {
                        band.Drinking = false;
                        band.Spot = Flat(b.At);
                        band.StayFor = 40f;
                    }
                    break;
                }
                case Mood.Look:
                    Rest(b, dt, b.Unease > .3f ? danger : (float?)null);
                    if (b.Timer > 0f) break;
                    if (b.Unease > .35f) b.Timer = Range(1.5f, 3f);
                    else Next(b);
                    break;
                case Mood.Walk:
                    if (b.Unease > .45f)
                    {
                        b.Turn(Mood.Look, Range(2f, 4f));
                        break;
                    }
                    float to = (b.Goal - Flat(b.At)).magnitude;
                    bool open = Go(b, ToGoal(b), !rabbit && to > 22f ? b.Nature.Trot : rabbit && to > 4f ? 1.6f : b.Nature.Walk * (.95f + .1f * b.Seed), dt);
                    if (to < (rabbit ? .3f : .8f) || !open && b.Stuck > 1f || b.Timer < 0f)
                    {
                        bool water = band != null && band.Drinking && (Flat(b.At) - band.Shore).magnitude < 9f;
                        b.Turn(water ? Mood.Drink : Mood.Graze, Range(6f, 13f));
                    }
                    break;
                case Mood.Drink:
                    Rest(b, dt, band != null ? Toward(band.Water.x - b.At.x, band.Water.y - b.At.z) : (float?)null);
                    Uneasy(b);
                    if (b.Timer < 0f) b.Turn(Mood.Look, Range(1.5f, 4f));
                    break;
                case Mood.Sleep:
                    if (b.Unease > .5f)
                    {
                        if (Rise(b, dt)) b.Turn(Mood.Look, 4f);
                    }
                    else if (!LyingHours && b.Timer < 0f)
                    {
                        if (Rise(b, dt)) Next(b);
                    }
                    else Settle(b, "LieDown", dt);
                    break;
                default:
                    Rest(b, dt);
                    Uneasy(b);
                    if (b.Timer < 0f) Next(b);
                    break;
            }
        }

        /// <summary>Head up when something is there, or when the one who watches has seen it.</summary>
        private void Uneasy(Beast b)
        {
            bool warned = b.Band?.Watcher != null && b.Band.Watcher.Unease > .55f;
            if (b.Unease > .35f || warned && b.For > .4f + b.Seed) b.Turn(Mood.Look, Range(2f, 4f));
        }

        private void Next(Beast b)
        {
            Band band = b.Band;
            Vector2 spot = band?.Spot ?? Flat(b.At);
            bool rabbit = b.Species == Species.Rabbit;
            float roam = rabbit ? 3f : 6f, away = (spot - Flat(b.At)).magnitude;
            if (!rabbit && LyingHours && away < roam + 4f && band?.Watcher != b)
            {
                b.Turn(Mood.Sleep, Range(20f, 40f));
                return;
            }
            if (away > roam + 1f || random.NextDouble() < .45)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector2 at = spot + Way(Range(0f, 360f)) * Range(.5f, roam);
                    if (!Footing.Open(at.x, at.y, b.Nature.Girth) || Crowded(at, rabbit ? .5f : 1.6f, b)) continue;
                    b.Goal = at;
                    b.Turn(Mood.Walk, 6f + (at - Flat(b.At)).magnitude / b.Nature.Walk * 1.4f);
                    return;
                }
            }
            // The one who watches eats little.
            if (band?.Watcher == b || random.NextDouble() < .25) b.Turn(Mood.Look, Range(2.5f, 5f));
            else b.Turn(Mood.Graze, Range(6f, 14f));
        }
    }
}
