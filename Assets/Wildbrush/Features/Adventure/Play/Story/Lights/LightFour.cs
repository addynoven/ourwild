using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Sound;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The sunken village: roofs and a bell tower that stand out of the water only while it is low, in the early
    /// morning, on a coast at dusk too. The lamp hangs under the bell, lit from a boat. One may ring the bell
    /// (a friend can, while the other lights). A land with no water has the village ashore. Flags of its own: rung.
    /// </summary>
    internal sealed class LightFour : WayChapter
    {
        private const float Sunk = 6f, Rising = 1.2f, Alongside = 4.5f;

        private Vector3 lamp;
        private bool afloat, told;
        private float depth = Sunk;
        private GameObject village;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Color> colours = new List<Color>();
        private readonly List<int> indices = new List<int>();
        private AudioClip bell;

        public LightFour() : base(4) { }

        public override Vector3 Lamp => lamp;

        protected override bool Find(out Vector3 goal)
        {
            WorldData world = Play.World;
            // Away from the Ferry Light's post.
            afloat = LightWater.Spot(world, Cabin, out Vector3 post) && LightWater.Spot(world, Cabin, out lamp, post, 40f);
            if (afloat) lamp.y = WorldData.WaterLevel + 2f;
            else
            {
                MapPlace place;
                if (!Spots.First(world, PlaceType.Lake, out place) && !Spots.First(world, PlaceType.Clearing, out place)
                    && !Spots.First(world, PlaceType.Camp, out place))
                {
                    goal = default;
                    return false;
                }
                lamp = new Vector3(place.X, world.Height(place.X, place.Z) + 2f, place.Z);
            }
            goal = lamp;
            return true;
        }

        private bool Low
        {
            get
            {
                if (!afloat || Radio.Storm) return true;
                float hour = Play.Hour;
                if (hour >= 5f && hour < 10f) return true;
                LandKind land = BigMaker.LandOf(Play.World.Seed);
                return (land == LandKind.Coast || land == LandKind.Islands) && hour >= 17f && hour < 19.5f;
            }
        }

        private bool Up => depth < .3f;

        protected override List<Mark> Marks() => new List<Mark>();
        protected override float Arrive => 35f;
        protected override string Call => "I have been putting this one off.";

        protected override string[] Intro() => new[]
        {
            "There was a village where the water is now. Its bell still hangs.",
            "The fourth lamp is in the bell tower. They lit it for boats, and then for the village.",
            afloat ? "It only stands clear while the water is low. Early morning, before ten." : "The water left it long ago. Walk there."
        };

        protected override string LastLeg(string heading) => "Go " + heading + ". Look for roofs where there should be none.";

        protected override string[] Arrived() => new[]
        {
            Low ? "There. Do you see the roofs? Row in gently." : "It is under you. Come back early, when the water is low.",
            "Nobody was hurt. They moved up the hill and took the chairs. The bell was too heavy."
        };

        protected override string[] Lit() => new[]
        {
            "I can see it wobbling in the water from here. Two of it. Lovely.",
            "Four. That is all I can ask you to fetch. The fifth is yours.", "Sleep. There is weather coming."
        };

        protected override float Lift(Vector3 feet) => -.2f * Near(feet, lamp, 220f);

        private void Show()
        {
            float want = Low ? 0f : Sunk;
            if (village == null)
            {
                village = new GameObject("Sunken village");
                village.transform.SetParent(Play.Root, false);
                Build(village.transform);
                depth = want;
            }
            depth = Mathf.MoveTowards(depth, want, Time.deltaTime * Rising);
            village.transform.position = new Vector3(lamp.x, lamp.y - 2f - depth, lamp.z);
        }

        protected override void Work(float step, Vector3 feet)
        {
            Show();
            if (!told && !Up && Flat(feet, lamp) < 12f)
            {
                told = true;
                Radio.Say("Not now. The bell is under water. Early morning.");
            }
        }

        protected override bool Deeds(out Offer offer)
        {
            offer = default;
            if (!Up || Flat(Play.Walker.Position, lamp) >= Alongside + 1f) return false;
            if (!Has("rung")) Better(ref offer, lamp + Vector3.up * .9f, "ring the bell", Ring, Alongside, true);
            Better(ref offer, lamp, "light the lamp", () => Set("lit"), Alongside, true);
            return offer.Do != null;
        }

        private void Ring()
        {
            Set("rung");
            if (bell == null) bell = Synth.Bell(2);
            Radio.Sound(bell, .35f);
            Radio.Say("Oh. I heard that. I had forgotten how it sounds.");
        }

        protected override void Burn()
        {
            Show();
            if (Up) Play.Lamps.Shine(lamp, Warm, 16f, 1.6f, true);
        }

        public override void End()
        {
            base.End();
            foreach (Mesh mesh in meshes) Object.Destroy(mesh);
            meshes.Clear();
            if (village != null) Object.Destroy(village);
            village = null;
            if (bell != null) Object.Destroy(bell);
        }

        // ---- the village: boxes and roofs, the water's height at its origin ----

        private void Build(Transform parent)
        {
            Color stone = new Color(.42f, .44f, .46f), slate = new Color(.24f, .28f, .34f), moss = new Color(.28f, .36f, .26f),
                bronze = new Color(.45f, .34f, .18f);
            // The tower: four legs, a floor under the water, a cap, and the bell.
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Box(new Vector3(x * .8f, .2f, z * .8f), new Vector3(.3f, 7f, .3f), stone);
            Box(new Vector3(0f, -1.8f, 0f), new Vector3(1.9f, 3f, 1.9f), stone);
            Roof(new Vector3(0f, 3.7f, 0f), 2.3f, 1.4f, 2.3f, slate);
            Box(new Vector3(0f, 2.95f, 0f), new Vector3(.5f, .55f, .5f), bronze);
            Box(new Vector3(0f, 2.7f, 0f), new Vector3(.66f, .1f, .66f), bronze);
            House(new Vector3(5f, .2f, 2f), new Vector3(2.6f, 1.6f, 3.4f), moss, stone);
            House(new Vector3(-5.5f, -.1f, -1f), new Vector3(3f, 1.8f, 2.6f), slate, stone);
            House(new Vector3(-1f, -.3f, 6.5f), new Vector3(2.4f, 1.5f, 2.4f), slate, stone);
            var mesh = new Mesh { name = "SunkenVillage" };
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            points.Clear();
            colours.Clear();
            indices.Clear();
            meshes.Add(mesh);
            Kit.Show(parent, "Village", mesh, Models.Material("Solid"));
        }

        /// <summary>A roof whose eaves lie at <paramref name="eaves"/>, on walls that go far down.</summary>
        private void House(Vector3 eaves, Vector3 size, Color roof, Color wall)
        {
            Box(eaves + Vector3.down * 2f, new Vector3(size.x * .85f, 4f, size.z * .85f), wall);
            Roof(eaves, size.x, size.y, size.z, roof);
        }

        private void Face(Color colour, params Vector3[] corners)
        {
            int n = points.Count;
            Color linear = colour.linear;
            linear.a = 0f;
            foreach (Vector3 one in corners)
            {
                points.Add(one);
                colours.Add(linear);
            }
            for (int i = 2; i < corners.Length; i++) indices.AddRange(new[] { n, n + i - 1, n + i });
        }

        private void Box(Vector3 middle, Vector3 size, Color colour)
        {
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = middle + Vector3.Scale(size / 2f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Face(colour, p[0], p[2], p[3], p[1]);
            Face(colour, p[5], p[7], p[6], p[4]);
            Face(colour, p[4], p[6], p[2], p[0]);
            Face(colour, p[1], p[3], p[7], p[5]);
            Face(colour, p[2], p[6], p[7], p[3]);
            Face(colour, p[4], p[0], p[1], p[5]);
        }

        /// <summary>A ridge along z over a flat base.</summary>
        private void Roof(Vector3 base_, float wide, float high, float long_, Color colour)
        {
            Vector3 a = base_ + new Vector3(-wide / 2f, 0f, -long_ / 2f), b = base_ + new Vector3(wide / 2f, 0f, -long_ / 2f),
                c = base_ + new Vector3(wide / 2f, 0f, long_ / 2f), d = base_ + new Vector3(-wide / 2f, 0f, long_ / 2f),
                e = base_ + new Vector3(0f, high, -long_ / 2f), f = base_ + new Vector3(0f, high, long_ / 2f);
            Face(colour, a, d, f, e);
            Face(colour * 1.15f, b, e, f, c);
            Face(colour * .8f, a, e, b);
            Face(colour * .8f, c, f, d);
        }
    }
}
