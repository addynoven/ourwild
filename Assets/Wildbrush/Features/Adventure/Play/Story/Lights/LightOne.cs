using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The first light: the radio in the cabin, the way to the lighthouse by what stands on it, and there the
    /// oil, the lens and the match. Flags: answered, mark0 to mark2, there, oil, lens, lit.
    /// </summary>
    internal sealed class LightOne : LightChapter
    {
        /// <summary>Three minutes of play before she is heard.</summary>
        private const float Rings = 180f, Again = 45f;
        private const string From = "story.lights.from";
        private static readonly Color Warm = new Color(1f, .74f, .42f);
        /// <summary>In the metres of the cabin's plan: on the low table beside where the letters lie.</summary>
        private static readonly Vector3 Table = new Vector3(-1.25f, 1.08f, 1.4f);

        private List<Mark> marks = new List<Mark>();
        private Vector3 cabin, light, can, lamp;
        private bool hasCabin, hasLight, tower, water, carrying, asked;
        private Thing house;
        private GameObject radio, jug;
        private float ringIn, checkIn, was, fog = .8f, now;
        private int rang;
        private string heard;

        public LightOne() : base(1) { }

        /// <summary>What the light is called when she speaks of it: not every plan has a tower.</summary>
        private string Name => tower ? "lighthouse" : "old lamp";

        protected override void Begin()
        {
            WorldData world = Play.World;
            if (Spots.First(world, PlaceType.Cabin, out MapPlace home))
            {
                hasCabin = true;
                cabin = new Vector3(home.X, world.Height(home.X, home.Z), home.Z);
            }
            FindLight(world);
            if (hasCabin && hasLight)
            {
                marks = LightWay.Between(world.Spots, cabin.x, cabin.z, light.x, light.z);
                water = LightWay.Water((x, z) => world.Height(x, z) < WorldData.WaterLevel, cabin.x, cabin.z, light.x, light.z);
            }
            // What was already reached when the game was taken up is not said again.
            heard = Reached();
        }

        private void FindLight(WorldData world)
        {
            MapPlace place;
            if (Spots.First(world, PlaceType.Lighthouse, out place))
                foreach (Thing thing in world.Things)
                    if (thing.Kind == ThingKind.Lighthouse && Math.Abs(thing.X - place.X) + Math.Abs(thing.Z - place.Z) < 12f)
                    {
                        hasLight = tower = true;
                        house = thing;
                        float low = LighthousePlan.Base(world, thing);
                        light = new Vector3(thing.X, low, thing.Z);
                        can = Inside(340f, 1.4f, low + LighthousePlan.Ground + .05f);
                        lamp = new Vector3(thing.X, low + LighthousePlan.LampY, thing.Z);
                        return;
                    }
            // No tower on this plan: an old lamp at the furthest of the high and the old places.
            float best = 0f;
            foreach (MapPlace one in world.Spots)
            {
                if (one.Type != PlaceType.Lighthouse && one.Type != PlaceType.RadioTower && one.Type != PlaceType.Ruin) continue;
                float far = (one.X - cabin.x) * (one.X - cabin.x) + (one.Z - cabin.z) * (one.Z - cabin.z);
                if (far <= best) continue;
                best = far;
                hasLight = true;
                light = new Vector3(one.X, world.Height(one.X, one.Z), one.Z);
            }
            can = light + new Vector3(3f, 0f, 0f);
            can.y = world.Height(can.x, can.z);
            lamp = light + Vector3.up * 1.4f;
        }

        private Vector3 Inside(float angle, float out_, float high)
        {
            (float x, float z) = LighthousePlan.At(angle, out_);
            (float wx, float wz) = LighthousePlan.ToWorld(house, x, z);
            return new Vector3(wx, high, wz);
        }

        private string Reached()
        {
            if (Done) return "lit";
            if (Has("there")) return "there";
            if (!Has("answered")) return "";
            int next = 0;
            while (next < marks.Count && Has("mark" + next)) next++;
            return "mark" + next;
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public override void Tick(float step)
        {
            if (!hasCabin || !hasLight) return;
            now += step;
            AdventureState state = Play.State;
            // Once per adventure: a new one hears her the first evening, an old one from the next morning.
            if (state.Number(From) <= 0) state.Numbers[From] = state.Day == 1 && state.Played < Rings ? 1 : state.Day + 1;

            if (Done)
            {
                Radio.Fog = -.25f;
                Say("lit");
                // No tower, so no beam: the old lamp glows by itself.
                if (!tower) Play.Lamps.Shine(lamp, Warm, 12f, 1.5f);
                Take(ref jug);
                return;
            }
            if (!Has("answered"))
            {
                Ring(step);
                return;
            }
            Take(ref radio);
            // Her lamp stays dark till it is lit, whatever the hour.
            if (tower) LighthouseLife.Of(Play.World, house).Set = false;

            Vector3 feet = Play.Walker.Position;
            for (int i = 0; i < marks.Count; i++)
                if (!Has("mark" + i) && new Vector2(feet.x - marks[i].X, feet.z - marks[i].Z).magnitude < marks[i].Near)
                    // Whoever gets further has passed the ones before.
                    for (int j = 0; j <= i; j++)
                        Set("mark" + j);
            if (!Has("there") && Flat(feet, light) < 16f) Set("there");

            string at = Reached();
            Say(at);
            if (at == "there")
            {
                Radio.Fog = .3f;
                Things(feet);
            }
            else Guide(step, feet, int.Parse(at.Substring(4)));
        }

        /// <summary>What she says when the way has come so far, once for each player.</summary>
        private void Say(string at)
        {
            if (at == heard) return;
            string before = heard;
            heard = at;
            Radio.Hush();
            if (at == "lit")
            {
                // Also when a friend struck the match.
                if (tower) LighthouseLife.Of(Play.World, house).Set = true;
                Radio.Say("There it goes. I can see it from here.",
                    "The fog will not come back as thick. Not in your valley.",
                    "I went to look at new lamps and found five old ones gone dark.",
                    "That was one. The next is the Ferry Light. Not today.",
                    "Go and put the kettle on. Ida, out.");
            }
            else if (at == "there")
                Radio.Say("You found it. Well done.",
                    "Three small things. Oil from downstairs, up to the lamp.",
                    "Then wipe the lens. Then light it. I will wait.");
            else
            {
                if (before == "")
                {
                    Radio.Say("Oh, good. You can hear me. I am Ida. You may have read my letters.",
                        "The fog has come in because five lights went out. Mine is on the wrong side of it.",
                        "Take the small radio. Can you light the " + Name + " for me? No hurry. Some hurry.");
                    if (water)
                        Radio.Say(BoatNear() ? "There is water between. There is a boat near the cabin. It floats, mostly."
                            : "There is water between. Go round it, or find a boat.");
                }
                int next = int.Parse(at.Substring(4));
                if (next > 0 && before != "" && next <= marks.Count) Radio.Say("That is " + marks[next - 1].Name + ". Good.");
                Radio.Say(Leg(next));
            }
        }

        private string Leg(int next)
        {
            Vector3 feet = Play.Walker.Position;
            if (next < marks.Count)
                return "Head " + LightWay.Heading(marks[next].X - feet.x, marks[next].Z - feet.z) + " till you find " + marks[next].Name + ".";
            return "Now " + LightWay.Heading(light.x - feet.x, light.z - feet.z) + ". Look for the " + Name + ". It is not shy.";
        }

        private bool BoatNear()
        {
            foreach (Thing thing in Play.World.Things)
                if (thing.Kind == ThingKind.Boat && new Vector2(thing.X - cabin.x, thing.Z - cabin.z).magnitude < 90f)
                    return true;
            return false;
        }

        /// <summary>Thick on the way, thinner while one gets nearer to what she named.</summary>
        private void Guide(float step, Vector3 feet, int next)
        {
            Vector3 to = next < marks.Count ? new Vector3(marks[next].X, 0f, marks[next].Z) : light;
            if ((checkIn -= step) <= 0f)
            {
                checkIn = 1.5f;
                float far = Flat(feet, to);
                if (was > 0f && far < was - .6f) fog = .3f;
                else if (was > 0f && far > was + .6f) fog = 1f;
                was = far;
            }
            Radio.Fog = Flat(feet, light) < 45f ? .25f : fog;
        }

        private void Ring(float step)
        {
            AdventureState state = Play.State;
            if (state.Day < state.Number(From) || state.Played < Rings) return;
            Vector3 table = Out(Table);
            if (radio == null) radio = Lay("ItemRadioPart", table, 1.4f);
            float far = (Play.Walker.Position - cabin).magnitude;
            if (far > 30f) return;
            Play.Lamps.Shine(table + Vector3.up * .3f, Warm, 2f, .8f + .2f * Mathf.Sin(now * 3f));
            // Five times in all, then the radio only glows.
            if (rang >= 5 || (ringIn -= step) > 0f || Radio.Talking) return;
            ringIn = Again;
            // Twice in words, after that only the hiss: whoever does not care is let be.
            if (rang++ < 2) Radio.Say(rang == 1 ? "Is somebody in my cabin?" : "Hello? The radio on the table. It does not bite.");
            else Radio.Hiss(.08f);
        }

        private Vector3 Out(Vector3 local) =>
            Play.Get<ICabin>()?.Out(local) ?? cabin + local;

        /// <summary>Oil up to the lamp, the lens, the match.</summary>
        private void Things(Vector3 feet)
        {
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

        /// <summary>On the floor the lamp stands on.</summary>
        private bool AtLamp(Vector3 feet) => Mathf.Abs(feet.y + 1.4f - lamp.y) < 1.5f;

        public override bool Offers(out Offer offer)
        {
            offer = default;
            if (!hasCabin || !hasLight || Done) return false;
            if (!Has("answered"))
            {
                if (radio == null) return false;
                Vector3 table = Out(Table);
                float near = Play.Aim(table, 2.4f);
                if (float.IsInfinity(near)) return false;
                offer = Radio.Deed(table, "answer the radio", near, () =>
                {
                    Radio.Hush();
                    Set("answered");
                });
                return true;
            }
            if (!Has("there")) return false;
            if (!Has("oil") && !carrying)
            {
                float near = Play.Aim(can, 2.2f);
                if (!float.IsInfinity(near))
                {
                    offer = Radio.Deed(can, "take the oil", near, () => carrying = true);
                    return true;
                }
            }
            float far = Play.Aim(lamp, 2.5f);
            // Not through the floor from the room below.
            if (float.IsInfinity(far) || !AtLamp(Play.Walker.Position)) return false;
            if (!Has("oil") && carrying)
                offer = Radio.Deed(lamp, "pour in the oil", far, () =>
                {
                    carrying = false;
                    Set("oil");
                    Radio.Say("That is the oil. Try not to wear it.");
                });
            else if (!Has("lens"))
                offer = Radio.Deed(lamp, "clean the lens", far, () =>
                {
                    Set("lens");
                    Radio.Say("Clean. The gulls will be offended.");
                });
            else if (Has("oil"))
                offer = Radio.Deed(lamp, "light the lamp", far, () => Set("lit"));
            else return false;
            return true;
        }

        private GameObject Lay(string name, Vector3 at, float scale)
        {
            Model model = Models.Get(name);
            if (model == null) return null;
            GameObject shown = Models.Spawn(model, Play.Root);
            shown.transform.position = at;
            shown.transform.localScale = Vector3.one * scale;
            return shown;
        }

        private static void Take(ref GameObject thing)
        {
            if (thing != null) UnityEngine.Object.Destroy(thing);
            thing = null;
        }

        public override void End()
        {
            Take(ref radio);
            Take(ref jug);
        }
    }
}
