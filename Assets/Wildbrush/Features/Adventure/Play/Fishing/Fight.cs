using System;

namespace Wildbrush.Adventure.Play
{
    public enum FightEnd { None, Landed, Lost }

    /// <summary>
    /// A fish on the line, as numbers: how far, which way it runs, how tight the line is. Hold to reel, let go when
    /// it runs, lean against it. It never asks for more than that, and a slack line loses nothing. No engine.
    /// </summary>
    public sealed class Fight
    {
        /// <summary>So long may the line be too tight.</summary>
        public const float Patience = 1.5f;
        /// <summary>Metres the fish can take beyond where it was hooked.</summary>
        private const float Rope = 9f;
        private const float WidestAngle = 38f;

        private readonly Random random;
        private readonly float strength, near, reelSpeed, tireTime;
        private readonly bool jumps;
        private float moodLeft, runs, start;

        /// <summary>Metres from the angler, and degrees to the right of where it was hooked.</summary>
        public float Distance { get; private set; }
        public float Angle { get; private set; }
        /// <summary>0 slack; above 1 is too tight.</summary>
        public float Tension { get; private set; }
        /// <summary>1 fresh to 0 tired out.</summary>
        public float Stamina { get; private set; } = 1f;
        public bool Running { get; private set; }
        /// <summary>-1 runs left, 1 right, 0 straight away.</summary>
        public int Way { get; private set; }
        /// <summary>Seconds the line has been too tight.</summary>
        public float Strained { get; private set; }
        /// <summary>True in the one step in which it jumps, or sets off on a run.</summary>
        public bool Jumped { get; private set; }
        public bool RunBegan { get; private set; }
        public bool HasJumped { get; private set; }
        public float Seconds { get; private set; }
        public FightEnd End { get; private set; }

        /// <param name="distance">Where it was hooked, metres.</param>
        /// <param name="near">Here it is landed: where the water ends in front of the angler.</param>
        public Fight(FishKind kind, double kg, float distance, float near, Random random)
        {
            this.random = random;
            double size = Math.Log(Math.Max(1.0001, kg / kind.Least)) / Math.Log(kind.Most / kind.Least);
            strength = Clamp(kind.Vigour * (.6f + .55f * (float)size), .05f, 1f);
            start = Math.Max(distance, near + 1.5f);
            Distance = start;
            this.near = near;
            jumps = kg >= kind.Big;
            // The way in takes about as long for a near fish as for a far one, and longer for a strong one.
            reelSpeed = (start - near) / Lerp(4.6f, 7.2f, strength);
            tireTime = Lerp(3f, 9.5f, strength);
            Rest();
        }

        /// <summary>How strong this one is, 0 to 1.</summary>
        public float Strength => strength;

        /// <param name="lean">-1 the rod held to the left, 1 to the right.</param>
        public void Step(float dt, bool reel, float lean)
        {
            Jumped = RunBegan = false;
            if (End != FightEnd.None || dt <= 0f) return;
            Seconds += dt;
            moodLeft -= dt;
            if (moodLeft <= 0f)
            {
                if (Running || Stamina <= .04f) Rest();
                else Run();
            }

            float fresh = .45f + .55f * Stamina;
            // Leaning against a run to the side holds it; leaning with it only tightens the line.
            float against = Running && Way != 0 ? Clamp(-lean * Way, -1f, 1f) : 0f;
            float pull = Running ? strength * fresh * (against > 0f ? 1f - .4f * against : 1f - .2f * against) : strength * .15f;
            float wanted = .12f + pull * .85f + (reel ? (Running ? .55f : .3f) : 0f);
            Tension += (wanted - Tension) * (1f - (float)Math.Exp(-3.2f * dt));

            if (Tension > 1f) Strained += dt;
            else Strained = Math.Max(0f, Strained - 2f * dt);
            if (Strained >= Patience)
            {
                End = FightEnd.Lost;
                return;
            }

            Stamina = Math.Max(0f, Stamina - dt / tireTime * (Running ? 1.1f + .7f * Math.Max(0f, against) : .75f) * (reel ? 1.15f : 1f));
            if (Running)
            {
                Angle = Clamp(Angle + Way * (6f + 13f * strength) * fresh * (1f - .7f * Math.Max(0f, against)) * dt, -WidestAngle, WidestAngle);
                float away = (Way == 0 ? 1.9f : .45f) * strength * fresh * (reel ? .35f : 1f);
                Distance = Math.Min(start + Rope, Distance + away * dt);
            }
            else
            {
                Angle -= Angle * .25f * dt * (reel ? 1f : .3f);
                if (reel) Distance -= reelSpeed * (Stamina <= .04f ? 1.5f : 1f) * dt;
            }

            if (jumps && !HasJumped && Running && Stamina < .7f && moodLeft < .9f)
            {
                HasJumped = Jumped = true;
                moodLeft = Math.Max(moodLeft, .9f);
            }

            if (Distance > near) return;
            Distance = near;
            // Seeing the shore gives it one more run, while there is anything left in it.
            if (Stamina > .3f && !Running) Run();
            else if (!Running) End = FightEnd.Landed;
        }

        private void Run()
        {
            Running = RunBegan = true;
            runs++;
            int before = Way;
            Way = random.Next(3) - 1;
            if (runs > 1 && Way == before) Way = before == 0 ? (random.Next(2) == 0 ? -1 : 1) : -before;
            // It does not run round behind one's back.
            if (Way != 0 && Angle * Way > WidestAngle * .6f) Way = -Way;
            moodLeft = Lerp(.7f, 1.9f, strength) * (.6f + .5f * Stamina) * (.8f + .4f * (float)random.NextDouble());
        }

        private void Rest()
        {
            Running = false;
            moodLeft = Lerp(2.6f, 1.5f, strength * Stamina) * (.8f + .4f * (float)random.NextDouble());
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * Clamp(t, 0f, 1f);
        private static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
    }
}
