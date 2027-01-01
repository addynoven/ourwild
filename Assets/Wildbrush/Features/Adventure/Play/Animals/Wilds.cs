using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>
    /// The minds of all animals round the walker, without a picture: who is about at this hour, what they
    /// hear and see, where they go. Their homes come from the map and stay the same; only those near the walker
    /// are awake, never more than <see cref="Most"/>.
    /// </summary>
    internal sealed partial class Wilds
    {
        public const int Most = 14;
        /// <summary>None is further away than this.</summary>
        public const float Reach = 160f;
        private const float Wakes = 125f;

        public readonly List<Beast> Beasts = new List<Beast>();
        public readonly List<Band> Bands = new List<Band>();
        public readonly List<Food> Foods = new List<Food>();
        /// <summary>What was heard or seen just now, for sounds and tales: "ran", "flew", "landed", "hoot", "sing",
        /// "quack", "stood", "growl", "came", "reached", "ate", "sat", "yip", "arrived".</summary>
        public readonly List<(string what, Beast who, Vector3 at)> News = new List<(string, Beast, Vector3)>();
        public readonly Footing Footing;
        public readonly Friendship Friends;
        public float Hour = 12f;
        /// <summary>From a meal: 0 to 1, how much less they mind the walker.</summary>
        public float Calm;
        public Walker Walker;
        /// <summary>The walkers of the friends, when several play. Alone it is empty.</summary>
        public readonly List<Walker> Others = new List<Walker>();
        private Walker own;
        private int ids, turns;
        /// <summary>Kinds that stay away, because there is no model of them.</summary>
        public readonly HashSet<Species> Without = new HashSet<Species>();

        private readonly WorldData world;
        private readonly System.Random random;
        private float lookIn, fresh = 3f;
        private Vector3 threat;
        private bool begun;

        public Wilds(WorldData world, Friendship friends, int seed)
        {
            this.world = world;
            Friends = friends;
            random = new System.Random(seed);
            // A huge world is searched from afar, so that looking for homes lays none of it.
            Footing = new Footing(world.Afar());
            MakeHomes();
            MakeDens();
            if (world.Huge) Footing = new Footing(world);
        }

        public bool Dark => Hour < 5.5f || Hour >= 20.5f;
        private bool Between(float from, float to) => from <= to ? Hour >= from && Hour < to : Hour >= from || Hour < to;
        private float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();
        private static float Toward(float x, float z) => Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        private static Vector2 Way(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
        private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
        private float ToWalker(Beast b) => Toward(Walker.At.x - b.At.x, Walker.At.z - b.At.z);
        private void Say(string what, Beast who) => News.Add((what, who, who.At));

        // ---- homes ----

        /// <summary>Herds, burrows and flocks: at the clearings and lakes of the map, and some in the woods between.</summary>
        private void MakeHomes()
        {
            var own = new System.Random(world.Seed * 31 + 7);
            int number = 0;
            void Home(Species species, float x, float z, int count) =>
                Bands.Add(new Band { Species = species, Home = new Vector2(x, z), Spot = new Vector2(x, z), Count = count });
            foreach (MapPlace place in world.Spots)
                if (place.Type == PlaceType.Clearing)
                {
                    bool deer = number++ % 3 != 2;
                    Home(deer ? Species.Deer : Species.Rabbit, place.X, place.Z, deer ? 3 + own.Next(3) : 2 + own.Next(2));
                }
                else if (place.Type == PlaceType.BerryPatch) Home(Species.Rabbit, place.X, place.Z, 2);
                else if (place.Type == PlaceType.Lake && place.Radius > 9f)
                {
                    for (int i = 0; i < 12; i++)
                    {
                        Vector2 at = new Vector2(place.X, place.Z) + Way(own.Next(360)) * (place.Radius * .7f * (float)own.NextDouble());
                        if (!Footing.Wet(at.x, at.y)) continue;
                        Home(Species.Duck, at.x, at.y, 2 + own.Next(3));
                        break;
                    }
                }
            // Between them the most open spot of every hundred metres, so that no wood is empty.
            const float cell = 104f;
            WorldData land = world.Afar();
            int half = Mathf.FloorToInt((world.WalkRadius - 20f) / cell);
            for (int gz = -half; gz <= half; gz++)
            for (int gx = -half; gx <= half; gx++)
            {
                int kind = own.Next(100);
                Vector2 best = default;
                float least = 2f;
                for (int i = 0; i < 6; i++)
                {
                    var at = new Vector2((gx + (float)own.NextDouble() - .5f) * cell, (gz + (float)own.NextDouble() - .5f) * cell);
                    if (least <= .05f) continue;
                    float cover = land.Cover(at.x, at.y);
                    if (cover >= least || !Footing.Open(at.x, at.y, .5f, false, 12f)) continue;
                    least = cover;
                    best = at;
                }
                if (least > 1f || kind >= 75) continue;
                bool taken = false;
                foreach (Band band in Bands)
                    if (band.Species != Species.Duck && (band.Home - best).sqrMagnitude < 60f * 60f)
                        taken = true;
                if (!taken) Home(kind < 42 ? Species.Deer : Species.Rabbit, best.x, best.y, kind < 42 ? 3 + own.Next(3) : 2 + own.Next(2));
            }
        }

        // ---- each frame ----

        public void Tick(float dt, in Walker walker)
        {
            if (!begun || Others.Count == 0 && (walker.At - own.At).sqrMagnitude > 40f * 40f)
            {
                // Just arrived, or carried somewhere else: those of the old place are not here.
                begun = true;
                Clear();
                fresh = 3f;
            }
            own = Walker = walker;
            fresh -= dt;
            lookIn -= dt;
            if (lookIn <= 0f)
            {
                lookIn = .25f;
                Fill();
                foreach (Walker other in Others)
                {
                    Walker = other;
                    Fill();
                }
                Walker = walker;
            }
            foreach (Band band in Bands)
                if (band.Out)
                    BandTick(band, dt);
            DenRounds(dt);
            Visit(dt);
            // The fox and the birds come to one walker after the other.
            if (Others.Count > 0)
            {
                int turn = ++turns % (Others.Count + 1);
                if (turn > 0) Walker = Others[turn - 1];
            }
            FoxCome(dt);
            BirdsCome(dt);
            for (int i = Beasts.Count - 1; i >= 0; i--)
            {
                Beast b = Beasts[i];
                // Each minds whoever is nearest.
                Walker = Nearest(b.At);
                b.With = Walker.Slot;
                b.Far = (Flat(b.At) - Flat(Walker.At)).magnitude;
                b.Lag += dt;
                // Those far off think and step less often.
                if (b.Lag >= (b.Far < 45f || b.Mood == Mood.Fly ? 0f : b.Far < 90f ? .045f : .1f))
                {
                    float step = Mathf.Min(b.Lag, .15f);
                    b.Lag = 0f;
                    Act(b, step);
                }
                if (b.Gone || b.Far > Reach) Drop(b);
            }
            Walker = walker;
            // For the eyes and ears of this game it is this walker's distance again.
            if (Others.Count > 0)
                foreach (Beast b in Beasts) b.Far = (Flat(b.At) - Flat(walker.At)).magnitude;
        }

        /// <summary>The walker nearest to this; one out of doors before one inside.</summary>
        private Walker Nearest(Vector3 at)
        {
            Walker best = own;
            if (Others.Count == 0) return best;
            float least = (Flat(at) - Flat(own.At)).magnitude + (own.Away ? 1000f : 0f);
            foreach (Walker other in Others)
            {
                float far = (Flat(at) - Flat(other.At)).magnitude + (other.Away ? 1000f : 0f);
                if (far >= least) continue;
                least = far;
                best = other;
            }
            return best;
        }

        /// <summary>A guest's animals came from the host: which of them is the fox.</summary>
        public void Mirrored() => Fox = Beasts.Find(b => b.Species == Species.Fox);

        /// <summary>
        /// A guest's mirrored animals are this game's from now on: it begins to think from where they stand. Each
        /// goes to the nearest home of its kind, so that no second herd wakes beside it.
        /// </summary>
        public void TakeOver(in Walker walker)
        {
            own = Walker = walker;
            begun = true;
            fresh = 0f;
            foreach (Beast b in Beasts)
            {
                ids = Mathf.Max(ids, b.Id);
                b.Heading = b.Yaw;
                if (b.Species == Species.Bear)
                {
                    Den near = null;
                    foreach (Den den in dens)
                        if (den.Out == null && (near == null || (den.Home - Flat(b.At)).sqrMagnitude < (near.Home - Flat(b.At)).sqrMagnitude))
                            near = den;
                    if (near != null) near.Out = b;
                    continue;
                }
                Band home = null;
                foreach (Band band in Bands)
                    if (band.Species == b.Species && (home == null || (band.Home - Flat(b.At)).sqrMagnitude < (home.Home - Flat(b.At)).sqrMagnitude))
                        home = band;
                if (home == null || (home.Home - Flat(b.At)).magnitude > 120f) continue;
                b.Band = home;
                home.Out = true;
            }
            Mirrored();
        }

        public void Clear()
        {
            Beasts.Clear();
            foreach (Band band in Bands) Reset(band);
            foreach (Den den in dens) den.Out = null;
            Fox = null;
        }

        private static void Reset(Band band)
        {
            band.Out = band.Drinking = false;
            band.Watcher = null;
            band.Spot = band.Home;
        }

        private void Drop(Beast b)
        {
            Beasts.Remove(b);
            if (b == Fox) Fox = null;
            foreach (Den den in dens)
                if (den.Out == b)
                    den.Out = null;
            if (b.Band == null) return;
            if (b.Band.Watcher == b) b.Band.Watcher = null;
            foreach (Beast other in Beasts)
                if (other.Band == b.Band)
                    return;
            Reset(b.Band);
            b.Band.RestTill = 20f;
        }

        private Beast Add(Species species, float x, float z)
        {
            var b = new Beast { Id = ++ids, Species = species, Nature = Nature.Of(species), Seed = Range(0f, 1f), Yaw = Range(0f, 360f) };
            b.Heading = b.Yaw;
            b.At = new Vector3(x, species == Species.Duck ? WorldData.WaterLevel : Footing.Height(x, z, species == Species.Fox), z);
            b.Far = (Flat(b.At) - Flat(Walker.At)).magnitude;
            b.Turn(Mood.Idle, Range(.5f, 5f));
            Beasts.Add(b);
            return b;
        }

        /// <summary>Would nobody see something appear here? Far off in the haze, or behind the walker.</summary>
        internal bool Unseen(float x, float z, float hidden = 85f)
        {
            if (Others.Count == 0) return Unseen(Walker, x, z, hidden);
            if (!Unseen(own, x, z, hidden)) return false;
            foreach (Walker other in Others)
                if (!Unseen(other, x, z, hidden))
                    return false;
            return true;
        }

        private bool Unseen(in Walker Walker, float x, float z, float hidden)
        {
            float dx = x - Walker.At.x, dz = z - Walker.At.z, far = Mathf.Sqrt(dx * dx + dz * dz);
            if (fresh > 0f) return far > 16f;
            if (far > hidden) return true;
            return far > 28f && Mathf.Abs(Mathf.DeltaAngle(Walker.Yaw, Toward(dx, dz))) > 75f;
        }

        private int Room => Most * (1 + Others.Count) - Beasts.Count;

        /// <summary>The nearest homes with room for all who live there wake; those too far fall asleep.</summary>
        private void Fill()
        {
            Vector2 me = Flat(Walker.At);
            Dens();
            for (int tries = 0; tries < 2; tries++)
            {
                Band next = null;
                float nearest = Wakes;
                foreach (Band band in Bands)
                {
                    if (tries == 0 && band.RestTill > 0f) band.RestTill -= .25f;
                    // Two places are kept for the fox and a bear, and birds want one or two.
                    if (band.Out || band.RestTill > 0f || Without.Contains(band.Species) || band.Count > Room - 3) continue;
                    float far = (band.Home - me).magnitude;
                    if (far >= nearest || !Unseen(band.Home.x, band.Home.y)) continue;
                    if (Taken(band, far)) continue;
                    nearest = far;
                    next = band;
                }
                if (next == null) return;
                Wake(next);
            }
        }

        /// <summary>
        /// Is there one of these near already: one herd of deer, two families of the others? A herd far off that
        /// nobody sees makes way for a much nearer one.
        /// </summary>
        private bool Taken(Band wanted, float far)
        {
            int others = 0;
            Band old = null;
            foreach (Band band in Bands)
            {
                if (!band.Out || band.Species != wanted.Species) continue;
                // A friend's herd on the other side of the valley is not one near here.
                if (Others.Count > 0 && (band.Home - Flat(Walker.At)).magnitude > Reach) continue;
                others++;
                old = band;
            }
            if (others < (wanted.Species == Species.Deer ? 1 : 2)) return false;
            if (wanted.Species != Species.Deer) return true;
            foreach (Beast b in Beasts)
                if (b.Band == old && (b.Far < far + 40f || !Unseen(b.At.x, b.At.z)))
                    return true;
            for (int i = Beasts.Count - 1; i >= 0; i--)
                if (Beasts[i].Band == old)
                    Drop(Beasts[i]);
            return true; // it comes at the next look
        }

        private int Same(Species species)
        {
            int count = 0;
            foreach (Beast b in Beasts)
                if (b.Species == species)
                    count++;
            return count;
        }

        private void Wake(Band band)
        {
            for (int i = 0; i < band.Count; i++)
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    Vector2 at = band.Home + Way(Range(0f, 360f)) * Range(.5f, 3f + band.Count * 1.2f);
                    if (band.Species == Species.Duck ? !Footing.Wet(at.x, at.y) : !Footing.Open(at.x, at.y, .5f)) continue;
                    if (Crowded(at, 1.1f, null)) continue;
                    Beast b = Add(band.Species, at.x, at.y);
                    b.Band = band;
                    b.Stag = band.Species == Species.Deer && i == 0 && band.Count > 3;
                    band.Out = true;
                    if (band.Species == Species.Deer && LyingHours) b.Turn(Mood.Sleep, 10f);
                    if (b.Mood == Mood.Sleep)
                    {
                        b.Pose = "LieDown";
                        b.Down = 1f;
                    }
                    break;
                }
            if (!band.Out) band.RestTill = 30f;
        }

        private bool Crowded(Vector2 at, float keep, Beast but)
        {
            foreach (Beast b in Beasts)
                if (b != but && b.Mood != Mood.Fly && (Flat(b.At) - at).sqrMagnitude < keep * keep)
                    return true;
            return false;
        }

        // ---- ears and eyes ----

        /// <summary>From how far it notices the walker as they are now.</summary>
        internal float Notices(Beast b)
        {
            if (Walker.Away) return 0f;
            float reach = b.Nature.See * (Walker.Running ? 1.5f : Walker.Low ? .42f : Walker.Still ? .7f : 1f);
            // From behind only what it hears.
            if (b.Far > 6f && !Walker.Running && Mathf.Abs(Mathf.DeltaAngle(b.Yaw, ToWalker(b))) > 110f) reach *= .65f;
            if (Dark) reach *= .8f;
            return reach * (1f - .5f * Mathf.Clamp01(Calm));
        }

        private float ShyAt(Beast b) => Walker.Away ? 0f : b.Nature.Shy * (Walker.Low ? .45f : 1f) * (1f - .4f * Mathf.Clamp01(Calm));

        /// <summary>Unease grows the nearer the walker is, and goes when they stand still or leave.</summary>
        private void Sense(Beast b, float dt)
        {
            float reach = Notices(b);
            if (b.Far < reach)
            {
                float close = 1f - b.Far / reach;
                b.Unease += (.06f + 1.9f * close * close) * (Walker.Running ? 2f : 1f) * dt;
                threat = Walker.At;
                if (b.Far < ShyAt(b)) b.Unease = Mathf.Max(b.Unease, 1f);
            }
            else b.Unease -= .11f * dt;
            b.Unease = Mathf.Clamp(b.Unease, 0f, 1.3f);
        }

        /// <summary>A loud sound: an axe, a fall, a shout. Near ones run, further ones lift their heads.</summary>
        public void Noise(Vector3 at, float loudness)
        {
            float reach = 75f * Mathf.Clamp01(loudness);
            if (reach < 1f) return;
            foreach (Beast b in Beasts)
            {
                float far = (Flat(b.At) - Flat(at)).magnitude;
                if (far >= reach) continue;
                float heard = 1.5f * (1f - far / reach);
                if (b.Species == Species.Fox) heard *= 1f - .7f * (float)Friends.Trust;
                if (b.Species == Species.Bear)
                {
                    BearHears(b);
                    continue;
                }
                b.Unease = Mathf.Clamp(Mathf.Max(b.Unease, .4f) + heard * .6f, 0f, 1.3f);
                threat = at;
            }
        }

        // ---- moving ----

        private bool MayStand(Beast b, float x, float z)
        {
            if (b.Species == Species.Duck) return Footing.Wet(x, z);
            return Footing.Open(x, z, b.Nature.Girth, b.Species == Species.Fox && Friends.AtHome, b.Species == Species.Bear ? 26f : b.Species == Species.Fox ? 2f : 0f);
        }

        /// <summary>The open way nearest to the one it wants to go.</summary>
        private bool Steer(Beast b, float wish, float pace)
        {
            float look = b.Nature.Girth + Mathf.Clamp(pace * .75f, .45f, 5f);
            if (b.BendFor > 0f) wish += b.Bend;
            bool stuck = !MayStand(b, b.At.x, b.At.z);
            // Rather a little to the side it already turns to.
            float side = Mathf.DeltaAngle(b.Yaw, wish) >= 0f ? -1f : 1f;
            for (int i = 0; i < 13; i++)
            {
                float yaw = wish + ((i + 1) / 2) * (i % 2 == 0 ? -side : side) * 26f;
                Vector2 way = Way(yaw);
                bool open = MayStand(b, b.At.x + way.x * look, b.At.z + way.y * look);
                if (open && !stuck) open = MayStand(b, b.At.x + way.x * look * .45f, b.At.z + way.y * look * .45f);
                if (!open) continue;
                b.Heading = yaw;
                return true;
            }
            return false;
        }

        /// <summary>
        /// A step towards this heading: it gets up first if it lay, turns no faster than its kind can, slows
        /// down in tight turns and always goes where its nose points. False while there is no way.
        /// </summary>
        private bool Go(Beast b, float wish, float pace, float dt)
        {
            if (!Rise(b, dt)) return true;
            b.SteerIn -= dt;
            b.BendFor -= dt;
            if (b.SteerIn <= 0f)
            {
                b.SteerIn = pace > 2f ? .12f : .22f + .1f * b.Seed;
                b.Clear = Steer(b, wish, pace);
            }
            float off = Mathf.DeltaAngle(b.Yaw, b.Heading), most = b.Nature.Turn * (pace > b.Nature.Walk * 2f ? 2f : 1f);
            b.Turning = Mathf.MoveTowards(b.Turning, Mathf.Clamp(off * 3.2f, -most, most), most * 5f * dt);
            b.Yaw = Mathf.Repeat(b.Yaw + b.Turning * dt, 360f);
            float straight = Mathf.InverseLerp(120f, 35f, Mathf.Abs(off));
            float want = b.Clear ? pace * Mathf.Lerp(.3f, 1f, straight) : 0f;
            b.Speed = Mathf.MoveTowards(b.Speed, want, (pace > b.Speed ? Mathf.Max(1.2f, pace * 1.4f) : Mathf.Max(1.6f, b.Speed * 1.8f)) * dt);
            Vector3 was = b.At;
            Step(b, dt);
            float made = (Flat(b.At) - Flat(was)).magnitude;
            b.Stuck = made < pace * dt * .2f ? b.Stuck + dt : Mathf.Max(0f, b.Stuck - dt * 2f);
            if (b.Stuck > 1.5f)
            {
                // Go round it for a while, on a side chosen once.
                b.Stuck = 0f;
                b.Bend = random.Next(2) == 0 ? 85f : -85f;
                b.BendFor = Range(1.5f, 3.5f);
                b.SteerIn = 0f;
            }
            return b.Clear;
        }

        private void Step(Beast b, float dt)
        {
            Vector2 way = Way(b.Yaw);
            float x = b.At.x + way.x * b.Speed * dt, z = b.At.z + way.y * b.Speed * dt;
            bool swims = b.Species == Species.Duck, guest = b.Species == Species.Fox;
            if (!swims) Footing.Push(ref x, ref z, b.Nature.Girth);
            if (!MayStand(b, x, z) && MayStand(b, b.At.x, b.At.z))
            {
                // Its nose is at the water or a wall: it stays and turns.
                b.Speed = Mathf.MoveTowards(b.Speed, 0f, 12f * dt);
                b.SteerIn = Mathf.Min(b.SteerIn, .05f);
                x = b.At.x;
                z = b.At.z;
            }
            float ground = swims ? WorldData.WaterLevel : Footing.Height(x, z, guest);
            // Up a step in a small jump, not at once.
            float y = Mathf.MoveTowards(b.At.y, ground, Mathf.Max(2.4f, b.Speed * 1.3f) * dt);
            b.At = new Vector3(x, y, z);
            if (swims) return;
            Vector3 up = guest && ground - world.Height(x, z) > .02f ? Vector3.up : Footing.Slope(x, z, b.Nature.Girth + .25f);
            b.Up = Vector3.Lerp(b.Up, up, 1f - Mathf.Exp(-6f * dt)).normalized;
        }

        /// <summary>Stand, and turn to this way if it is far off. In place it turns slowly.</summary>
        private void Rest(Beast b, float dt, float? face = null)
        {
            b.Speed = Mathf.MoveTowards(b.Speed, 0f, Mathf.Max(1.6f, b.Speed * 2.5f) * dt);
            float turn = 0f;
            if (face.HasValue && b.Down <= 0f)
            {
                float off = Mathf.DeltaAngle(b.Yaw, face.Value);
                if (Mathf.Abs(off) > (Mathf.Abs(b.Turning) > 1f ? 3f : 22f)) turn = Mathf.Clamp(off * 2.5f, -b.Nature.Turn, b.Nature.Turn);
            }
            b.Turning = Mathf.MoveTowards(b.Turning, turn, b.Nature.Turn * 4f * dt);
            b.Yaw = Mathf.Repeat(b.Yaw + b.Turning * dt, 360f);
            if (b.Speed > .01f) Step(b, dt);
        }

        /// <summary>Up on its feet; true when it is.</summary>
        private static bool Rise(Beast b, float dt)
        {
            if (b.Down <= 0f) return true;
            b.Speed = b.Turning = 0f;
            b.Down = Mathf.Max(0f, b.Down - dt / (b.Unease > .9f ? .55f : b.Pose == "Sit" ? .7f : 1.5f));
            return b.Down <= 0f;
        }

        /// <summary>Lie or sit down in this pose; from another pose it gets up first. True when it lies.</summary>
        private bool Settle(Beast b, string pose, float dt)
        {
            Rest(b, dt);
            if (b.Speed > .02f) return false;
            if (b.Pose != pose)
            {
                if (!Rise(b, dt)) return false;
                b.Pose = pose;
            }
            b.Down = Mathf.Min(1f, b.Down + dt / (pose == "Sit" ? 1.1f : 2.6f));
            return b.Down >= 1f;
        }

        private bool Reached(Beast b, float within) => (b.Goal - Flat(b.At)).sqrMagnitude < within * within;
        private float ToGoal(Beast b) => Toward(b.Goal.x - b.At.x, b.Goal.y - b.At.z);

        private void Act(Beast b, float dt)
        {
            b.Timer -= dt;
            b.For += dt;
            if (b.Mood == Mood.Fly)
            {
                Airborne(b, dt);
                return;
            }
            switch (b.Species)
            {
                case Species.Deer:
                case Species.Rabbit: Grazer(b, dt); break;
                case Species.Duck: Duck(b, dt); break;
                case Species.Songbird: Songbird(b, dt); break;
                case Species.Owl: Owl(b, dt); break;
                case Species.Bear: Bear(b, dt); break;
                case Species.Fox: FoxAct(b, dt); break;
            }
        }
    }
}
