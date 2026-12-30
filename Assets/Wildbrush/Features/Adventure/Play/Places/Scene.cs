using System;
using System.Collections.Generic;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One model of a scene, in the metres of its place: +z is the way in and the view.</summary>
    public struct Piece
    {
        public string Model;
        /// <summary>Y over the land right there, or over the middle of the place when <see cref="Level"/>.</summary>
        public float X, Y, Z, Yaw, Scale;
        public bool Level;
        /// <summary>Not drawn beyond this far.</summary>
        public float Reach;
    }

    /// <summary>Something one cannot walk through: round when <see cref="Round"/> is over 0, else a turned box.</summary>
    public struct SceneSolid
    {
        public float X, Z, Yaw, Round, HalfX, HalfZ, High;
        /// <summary>The piece it belongs to; -1 for a part of the main model.</summary>
        public int Piece;
    }

    /// <summary>Sit here, or lie down when it is a bed. Y as in <see cref="Piece"/>.</summary>
    public struct SceneSeat
    {
        public float X, Y, Z, Yaw;
        public bool Bed;
        public int Piece;
    }

    /// <summary>Where a find may lie. Y as in <see cref="Piece"/>.</summary>
    public struct SceneNook
    {
        public float X, Y, Z;
    }

    /// <summary>
    /// What stands at one place of the map, made of its seed alone: a main thing to see from afar, a free way in
    /// from the front, traces of whoever was here, a seat with a view and nooks for finds. No engine, no land:
    /// the same seed and place always give the same scene.
    /// </summary>
    public sealed partial class Scene
    {
        public const int Least = 6, Most = 20, Nook = 8;
        /// <summary>Half the width of the way in that stays free.</summary>
        public const float Way = 1.1f;
        private const float Near = 90f, Middle = 170f, Far = 250f;

        public readonly MapPlace Place;
        public readonly int Index;
        /// <summary>The plan of the main model ("PlanRuinChapel"), or null.</summary>
        public string Plan { get; private set; }
        public readonly List<Piece> Pieces = new List<Piece>();
        public readonly List<SceneSolid> Solids = new List<SceneSolid>();
        public readonly List<SceneSeat> Seats = new List<SceneSeat>();
        public readonly List<SceneNook> Nooks = new List<SceneNook>();

        private struct Kept
        {
            public float X, Z, Round, HalfX, HalfZ;
        }

        private readonly List<Kept> kept = new List<Kept>();
        private readonly int seed;
        private int asked;

        public Scene(int seed, in MapPlace place, int index)
        {
            this.seed = seed;
            Place = place;
            Index = index;
            Compose();
            Finish();
        }

        /// <summary>Has this kind of place a scene? The others are made by other parts, or only name a stretch of land.</summary>
        public static bool Has(PlaceType type) =>
            type != PlaceType.Cabin && type != PlaceType.Cave && type != PlaceType.Lake && type != PlaceType.Start;

        /// <summary>From the metres of a place to the world, as PlanBuilding does it.</summary>
        public static void Out(in MapPlace place, float x, float z, out float worldX, out float worldZ)
        {
            double turn = place.Yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(turn), cos = (float)Math.Cos(turn);
            worldX = place.X + x * cos + z * sin;
            worldZ = place.Z + z * cos - x * sin;
        }

        // ---- dice: every question has its own number, in the order they are asked ----

        private float Roll(float from, float to) => from + (to - from) * (float)Hash.Seeded(seed).Add("scene").Add(Index).Add(asked++).Unit;
        private int Below(int count) => Math.Min(count - 1, (int)Roll(0f, count));
        private string One(params string[] names) => names[Below(names.Length)];

        // ---- putting things down ----

        /// <summary>How much room a model takes at scale 1, and how high it is. False: it is soft, one walks through.</summary>
        private static bool Body(string model, out float round, out float halfX, out float halfZ, out float high)
        {
            (round, halfX, halfZ, high) = model switch
            {
                "BoulderA" => (2.2f, 0f, 0f, 3.9f),
                "BoulderB" => (1.8f, 0f, 0f, 5.7f),
                "BoulderC" => (0f, 3.3f, 1.8f, 2.8f),
                "CliffBlockA" => (0f, 4.8f, 2.3f, 6.6f),
                "CliffBlockB" => (0f, 5.7f, 2.2f, 7f),
                "RockPile" => (.6f, 0f, 0f, .85f),
                "RockSlab" => (.42f, 0f, 0f, .37f),
                "RockMossyA" => (.34f, 0f, 0f, .43f),
                "RockMossyB" => (.26f, 0f, 0f, .57f),
                "Crate" => (0f, .32f, .28f, .6f),
                "LogLying" => (0f, 1.2f, .18f, .36f),
                "Stump" => (.5f, 0f, 0f, 1.2f),
                "Tent" => (0f, 1.1f, .72f, .95f),
                "Rowboat" => (0f, .8f, 2.1f, .75f),
                "Signpost" => (.12f, 0f, 0f, 2.9f),
                "Birch" => (.2f, 0f, 0f, 19f),
                "CabinStool" => (.18f, 0f, 0f, .46f),
                "CampOld" => (0f, 3.2f, 2.3f, 0f),
                "Campfire" => (.75f, 0f, 0f, 0f),
                "RootArch" => (0f, .9f, .55f, 0f),
                "ClayBank" => (1.1f, 0f, 0f, 0f),
                _ => (0f, 0f, 0f, 0f)
            };
            return high > 0f;
        }

        private static float ReachOf(string model, float scale)
        {
            switch (model)
            {
                case "RadioTower": return 900f;
                case "RuinChapel": return 420f;
                case "Lantern": case "Axe": case "Mug": case "Oar": case "Basket": case "CabinStool": return 60f;
                case "Tent": case "Signpost": case "Rowboat": case "Birch": case "Campfire": return Middle;
            }
            if (model.StartsWith("Boulder", StringComparison.Ordinal) || model.StartsWith("Cliff", StringComparison.Ordinal)) return scale > .45f ? Far : Middle;
            return model.StartsWith("Ruin", StringComparison.Ordinal) || model == "StoneCircle" || model == "Well" || model == "CampOld" || model == "BridgeSmall" ? Far : Near;
        }

        /// <summary>Put it exactly here, whatever is around.</summary>
        private int Set(string model, float x, float z, float yaw, float scale = 1f, float y = 0f, bool level = false, bool room = true)
        {
            Pieces.Add(new Piece { Model = model, X = x, Y = y, Z = z, Yaw = yaw, Scale = scale, Level = level, Reach = ReachOf(model, scale) });
            int index = Pieces.Count - 1;
            bool solid = Body(model, out float round, out float halfX, out float halfZ, out float high);
            if (!room || round <= 0f && halfX <= 0f) return index;
            if (solid) Solids.Add(new SceneSolid { X = x, Z = z, Yaw = yaw, Round = round * scale, HalfX = halfX * scale, HalfZ = halfZ * scale, High = high * scale, Piece = index });
            Keep(x, z, round > 0f ? round * scale : (float)Math.Sqrt(halfX * halfX + halfZ * halfZ) * scale);
            return index;
        }

        private void Keep(float x, float z, float round) => kept.Add(new Kept { X = x, Z = z, Round = round });
        private void KeepBox(float halfX, float halfZ) => kept.Add(new Kept { HalfX = halfX, HalfZ = halfZ });

        /// <summary>Is a circle here clear of all that stands, and of the way in?</summary>
        private bool Free(float x, float z, float round)
        {
            if (z > -.5f && Math.Abs(x) < Way + round) return false;
            foreach (Kept k in kept)
            {
                float dx = x - k.X, dz = z - k.Z;
                if (k.Round <= 0f)
                {
                    dx = Math.Max(0f, Math.Abs(dx) - k.HalfX);
                    dz = Math.Max(0f, Math.Abs(dz) - k.HalfZ);
                }
                float least = k.Round + round;
                if (dx * dx + dz * dz < least * least) return false;
            }
            return true;
        }

        /// <summary>
        /// A free spot for something this wide, first at this angle (degrees from the front, clockwise) and this far
        /// out, then further round. False when there is none: then the thing is left out.
        /// </summary>
        private bool Find(float angle, float far, float round, out float x, out float z)
        {
            for (int i = 0; i < 30; i++)
            {
                double a = (angle + (i + 1) / 2 * (i % 2 == 0 ? 12f : -12f)) * Math.PI / 180.0;
                float r = far + (i % 3 - 1) * .5f * (i > 0 ? 1f : 0f);
                x = (float)Math.Sin(a) * r;
                z = (float)Math.Cos(a) * r;
                if (r + round * .5f <= Edge && Free(x, z, round + .15f)) return true;
            }
            x = z = 0f;
            return false;
        }

        /// <summary>So far out things may stand: the ground of a place is level and free of trees to its radius.</summary>
        private float Edge => Math.Max(6f, Place.Radius - .5f);

        private static float Facing(float x, float z) => (float)(Math.Atan2(x, z) * 180.0 / Math.PI);

        private void Soft(string model, float x, float z, float scale)
        {
            if (Pieces.Count >= Most || z > 0f && Math.Abs(x) < Way * .7f) return;
            Set(model, x, z, Roll(0f, 360f), scale, room: false);
        }

        private void AddNook(float x, float z, float y = 0f)
        {
            if (Nooks.Count < Nook) Nooks.Add(new SceneNook { X = x, Y = y, Z = z });
        }

        /// <summary>Whatever the dice said: enough pieces, a seat, and all nooks in the free.</summary>
        private void Finish()
        {
            for (int i = 0; Pieces.Count < Least + 2 && i < 40; i++)
                if (Find(Roll(20f, 340f), Roll(.5f, .9f) * Edge, .4f, out float x, out float z))
                    Soft(One("FernA", "FernB", "BushLeafy", "MossPatch"), x, z, Roll(.8f, 1.3f));
            if (Seats.Count == 0) ViewSeat();
            for (int i = 0; Nooks.Count < Nook && i < 60; i++)
                if (Find(i * 137.5f + 160f, Roll(.45f, .9f) * Edge, .3f, out float x, out float z))
                {
                    AddNook(x, z);
                    Keep(x, z, .3f);
                }
            while (Nooks.Count < Nook) AddNook((Nooks.Count - 3.5f) * .5f, Edge + 1f);
        }
    }
}
