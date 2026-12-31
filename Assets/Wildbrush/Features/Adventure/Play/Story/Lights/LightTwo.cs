using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The Ferry Light: a lamp on a post out in the water off the old landing. Its chain is wound down on the
    /// shore, then the boat is held alongside till the lantern catches. One friend can stand at the chain while
    /// the other is out already. A land with no water to row on has the lamp ashore. Flags of its own: chain.
    /// </summary>
    internal sealed class LightTwo : WayChapter
    {
        private const float Cell = 4f, Catching = 4f, Alongside = 4.5f;
        private const int Half = 64, Wide = Half * 2 + 1, Furthest = 50;

        private Vector3 lamp, landing;
        private bool afloat, told, held;
        private float caught;
        private GameObject post;

        public LightTwo() : base(2) { }

        protected override bool Find(out Vector3 goal)
        {
            WorldData world = Play.World;
            afloat = OnWater(world, out lamp);
            if (afloat) landing = Shore(world, lamp);
            else
            {
                MapPlace place;
                if (!Spots.First(world, PlaceType.Pier, out place) && !Spots.First(world, PlaceType.Lake, out place)
                    && !Spots.First(world, PlaceType.Clearing, out place))
                {
                    goal = default;
                    return false;
                }
                landing = new Vector3(place.X, world.Height(place.X, place.Z), place.Z);
                lamp = landing + new Vector3(2f, 1.4f, 0f);
            }
            goal = lamp;
            return true;
        }

        /// <summary>
        /// The furthest a boat gets from the water by the cabin, some 200 m at most: by the land alone, so that
        /// all friends find the same spot wherever the boats lie.
        /// </summary>
        private bool OnWater(WorldData world, out Vector3 at)
        {
            at = default;
            var steps = new int[Wide * Wide];
            var next = new Queue<int>();
            float X(int i) => Cabin.x + (i % Wide - Half) * Cell;
            float Z(int i) => Cabin.z + (i / Wide - Half) * Cell;
            bool Wet(int i) => Ashore(world, X(i), Z(i)) && world.Height(X(i), Z(i)) < WorldData.WaterLevel - .5f;
            // Ring by ring out from the cabin till there is a water worth rowing on; a puddle is passed over.
            for (int ring = 1; ring < 30; ring++)
            for (int b = -ring; b <= ring; b++)
            for (int a = -ring; a <= ring; a++)
            {
                if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) != ring) continue;
                int first = (Half + b) * Wide + Half + a;
                if (steps[first] != 0 || !Wet(first)) continue;
                steps[first] = 1;
                next.Enqueue(first);
                int size = 0, best = -1, far = 0;
                while (next.Count > 0)
                {
                    int i = next.Dequeue(), x = i % Wide, z = i / Wide;
                    size++;
                    if (x < 2 || z < 2 || x >= Wide - 2 || z >= Wide - 2) continue;
                    bool open = steps[i] <= Furthest;
                    for (int v = -2; open && v <= 2; v++)
                    for (int u = -2; open && u <= 2; u++)
                        open = Wet(i + v * Wide + u);
                    if (open && steps[i] > far)
                    {
                        far = steps[i];
                        best = i;
                    }
                    foreach (int step in new[] { 1, -1, Wide, -Wide })
                    {
                        int to = i + step;
                        if (steps[to] != 0 || !Wet(to)) continue;
                        steps[to] = steps[i] + 1;
                        next.Enqueue(to);
                    }
                }
                if (size < 80 || best < 0) continue;
                at = new Vector3(X(best), WorldData.WaterLevel + 1.2f, Z(best));
                return true;
            }
            return false;
        }

        /// <summary>Inside the world one can walk and row in.</summary>
        private static bool Ashore(WorldData world, float x, float z) => x * x + z * z < world.WalkRadius * world.WalkRadius;

        private static Vector3 Shore(WorldData world, Vector3 from)
        {
            for (float far = 6f; far < 200f; far += 2f)
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16f, x = from.x + Mathf.Sin(a) * far, z = from.z + Mathf.Cos(a) * far;
                float high = world.Height(x, z);
                if (Ashore(world, x, z) && high > WorldData.WaterLevel + .2f) return new Vector3(x, high, z);
            }
            return from;
        }

        protected override List<Mark> Marks() => new List<Mark>();
        protected override float Arrive => 30f;
        // The landing may lie further from the post than that: there is where one begins.
        protected override bool Found(Vector3 feet) => base.Found(feet) || Flat(feet, landing) < 16f;
        protected override string Call => "Are you there? It is about the ferry.";

        protected override string[] Intro() => new[]
        {
            "The Ferry Light. One lamp, at the old landing.",
            "Old Bram kept it. Forty years he rowed people over, and lit it for the last one home.",
            "Then for nobody at all. He said nobody might be late.",
            afloat ? "It stands out in the water. You will want the boat." : "The water has gone from it. You can walk."
        };

        protected override string LastLeg(string heading) => "Go " + heading + (afloat ? ", by water. Look for a post with no light." : ". Look for a post with no light.");

        protected override string[] Arrived() => afloat
            ? new[] { "That is Bram's post. The lamp is wound up high.", "Wind the chain down at the landing. Then bring the boat alongside.", "A second pair of hands could do one each." }
            : new[] { "That is Bram's post.", "Wind the chain down, then light it." };

        protected override string[] Lit() => new[]
        {
            "Bram would grumble that it took so long. Then he would sit down and look at it.",
            "The water is clearing. I can nearly make out your shore.", "Two. The next one is underground. Sleep first."
        };

        protected override float Lift(Vector3 feet) => -.2f * Near(feet, lamp, 220f);

        private void Show()
        {
            if (post != null) return;
            post = Lay("ItemWood", new Vector3(lamp.x, lamp.y - .9f, lamp.z), 1f);
            if (post != null)
            {
                post.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                post.transform.localScale = new Vector3(4f, 1.2f, 1.2f);
            }
            Lay("Lantern", lamp, 1.6f);
            if (afloat) Lay("Crate", landing, .5f);
        }

        protected override void Work(float step, Vector3 feet)
        {
            Show();
            if (!Has("chain")) Play.Lamps.Shine(landing + Vector3.up * .8f, Warm, 3f, .8f);
            if (!afloat) return;
            bool near = Flat(feet, lamp) < Alongside;
            if (near && !Has("chain") && !told)
            {
                told = true;
                Radio.Say("Too high to reach. The chain is on the landing.");
            }
            if (!near || !Has("chain"))
            {
                caught = 0f;
                held = false;
                return;
            }
            if (!held)
            {
                held = true;
                Radio.Say("Hold her there. Let your lantern catch the wick.");
            }
            Play.Lamps.Shine(lamp, Warm, 6f, caught / Catching, true);
            if ((caught += step) >= Catching) Set("lit");
        }

        protected override bool Deeds(out Offer offer)
        {
            offer = default;
            if (!Has("chain"))
                Better(ref offer, landing + Vector3.up * .8f, "wind down the lamp chain", () =>
                {
                    Set("chain");
                    Radio.Say("Listen to that. It has not moved in a year.");
                });
            else if (!afloat)
                Better(ref offer, lamp, "light the lamp", () => Set("lit"), 3f);
            return offer.Do != null;
        }

        protected override void Burn()
        {
            Show();
            Play.Lamps.Shine(lamp, Warm, 16f, 1.6f, true);
        }

        public override void End()
        {
            base.End();
            post = null;
        }
    }
}
