using System;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What happened here: the main thing of each kind of place, and the traces put round it.</summary>
    public sealed partial class Scene
    {
        public const float RadioX = 1.9f, RadioZ = 7.7f;

        private void Compose()
        {
            switch (Place.Type)
            {
                case PlaceType.Ruin: Ruin(); break;
                case PlaceType.Camp: Camp(); break;
                case PlaceType.RadioTower:
                    Plan = "PlanRadioTower";
                    Set("RadioTower", 0f, 0f, 0f, level: true);
                    KeepBox(5f, 5f);
                    ViewSeat();
                    Cache(Roll(110f, 150f), 8f);
                    Stones(Roll(200f, 230f), 9f);
                    Fence(Roll(280f, 310f), 9f);
                    break;
                case PlaceType.Lighthouse:
                    // The tower itself is a thing of the world (Places.Lighthouses).
                    Keep(0f, 0f, 6.9f);
                    // An old radio on a crate by the way: where a map has no radio tower, it is mended here.
                    Set("Crate", RadioX, RadioZ, 12f, 1.05f);
                    Set("ItemRadioPart", RadioX, RadioZ, 30f, 2.2f, .78f, room: false);
                    ViewSeat();
                    Cache(Roll(60f, 80f), 9f);
                    Boat(Roll(140f, 220f), 9.5f);
                    Woodwork(Roll(270f, 300f), 9f);
                    break;
                case PlaceType.Quarry: Quarry(); break;
                case PlaceType.Clearing: Clearing(); break;
                case PlaceType.BearDen:
                    // A hollow between rocks, open to the front. What sleeps in it is not ours.
                    Set(One("CliffBlockA", "CliffBlockB"), 0f, -Edge + 2.6f, Roll(-8f, 8f), .8f, -.4f);
                    Set("BoulderA", -5.2f, -2.6f, Roll(0f, 360f), .7f, -.3f);
                    Set("BoulderC", 5.6f, -2.4f, 90f + Roll(-15f, 15f), .6f, -.2f);
                    Soft("BranchesFallen", Roll(-2.2f, -1.4f), 1.5f, 1f);
                    Soft("BranchesFallen", Roll(1.6f, 2.4f), -1.2f, .8f);
                    AddNook(1.9f, -3.2f);
                    Woodwork(Roll(60f, 90f), 7.5f);
                    break;
                case PlaceType.FoxDen:
                    Set("RootArch", 0f, -1.6f, Roll(-10f, 10f), 1.5f);
                    Set("BoulderB", -2.6f, -3.2f, Roll(0f, 360f), .34f, -.2f);
                    Soft("FernA", 1.5f, -1.9f, 1.3f);
                    Soft("FernB", -1.4f, -1.1f, 1.1f);
                    AddNook(.9f, -.8f);
                    LogSeat(Roll(60f, 80f), 4.3f, true);
                    Flowers(Roll(250f, 290f), 4f);
                    break;
                case PlaceType.BerryPatch:
                    Cache(Roll(130f, 220f), 4.5f);
                    LogSeat(Roll(40f, 70f), 5f, false);
                    Fence(Roll(240f, 300f), 6.5f);
                    break;
                case PlaceType.MushroomWood:
                    Set("Stump", -.4f, -2.2f, Roll(0f, 360f), Roll(.8f, 1.1f));
                    AddNook(.9f, -1.9f);
                    LogSeat(Roll(40f, 80f), 4.5f, true);
                    Set("RootArch", -4.4f, -3f, Roll(0f, 360f), 1.3f);
                    Soft("MossPatch", -1.8f, -3.3f, 1.3f);
                    Soft("MossPatch", 1.7f, -3.6f, 1.1f);
                    Stones(Roll(200f, 230f), 7f);
                    break;
                case PlaceType.Pier:
                    Boat(Roll(-40f, -25f), 4f);
                    Signpost();
                    Cache(Roll(60f, 100f), 4f);
                    LogSeat(Roll(30f, 50f), 5f, false);
                    break;
            }
        }

        private void Ruin()
        {
            switch (Place.Look)
            {
                case 0:
                    Plan = "PlanRuinChapel";
                    Set("RuinChapel", 0f, 0f, 0f, level: true);
                    KeepBox(5.3f, 6.8f);
                    break;
                case 1:
                    Plan = "PlanRuinHouse";
                    Set("RuinHouse", 0f, 0f, 0f, level: true);
                    KeepBox(4.6f, 3.8f);
                    // A birch that came up inside, through the fallen back corner.
                    Set("Birch", 2.9f, -3.5f, Roll(0f, 360f), Roll(.45f, .6f), -.1f);
                    break;
                case 2:
                    Set("RuinWall", 0f, 0f, 0f, level: true);
                    Wall(-1.3f, 0f, 3.1f, .34f, 2f);
                    Wall(3f, 0f, 1.4f, .34f, 1f);
                    KeepBox(5f, 1.4f);
                    Set("Birch", -3.2f, -1.7f, Roll(0f, 360f), Roll(.5f, .65f), -.1f);
                    AddNook(-1.5f, -.75f);
                    break;
                case 3:
                    Set("RuinArch", 0f, 0f, 0f, level: true);
                    Wall(-1.95f, 0f, .65f, .42f, 4f);
                    Wall(1.95f, 0f, .65f, .42f, 4f);
                    Wall(-3.5f, 0f, .95f, .3f, .9f);
                    KeepBox(4.5f, 1.3f);
                    AddNook(2.7f, -.8f);
                    break;
                case 4:
                    Set("StoneCircle", 0f, 0f, 0f, level: true);
                    for (int i = 0; i < 7; i++)
                    {
                        double a = i * 6.283 / 7 + .25;
                        Solids.Add(new SceneSolid { X = (float)Math.Cos(a) * 4.4f, Z = (float)Math.Sin(a) * 4.4f, Round = .7f, High = 2.6f, Piece = -1 });
                    }
                    Keep(0f, 0f, 5.6f);
                    // On the fallen slab in the middle, looking out between two stones.
                    Seats.Add(new SceneSeat { X = .2f, Y = .36f, Z = 0f, Yaw = 0f, Piece = -1 });
                    AddNook(-.9f, -1.1f);
                    break;
                case 6:
                    // A mill by the river: the house, the walls of its race back to the water, its two stones.
                    Plan = "PlanRuinHouse";
                    Set("RuinHouse", 0f, 0f, 0f, level: true);
                    KeepBox(4.6f, 3.8f);
                    for (int i = 0; i < 2; i++)
                    {
                        float x = i == 0 ? 5.6f : 7.6f;
                        Set("RuinWall", x, -3f, 90f, .6f, room: false);
                        Wall(x, -3f, .25f, 2.6f, 1.1f);
                        Keep(x, -3f, 1.6f);
                    }
                    Set("RockSlab", -3.4f, 4.6f, Roll(0f, 360f), .8f);
                    Set("RockSlab", -4.6f, 3.4f, Roll(0f, 360f), .65f);
                    Set("LogLying", 6.6f, 6.4f, Roll(80f, 100f), .7f);
                    Set("Crate", -3.2f, 1.9f, Roll(0f, 360f), .95f);
                    AddNook(-2.6f, 2.6f);
                    break;
                default:
                    Set("Well", 0f, 0f, 0f, level: true);
                    Solids.Add(new SceneSolid { Round = 1f, High = 1f, Piece = -1 });
                    Keep(0f, 0f, 2f);
                    AddNook(1.25f, .5f);
                    break;
            }
            float ring = Math.Min(Edge - 1f, Place.Look == 0 || Place.Look == 6 ? 10.5f : Place.Look == 5 ? 5f : 8f);
            if (Place.Look != 4) ViewSeat();
            // Two of these, never the same twice, on the two sides.
            int first = Below(5), second = (first + 1 + Below(4)) % 5;
            Trace(first, Roll(75f, 115f), ring);
            Trace(second, Roll(235f, 285f), ring);
            Stones(Roll(150f, 210f), ring);
            Flowers(Roll(300f, 325f), ring * .85f);
        }

        /// <summary>A part of the main model that stands in the way.</summary>
        private void Wall(float x, float z, float halfX, float halfZ, float high) =>
            Solids.Add(new SceneSolid { X = x, Z = z, HalfX = halfX, HalfZ = halfZ, High = high, Piece = -1 });

        /// <summary>
        /// Where somebody slept. The cold fire is always in the very middle of the place, so that whoever lights
        /// fires finds it there.
        /// </summary>
        private void Camp()
        {
            int look = Math.Abs(Place.Look) % 3;
            if (look == 0)
            {
                // The model has its cold fire at .7, .9.
                Set("CampOld", -.7f, -.9f, 0f, level: true, room: false);
                Solids.Add(new SceneSolid { X = -1.95f, Z = -1.5f, HalfX = 1.25f, HalfZ = 1f, High = .9f, Piece = -1 });
                Solids.Add(new SceneSolid { X = 1f, Z = -1.8f, HalfX = .42f, HalfZ = .42f, High = 1.2f, Piece = -1 });
                Solids.Add(new SceneSolid { X = 1.65f, Z = -.8f, HalfX = .34f, HalfZ = .34f, High = .55f, Piece = -1 });
                Keep(-.7f, -1.2f, 3.6f);
            }
            else
            {
                Set("Campfire", 0f, 0f, Roll(0f, 360f));
                Keep(0f, 0f, 1.2f);
            }
            // The tent looks at the fire. Its open side is +x of the model.
            float side = Below(2) == 0 ? 1f : -1f;
            if (Find(side * Roll(100f, 130f), look == 0 ? 5.6f : 3.9f, 1.35f, out float x, out float z))
            {
                float yaw = Facing(-x, -z) - 90f;
                int tent = Set("Tent", x, z, yaw, 1.15f);
                Seats.Add(new SceneSeat { X = x, Y = .5f, Z = z, Yaw = yaw + 90f, Bed = true, Piece = tent });
            }
            LogSeat(-side * Roll(62f, 95f), look == 0 ? 5f : 2.3f, true);
            Cache(-side * Roll(130f, 160f), look == 0 ? 6f : 4.2f);
            if (look == 2) Boat(side * Roll(40f, 60f), 6.2f);
            else Woodwork(side * Roll(45f, 65f), look == 0 ? 6.5f : 4.6f);
            Stones(180f + Roll(-15f, 15f), 7.2f);
        }

        private void Quarry()
        {
            if (Place.Look == 0)
            {
                // Clay: low grey banks, and what one carries it in.
                Set("ClayBank", -1.6f, -3.2f, Roll(-20f, 20f), 1.4f);
                Set("ClayBank", 2.2f, -4.1f, Roll(-20f, 20f), 1.2f);
                AddNook(.4f, -2.2f);
                Cache(Roll(80f, 110f), 5f);
                Set("BoulderC", -5.4f, -5f, Roll(20f, 60f), .4f, -.2f);
            }
            else
            {
                // Stone: the cut wall behind, the blocks nobody came back for in front of it.
                Set("CliffBlockB", -2.2f, -Edge + 2.2f, Roll(-6f, 6f), 1f, -.3f);
                Set("CliffBlockA", 6.4f, -Edge + 4f, Roll(-40f, -28f), .8f, -.3f);
                Set("RockPile", 1.2f, -5.4f, Roll(0f, 360f), 1.5f);
                Set("RockPile", -3.6f, -4.7f, Roll(0f, 360f), 1.2f);
                Set("BoulderA", -7.4f, -1.2f, Roll(0f, 360f), .45f, -.2f);
                AddNook(-1.1f, -5.2f);
                Cache(Roll(75f, 100f), 5.5f);
            }
            ViewSeat();
            Woodwork(Roll(250f, 290f), 6f);
        }

        private void Clearing()
        {
            float ring = Math.Min(9f, Edge - 2f);
            switch (Math.Abs(Place.Look) % 4)
            {
                case 0:
                    Set("Birch", 0f, -2.5f, Roll(0f, 360f), .9f, -.1f);
                    AddNook(.7f, -2.9f);
                    Fence(Roll(230f, 260f), ring);
                    break;
                case 1:
                    Set("BoulderB", 0f, -3.4f, Roll(0f, 360f), .7f, -.4f);
                    AddNook(1.6f, -2.6f);
                    Cache(Roll(90f, 130f), ring * .7f);
                    break;
                case 2:
                    // The brook went another way, the bridge stayed.
                    Plan = "PlanBridgeSmall";
                    Set("BridgeSmall", 0f, 0f, 0f, level: true);
                    KeepBox(2.5f, 4.4f);
                    Set("RockSlab", 3f, .4f, Roll(0f, 360f), 1.5f);
                    Set("RockMossyA", -3.2f, -.5f, Roll(0f, 360f), 1.6f);
                    break;
                default:
                    Set("BoulderC", 0f, -4f, Roll(-12f, 12f), .75f, -.3f);
                    AddNook(-1.4f, -2.2f);
                    // Somebody had lunch here.
                    Set("Basket", 1.5f, -1.9f, Roll(0f, 360f), room: false);
                    Set("Mug", 1.9f, -1.6f, Roll(0f, 360f), room: false);
                    Boat(Roll(240f, 280f), ring);
                    break;
            }
            Signpost();
            ViewSeat();
            Flowers(Roll(100f, 140f), ring * .6f);
            Flowers(Roll(200f, 240f), ring * .75f);
        }

        // ---- traces ----

        private void Trace(int which, float angle, float far)
        {
            switch (which)
            {
                case 0: Cache(angle, far); break;
                case 1: Fence(angle, far); break;
                case 2: ColdFire(angle, far); break;
                case 3: Woodwork(angle, far); break;
                default: Grown(angle, far); break;
            }
        }

        /// <summary>A log on the front side from which one looks out over the land.</summary>
        private void ViewSeat()
        {
            float side = Below(2) == 0 ? 1f : -1f, far = Math.Min(Edge - .7f, 11f);
            if (!Find(side * Roll(28f, 40f), far, 1.3f, out float x, out float z) && !Find(side * -50f, far * .8f, 1.3f, out x, out z)) return;
            // Half towards the way it stands off, half straight ahead: that is where the land falls.
            Sit(x, z, Facing(x, z) * .5f, Below(3) == 0);
        }

        private void LogSeat(float angle, float far, bool inward)
        {
            if (Find(angle, far, 1.3f, out float x, out float z)) Sit(x, z, inward ? Facing(-x, -z) : Facing(x, z), Below(2) == 0);
        }

        private void Sit(float x, float z, float yaw, bool mug)
        {
            // The log lies across the view.
            int log = Set("LogLying", x, z, yaw, 1.1f);
            Seats.Add(new SceneSeat { X = x, Y = .38f, Z = z, Yaw = yaw, Piece = log });
            double turn = yaw * Math.PI / 180.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            if (mug) Set("Mug", x + .8f * cos, z - .8f * sin, Roll(0f, 360f), y: .4f, room: false);
            // Behind it, where one would only look after sitting there for a while.
            AddNook(x - .7f * cos - .55f * sin, z + .7f * sin - .55f * cos);
        }

        /// <summary>Crates somebody meant to come back for.</summary>
        private void Cache(float angle, float far)
        {
            if (!Find(angle, far, 1f, out float x, out float z)) return;
            float yaw = Roll(0f, 360f);
            Set("Crate", x, z, yaw, 1.05f);
            double turn = (yaw + Roll(-14f, 14f)) * Math.PI / 180.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            Set("Crate", x + .78f * cos, z - .78f * sin, yaw + Roll(-25f, 25f), .9f);
            bool stacked = Below(2) == 0;
            if (stacked) Set("Crate", x + .05f, z, yaw + Roll(12f, 40f), .7f, .63f, room: false);
            else Set(One("Basket", "Basket", "Mug"), x, z, Roll(0f, 360f), 1f, .64f, room: false);
            AddNook(x + .78f * cos, z - .78f * sin, .56f);
            Soft("FernB", x - .8f * cos, z + .8f * sin, Roll(.8f, 1.1f));
        }

        /// <summary>A rail fence that gave up: a few poles in a broken line.</summary>
        private void Fence(float angle, float far)
        {
            if (!Find(angle, far, 1.6f, out float x, out float z)) return;
            float yaw = Facing(x, z);
            double turn = yaw * Math.PI / 180.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            for (int i = -1; i <= 1; i++)
            {
                if (Pieces.Count >= Most) return;
                float along = i * 1.9f, off = Roll(-.25f, .25f);
                if (Free(x + along * cos + off * sin, z - along * sin + off * cos, i == 0 ? .1f : -.6f) || i == 0)
                    Set("LogLying", x + along * cos + off * sin, z - along * sin + off * cos, yaw + Roll(-16f, 16f), Roll(.62f, .78f));
            }
            Soft("GrassTallB", x + .4f * sin, z + .4f * cos, 1.1f);
            AddNook(x - .7f * sin, z - .7f * cos);
        }

        private void ColdFire(float angle, float far)
        {
            if (!Find(angle, far, 1.7f, out float x, out float z)) return;
            Set("Campfire", x, z, Roll(0f, 360f), .9f);
            Set("CabinStool", x + 1.15f, z + .3f, Roll(0f, 360f));
            Soft("BranchesFallen", x - 1.1f, z - .7f, .7f);
            AddNook(x + .5f, z - 1.05f);
        }

        /// <summary>A rowboat pulled up, far from any oar that would fit; one oar at most.</summary>
        private void Boat(float angle, float far)
        {
            if (!Find(angle, far, 1.6f, out float x, out float z)) return;
            float yaw = Facing(x, z) + 90f + Roll(-30f, 30f);
            Set("Rowboat", x, z, yaw);
            double turn = yaw * Math.PI / 180.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            if (Below(3) > 0) Set("Oar", x + 1.15f * cos, z - 1.15f * sin, yaw + Roll(-12f, 12f), y: .02f, room: false);
            AddNook(x - 1.15f * cos, z + 1.15f * sin);
        }

        private void Woodwork(float angle, float far)
        {
            if (!Find(angle, far, 1.3f, out float x, out float z)) return;
            Set("Stump", x, z, Roll(0f, 360f), .62f);
            Soft("BranchesFallen", x + 1.1f, z + .5f, .8f);
            Soft("FernA", x - .7f, z + .6f, 1f);
            AddNook(x + .3f, z - .75f);
        }

        /// <summary>The forest takes it back.</summary>
        private void Grown(float angle, float far)
        {
            if (!Find(angle, far, 1.1f, out float x, out float z)) return;
            Set("Birch", x, z, Roll(0f, 360f), Roll(.5f, .8f), -.1f);
            Soft("FernA", x + .8f, z + .3f, 1.2f);
            Soft("FernB", x - .6f, z - .6f, 1.1f);
            Soft("BushLeafy", x - .9f, z + .6f, 1.2f);
            AddNook(x + .4f, z - .6f);
        }

        private void Stones(float angle, float far)
        {
            float scale = Roll(.28f, .42f);
            string model = One("BoulderA", "BoulderB", "BoulderC");
            Body(model, out float round, out float halfX, out _, out _);
            if (!Find(angle, far, Math.Max(round, halfX) * scale, out float x, out float z)) return;
            Set(model, x, z, Roll(0f, 360f), scale, -.15f);
            if (Find(angle + 24f, far - .6f, .45f, out float x2, out float z2) && Pieces.Count < Most) Set(One("RockPile", "RockMossyA", "RockSlab"), x2, z2, Roll(0f, 360f), Roll(.7f, 1f));
        }

        private void Flowers(float angle, float far)
        {
            string kind = One("FlowerBlue", "FlowerWhite", "FlowerTall", "HerbYarrow");
            if (!Find(angle, far, .8f, out float x, out float z)) return;
            for (int i = 0; i < 3; i++) Soft(i == 2 ? "GrassTallA" : kind, x + Roll(-.7f, .7f), z + Roll(-.7f, .7f), Roll(.9f, 1.2f));
        }

        private void Signpost()
        {
            float side = Below(2) == 0 ? 1f : -1f;
            float far = Math.Min(Edge - .5f, 8f);
            if (Find(side * (float)(Math.Asin(Math.Min(1f, (Way + .7f) / far)) * 180.0 / Math.PI), far, .3f, out float x, out float z))
                Set("Signpost", x, z, Roll(-30f, 30f));
        }
    }
}
