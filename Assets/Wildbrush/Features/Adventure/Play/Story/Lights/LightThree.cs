using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The cave light: the rope of <see cref="DeedsPart"/> tied or held at the mouth, two tin mirrors to wipe (one each, with a friend) and a wick lit
    /// from one's own lantern, deep in the dark. A land without a cave has the light in a ruin. Flags of its own:
    /// rope, mirror0, mirror1.
    /// </summary>
    internal sealed class LightThree : WayChapter
    {
        private readonly Vector3[] mirrors = new Vector3[2];
        private readonly GameObject[] shown = new GameObject[2];
        private Vector3 post, lamp;
        private bool cave, told, lantern;
        private GameObject light;
        private Transform line;

        public LightThree() : base(3) { }

        public override Vector3 Lamp => lamp;
        internal override Vector3 Next => !Has("rope") ? post + Vector3.up * .3f : !Has("mirror0") ? mirrors[0] : !Has("mirror1") ? mirrors[1] : lamp;

        protected override bool Find(out Vector3 goal)
        {
            WorldData world = Play.World;
            cave = InCave(world);
            if (!cave && !InRuin(world))
            {
                goal = default;
                return false;
            }
            goal = post;
            return true;
        }

        /// <summary>A cave further off than this from the cabin is no walk for an evening.</summary>
        private const float Reach = 900f;

        /// <summary>The nearest cave within reach: the lamp where one can sit, the mirrors where finds lie.</summary>
        private bool InCave(WorldData world)
        {
            if (!Spots.Nearest(world, PlaceType.Cave, Cabin.x, Cabin.z, out MapPlace best, out float far) || far > Reach) return false;
            string[] looks = { "CaveSmall", "CaveWater", "CaveDeep" };
            CavePlan plan = CavePlan.Of(Plan.Load("Plan" + looks[Mathf.Clamp(best.Look, 0, looks.Length - 1)]));
            if (plan == null) return false;
            float sin = Mathf.Sin(best.Yaw * Mathf.Deg2Rad), cos = Mathf.Cos(best.Yaw * Mathf.Deg2Rad), y = 0f;
            for (int i = -1; i <= 1; i++) y += world.Height(best.X + i * cos, best.Z - i * sin) / 3f;
            Vector3 Out(Vector3 p) => new Vector3(best.X + p.x * cos + p.z * sin, y + p.y, best.Z + p.z * cos - p.x * sin);
            int finds = 0;
            bool rest = false;
            foreach (PlanPlace spot in plan.Spots)
                if (spot.Kind == "rest")
                {
                    lamp = Out(spot.At) + Vector3.up * .7f;
                    rest = true;
                }
                else if (spot.Kind == "find" && finds < 2)
                    mirrors[finds++] = Out(spot.At) + Vector3.up * .5f;
            post = Out(new Vector3(0f, 0f, plan.HoleZ1 + 1.5f));
            post.y = world.Height(post.x, post.z);
            return rest && finds == 2;
        }

        private bool InRuin(WorldData world)
        {
            foreach (PlaceType type in new[] { PlaceType.Ruin, PlaceType.Camp, PlaceType.Clearing })
            {
                if (!Spots.Nearest(world, type, Cabin.x, Cabin.z, out MapPlace place, out _)) continue;
                Vector3 On(float x, float z, float high) => new Vector3(place.X + x, world.Height(place.X + x, place.Z + z) + high, place.Z + z);
                lamp = On(0f, 0f, .9f);
                mirrors[0] = On(-2.5f, 0f, .7f);
                mirrors[1] = On(2.5f, 0f, .7f);
                post = On(0f, 4f, 0f);
                return true;
            }
            return false;
        }

        protected override float Arrive => 14f;
        protected override string Call => "Hello again. Are your boots dry?";

        protected override string[] Intro() => new[]
        {
            cave ? "The third light is in a cave. Deep in. Somebody thought that was sensible."
                : "The third light is in an old ruin. No cave here, so they made do.",
            "Take your lantern. There is a rope by the way in."
        };

        protected override string LastLeg(string heading) => "Then " + heading + ". Look for " + (cave ? "the cave mouth." : "old walls.");

        protected override string[] Arrived() => new[]
        {
            cave ? "That is the mouth. Tie the rope here, so you find your way up." : "That is the place. Tie the rope to the old post.",
            "Or let a friend hold it.",
            "Then the lamp. Two tin mirrors beside it, both filthy. Company helps, if you have some."
        };

        protected override string[] Lit() => new[]
        {
            "I did not think it would still take. Look at it, down there, being pleased with itself.",
            "Three. I can hear birds on this side. Two to go. Go up and get warm."
        };

        protected override float Lift(Vector3 feet) => -.2f * Near(feet, post, 200f);

        private void Show()
        {
            if (light == null) light = Lay("Lantern", lamp - Vector3.up * .3f, 1.5f);
        }

        protected override void Work(float step, Vector3 feet)
        {
            Show();
            lantern = (Play.Get<IHands>()?.Held ?? Play.Me.Held) == Tools.Lantern;
            if (!Has("rope"))
            {
                Play.Lamps.Shine(post + Vector3.up * .6f, Warm, 2.5f, .8f);
                // A friend who holds it at the top does as well as the post.
                if (Play.Get<DeedsPart>()?.RopeHeld(lamp) ?? false) Set("rope");
            }
            Guideline();
            for (int i = 0; i < mirrors.Length; i++)
            {
                if (shown[i] == null) shown[i] = Lay("ItemGlass", mirrors[i], 1.6f);
                // Clean, it catches what little light there is.
                if (Has("mirror" + i)) Play.Lamps.Shine(mirrors[i], Warm, 2f, .7f);
            }
            if (!told && !Has("rope") && (feet - lamp).sqrMagnitude < 16f)
            {
                told = true;
                Radio.Say("The rope first. Up at the top.");
            }
        }

        protected override bool Deeds(out Offer offer)
        {
            offer = default;
            if (!Has("rope"))
            {
                DeedsPart deeds = Play.Get<DeedsPart>();
                if (deeds != null && deeds.Friends) Better(ref offer, post + Vector3.up * .6f, "hold the rope", () => deeds.HoldRope(lamp));
                Better(ref offer, post + Vector3.up * .3f, "tie the rope", () => Set("rope"));
                return offer.Do != null;
            }
            for (int i = 0; i < mirrors.Length; i++)
            {
                string flag = "mirror" + i;
                if (!Has(flag)) Better(ref offer, mirrors[i], "wipe the mirror", () => Set(flag));
            }
            if (Has("mirror0") && Has("mirror1"))
                Better(ref offer, lamp, lantern ? "light it from your lantern" : "light the lamp", () =>
                {
                    if (lantern) Set("lit");
                    else Radio.Say("Not with empty hands. Hold up your lantern.");
                });
            return offer.Do != null;
        }

        /// <summary>The tied rope, from the post down to the lamp.</summary>
        private void Guideline()
        {
            if (line == null) line = Play.Get<DeedsPart>()?.RopeShape("GuideRope");
            if (line != null) DeedsPart.Stretch(line, Has("rope"), post + Vector3.up * .8f, lamp - Vector3.up * .5f);
        }

        protected override void Stands()
        {
            Show();
            Guideline();
        }

        protected override void Burn()
        {
            Show();
            Guideline();
            Play.Lamps.Shine(lamp, Warm, 12f, 1.5f, true);
        }

        public override void End()
        {
            base.End();
            light = shown[0] = shown[1] = null;
            line = null;
        }
    }
}
