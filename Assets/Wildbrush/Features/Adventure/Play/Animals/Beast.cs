using UnityEngine;

namespace Wildbrush.Adventure.Play.Wild
{
    internal enum Species { Deer, Rabbit, Fox, Bear, Duck, Owl, Songbird }

    internal enum Mood
    {
        Idle, Look, Graze, Drink, Walk, Sleep, Flee,
        // birds
        Hop, Fly,
        // the bear
        Stand, Growl, Come, Eat, Leave,
        // the fox
        Eyes, Sit, Beg, Curl, Play, Follow, Lead
    }

    /// <summary>What one kind of animal is like. The gaits are the speeds its clips were made for.</summary>
    internal sealed class Nature
    {
        public string Id, Model;
        /// <summary>Metres a second of the clips Walk, Trot and Run; no trot is 0.</summary>
        public float Walk, Trot, Run;
        /// <summary>How fast it runs from someone.</summary>
        public float Hurry;
        /// <summary>It notices one who walks from here, runs at once from here, and feels safe again from here.</summary>
        public float See, Shy, Safe;
        public float Girth, Turn;
        /// <summary>So near, and in view, one has met it.</summary>
        public float Meet;

        private static readonly Nature[] all =
        {
            new Nature { Id = "deer", Model = "Deer", Walk = .9f, Trot = 2.6f, Run = 6.5f, Hurry = 6.5f, See = 38f, Shy = 13f, Safe = 52f, Girth = .45f, Turn = 75f, Meet = 40f },
            new Nature { Id = "rabbit", Model = "Rabbit", Walk = .22f, Run = 2.2f, Hurry = 3.9f, See = 15f, Shy = 5f, Safe = 20f, Girth = .15f, Turn = 160f, Meet = 14f },
            new Nature { Id = "fox", Model = "Fox", Walk = .55f, Trot = 1.5f, Run = 3.6f, Hurry = 5.2f, See = 30f, Shy = 6f, Safe = 45f, Girth = .22f, Turn = 130f, Meet = 26f },
            new Nature { Id = "bear", Model = "Bear", Walk = .9f, Run = 7f, Hurry = 6f, See = 40f, Shy = 18f, Safe = 45f, Girth = .75f, Turn = 60f, Meet = 70f },
            new Nature { Id = "duck", Model = "Duck", Walk = .35f, Run = .9f, Hurry = .9f, See = 20f, Shy = 4.5f, Safe = 30f, Girth = .2f, Turn = 80f, Meet = 25f },
            new Nature { Id = "owl", Model = "Owl", Walk = .3f, Run = .6f, Hurry = .6f, See = 18f, Shy = 6f, Safe = 25f, Girth = .15f, Turn = 60f, Meet = 18f },
            new Nature { Id = "songbird", Model = "Songbird", Walk = .3f, Run = .6f, Hurry = .6f, See = 11f, Shy = 5f, Safe = 20f, Girth = .06f, Turn = 200f, Meet = 10f }
        };

        public static Nature Of(Species species) => all[(int)species];

        /// <summary>
        /// The gait for this speed and how fast its clip is played so that the feet stay where they touch: 0 stands,
        /// 1 Walk, 2 Trot, 3 Run. The one it has now is kept a little longer, so it never flickers between two.
        /// </summary>
        public int Gait(float speed, int now, out float rate)
        {
            rate = 1f;
            if (speed < (now == 0 ? .07f : .04f)) return 0;
            float keep = now == 1 ? 1.15f : .87f;
            float next = Trot > 0f ? Trot : Run;
            int gait = 1;
            if (speed > Mathf.Sqrt(Walk * next) * (now <= 1 ? keep : .87f)) gait = Trot > 0f ? 2 : 3;
            if (gait == 2 && speed > Mathf.Sqrt(Trot * Run) * (now == 3 ? .87f : 1.15f)) gait = 3;
            rate = speed / (gait == 1 ? Walk : gait == 2 ? Trot : Run);
            return gait;
        }
    }

    /// <summary>The one on foot, as animals notice them.</summary>
    internal struct Walker
    {
        public Vector3 At;
        public float Yaw, Speed;
        /// <summary>Crouching: heard and seen from half as far.</summary>
        public bool Low;
        /// <summary>In the cabin or a cave: not there at all for them.</summary>
        public bool Away;
        /// <summary>Whose it is when several play: the place at the table, 0 the host.</summary>
        public int Slot;
        public bool Running => Speed > 4f;
        public bool Still => Speed < .4f;
    }

    /// <summary>One animal.</summary>
    internal sealed class Beast
    {
        public Species Species;
        public Nature Nature;
        public bool Stag;
        /// <summary>Which one it is, the same for all who play together.</summary>
        public int Id;
        /// <summary>The place at the table of the one it last minded: the nearest.</summary>
        public int With;
        public Mood Mood;
        public Vector3 At;
        /// <summary>The slope it stands on, eased.</summary>
        public Vector3 Up = Vector3.up;
        public float Yaw, Speed, Turning;
        /// <summary>Seconds until it does something else, and seconds in this mood.</summary>
        public float Timer, For;
        /// <summary>0 easy, from .35 it looks up, at 1 it is off.</summary>
        public float Unease;
        public float Seed, Far;
        /// <summary>0 on its feet to 1 lying or sitting; <see cref="Pose"/> says which.</summary>
        public float Down;
        public string Pose;
        public Vector2 Goal;
        public bool HasGoal;
        public Band Band;
        public bool Gone;
        /// <summary>In the air: how far along, and how long still.</summary>
        public float Air, AirLeft;

        internal float FleeIn = -1f, Lag, SteerIn, Heading, Stuck, Bend, BendFor, Peak, AirWay, Call;
        internal bool Clear = true, Greeted;
        internal Vector3 From, To, Perch;

        public void Turn(Mood mood, float seconds)
        {
            if (Mood != mood) For = 0f;
            Mood = mood;
            Timer = seconds;
        }
    }

    /// <summary>Those that live together: one watches while the others eat.</summary>
    internal sealed class Band
    {
        public Species Species;
        public Vector2 Home, Spot;
        public int Count;
        public Beast Watcher;
        public bool Out;
        internal float WatchFor, StayFor, RestTill;
        internal bool Drinking, Drank, Sought, HasShore;
        internal Vector2 Shore, Water;
    }

    /// <summary>Food lying on the ground that a fox or bear may take.</summary>
    internal sealed class Food
    {
        public string Item;
        public Vector3 At;
        /// <summary>1 untouched to 0 eaten.</summary>
        public float Left = 1f;
        /// <summary>Left there for them with E; else it is a thing that lies on the ground for anyone.</summary>
        public bool Given = true;
        /// <summary>An animal ate it, it was not only given up or picked up again.</summary>
        public bool Eaten;
    }
}
