using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The Ferry Light: a lamp on a post out in the water off the old landing. Its chain is wound down on the
    /// shore, then the lamp is lit by hand from the boat alongside. One friend can stand at the chain while
    /// the other is out already. A land with no water to row on has the lamp ashore. Flags of its own: chain.
    /// </summary>
    internal sealed class LightTwo : WayChapter
    {
        private const float Alongside = 4.5f;

        private Vector3 lamp, landing;
        private bool afloat, told;
        private GameObject post;

        public LightTwo() : base(2) { }

        public override Vector3 Lamp => lamp;
        internal override Vector3 Next => Has("chain") ? lamp : landing + Vector3.up * .8f;

        protected override bool Find(out Vector3 goal)
        {
            WorldData world = Play.World;
            afloat = LightWater.Spot(world, Cabin, out lamp);
            if (afloat) landing = LightWater.Shore(world, lamp);
            else
            {
                MapPlace place;
                if (!LightWater.Dry(world, out place, PlaceType.Pier, PlaceType.Clearing, PlaceType.Camp))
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
            ? new[] { "That is Bram's post. The lamp is wound up high.", "Wind the chain down at the landing. Then bring the boat alongside and light it.", "A second pair of hands could do one each." }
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
            // By hand: from the boat alongside, or on foot where the water is ice or gone.
            else if (Flat(Play.Walker.Position, lamp) < Alongside)
                Better(ref offer, lamp, "light the lamp", () => Set("lit"), Alongside, true);
            return offer.Do != null;
        }

        protected override void Stands() => Show();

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
