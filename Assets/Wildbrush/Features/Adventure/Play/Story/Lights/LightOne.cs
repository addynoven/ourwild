using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The first light, the lighthouse: the oil, the lens and the match. Flags of its own: oil, lens.</summary>
    internal sealed class LightOne : WayChapter
    {
        private const string Oil = "lamp_oil";
        /// <summary>Three minutes of play before she is heard.</summary>
        private const float Rings = 180f;

        private Vector3 can, lamp;
        private bool tower, water, carrying, asked;
        private Thing house;
        private GameObject jug;

        public LightOne() : base(1) { }

        public override Vector3 Lamp => lamp;
        internal override Vector3 Next => Has("oil") || carrying ? lamp : can;

        /// <summary>What the light is called when she speaks of it: not every plan has a tower.</summary>
        private string Name => tower ? "lighthouse" : "old lamp";

        // Once per adventure: a new one hears her the first evening, an old one from the next morning.
        protected override int First => Play.State.Day == 1 && Play.State.Played < Rings ? 1 : Play.State.Day + 1;
        protected override bool Due => Play.State.Played >= Rings;

        protected override bool Find(out Vector3 goal)
        {
            WorldData world = Play.World;
            bool found = FindLight(world, out goal);
            if (found) water = LightWay.Water((x, z) => world.Height(x, z) < WorldData.WaterLevel, Cabin.x, Cabin.z, goal.x, goal.z);
            // Left while carrying the can: it is still in the hand.
            carrying = Play.Me.Held == Oil && !Has("oil");
            return found;
        }

        private bool FindLight(WorldData world, out Vector3 light)
        {
            if (Spots.First(world, PlaceType.Lighthouse, out MapPlace place))
                foreach (Thing thing in world.Things)
                    if (thing.Kind == ThingKind.Lighthouse && Math.Abs(thing.X - place.X) + Math.Abs(thing.Z - place.Z) < 12f)
                    {
                        tower = true;
                        house = thing;
                        float low = LighthousePlan.Base(world, thing);
                        light = new Vector3(thing.X, low, thing.Z);
                        can = Inside(340f, 1.4f, low + LighthousePlan.Ground + .05f);
                        lamp = new Vector3(thing.X, low + LighthousePlan.LampY, thing.Z);
                        return true;
                    }
            // No tower on this plan: an old lamp at the furthest of the high and the old places.
            light = default;
            float best = 0f;
            foreach (MapPlace one in world.Spots)
            {
                if (one.Type != PlaceType.Lighthouse && one.Type != PlaceType.RadioTower && one.Type != PlaceType.Ruin) continue;
                float far = (one.X - Cabin.x) * (one.X - Cabin.x) + (one.Z - Cabin.z) * (one.Z - Cabin.z);
                if (far <= best) continue;
                best = far;
                light = new Vector3(one.X, world.Height(one.X, one.Z), one.Z);
            }
            can = light + new Vector3(3f, 0f, 0f);
            can.y = world.Height(can.x, can.z);
            lamp = light + Vector3.up * 1.4f;
            return best > 0f;
        }

        private Vector3 Inside(float angle, float out_, float high)
        {
            (float x, float z) = LighthousePlan.At(angle, out_);
            (float wx, float wz) = LighthousePlan.ToWorld(house, x, z);
            return new Vector3(wx, high, wz);
        }

        protected override string Call => "Is somebody in my cabin?";

        protected override string[] Intro()
        {
            var said = new List<string>
            {
                "Oh, good. You can hear me. I am Ida. You may have read my letters.",
                "The fog has come in because five lights went out. Mine is on the wrong side of it.",
                "Take the small radio. Can you light the " + Name + " for me? No hurry. Some hurry."
            };
            if (water)
                said.Add(BoatNear() ? "There is water between. There is a boat near the cabin. It floats, mostly."
                    : "There is water between. Go round it, or find a boat.");
            return said.ToArray();
        }

        private bool BoatNear()
        {
            foreach (Thing thing in Play.World.Things)
                if (thing.Kind == ThingKind.Boat && new Vector2(thing.X - Cabin.x, thing.Z - Cabin.z).magnitude < 90f)
                    return true;
            return false;
        }

        protected override string LastLeg(string heading) => "Now " + heading + ". Look for the " + Name + ". It is not shy.";

        protected override string[] Arrived() => new[]
        {
            "You found it. Well done.", "Three small things. Oil from downstairs, up to the lamp.", "Then wipe the lens. Then light it. I will wait."
        };

        protected override string[] Lit() => new[]
        {
            "There it goes. I can see it from here.", "The fog will not come back as thick. Not in your valley.",
            "I went to look at new lamps and found five old ones gone dark.", "That was one. The next is the Ferry Light. Not today.",
            "Go and put the kettle on. Ida, out."
        };

        protected override float Lift(Vector3 feet) => -.25f;

        // Her lamp stays dark till it is lit, whatever the hour.
        protected override void Dark()
        {
            if (tower) LighthouseLife.Of(Play.World, house).Set = false;
        }

        // Also when a friend struck the match.
        protected override void Caught()
        {
            if (tower) LighthouseLife.Of(Play.World, house).Set = true;
        }

        protected override void Burn()
        {
            Take(ref jug);
            // No tower, so no beam: the old lamp glows by itself.
            if (!tower) Play.Lamps.Shine(lamp, Warm, 12f, 1.5f);
        }

        /// <summary>On the floor the lamp stands on.</summary>
        private bool AtLamp(Vector3 feet) => Mathf.Abs(feet.y + 1.4f - lamp.y) < 1.5f;

        protected override void Work(float step, Vector3 feet)
        {
            // A friend poured first: what one carries is put away.
            if (carrying && Has("oil"))
            {
                carrying = false;
                InHand(Oil, false);
            }
            bool wanted = !Has("oil") && !carrying;
            if (wanted && jug == null) jug = Lay("ItemLampOil", can, 1.3f);
            if (!wanted) Take(ref jug);
            if (wanted) Play.Lamps.Shine(can + Vector3.up * .4f, Warm, 2f, 1f);
            // Once, at a dry lamp.
            if (!asked && wanted && Flat(feet, lamp) < 2.4f && AtLamp(feet))
            {
                asked = true;
                Radio.Say("The lamp is dry. There is a can of oil " + (tower ? "downstairs." : "close by."));
            }
        }

        protected override bool Deeds(out Offer offer)
        {
            offer = default;
            if (!Has("oil") && !carrying)
                Better(ref offer, can, "take the oil", () =>
                {
                    carrying = true;
                    InHand(Oil, true);
                }, 2.2f);
            // Not through the floor from the room below.
            if (!AtLamp(Play.Walker.Position)) return offer.Do != null;
            if (!Has("oil") && carrying)
                Better(ref offer, lamp, "pour in the oil", () =>
                {
                    carrying = false;
                    InHand(Oil, false);
                    Set("oil");
                    Radio.Say("That is the oil. Try not to wear it.");
                });
            else if (!Has("lens"))
                Better(ref offer, lamp, "clean the lens", () =>
                {
                    Set("lens");
                    Radio.Say("Clean. The gulls will be offended.");
                });
            else if (Has("oil"))
                Better(ref offer, lamp, "light the lamp", () => Set("lit"));
            return offer.Do != null;
        }

        public override void End()
        {
            base.End();
            jug = null;
        }
    }
}
