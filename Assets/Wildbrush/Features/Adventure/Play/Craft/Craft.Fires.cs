using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    public sealed partial class Craft
    {
        /// <summary>Seconds E is held before it means warming the hands, not the page.</summary>
        private const float Hold = .4f;

        private sealed class Campfire
        {
            public Fire Fire;
            public Vector3 At, Wood;
            public Transform Root;
            public GameObject Flames;
            public Renderer Painted;
            public Puffs Embers, Sparks, Smoke;
            public float Shown, Light, Flare;
            public Action Kindle, Add, Use;
        }

        private readonly List<Campfire> fires = new List<Campfire>();
        private MaterialPropertyBlock flare;
        private Campfire pressed;
        private float held;
        private bool warmed;

        private void BeginFires()
        {
            flare = new MaterialPropertyBlock();
            if (Cabin(out Vector3 cabin, out float yaw))
            {
                Sites.Fire(Play.World.Height, WorldData.WaterLevel, cabin.x, cabin.z, yaw, out float x, out float z);
                yard = x > 0f ? -1f : 1f;
                Sites.Out(cabin.x, cabin.z, yaw, x, z, out float wx, out float wz);
                AddFire(wx, wz, yaw);
            }
            foreach (MapPlace camp in Spots.Of(Play.World, PlaceType.Camp)) AddFire(camp.X, camp.Z, camp.Yaw);
        }

        /// <summary>Where the cabin stands and which way it looks.</summary>
        private bool Cabin(out Vector3 at, out float yaw)
        {
            ICabin cabin = Play.Get<ICabin>();
            if (cabin != null)
            {
                at = cabin.At;
                yaw = cabin.Yaw;
                return true;
            }
            bool found = Spots.First(Play.World, PlaceType.Cabin, out MapPlace place);
            at = found ? new Vector3(place.X, Play.World.Height(place.X, place.Z), place.Z) : default;
            yaw = found ? place.Yaw : 0f;
            return found;
        }

        /// <summary>A campfire, burning or not, stands this near.</summary>
        internal bool FireWithin(Vector3 at, float near)
        {
            foreach (Campfire fire in fires)
                if ((fire.At - at).sqrMagnitude < near * near)
                    return true;
            return false;
        }

        /// <summary>For the film: wood on the campfire nearest to this place, and where it is; null without one.</summary>
        internal Vector3? Stoke(Vector3 near)
        {
            Campfire best = null;
            foreach (Campfire fire in fires)
                if (best == null || (fire.At - near).sqrMagnitude < (best.At - near).sqrMagnitude) best = fire;
            if (best == null) return null;
            best.Fire.Feed();
            best.Flare = 1f;
            return best.At;
        }

        private void AddFire(float x, float z, float yaw)
        {
            var one = new Campfire { Fire = data.FireAt(CraftData.FireName(x, z)), At = new Vector3(x, Play.World.Height(x, z), z) };
            Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * 1.15f;
            one.Wood = new Vector3(x + side.x, Play.World.Height(x + side.x, z + side.z), z + side.z);
            Play.Props.Add(Models.Get("Campfire"), one.At, yaw, 1f, 90f);
            for (int i = 0; i < 3; i++)
                Play.Props.Add(Models.Get("ItemWood"), one.Wood + new Vector3((i - 1) * .14f, i == 1 ? .09f : 0f, 0f), yaw + i * 8f, 1f, 40f);
            one.Root = new GameObject("Fire").transform;
            one.Root.SetParent(root, false);
            one.Root.position = one.At;
            one.Flames = shapes.Flames(one.Root, Play.Kit.Flame);
            one.Flames.transform.localPosition = Vector3.up * .1f;
            one.Painted = one.Flames.GetComponent<Renderer>();
            one.Flames.SetActive(false);
            one.Embers = NewPuffs(one.Root, Play.Kit.Glow, 4, new Color(1f, .42f, .12f, .55f), .02f, .08f, .45f, .6f, 3f);
            one.Embers.At(one.At + Vector3.up * .12f);
            one.Sparks = NewPuffs(one.Root, Play.Kit.Glow, 9, new Color(1f, .66f, .28f, .9f), .7f, .16f, .05f, .02f, 1.8f);
            one.Sparks.At(one.At + Vector3.up * .3f);
            one.Smoke = NewPuffs(one.Root, Play.Kit.Smoke, 8, new Color(.62f, .60f, .66f, .35f), .55f, .2f, .25f, 1.1f, 4.5f);
            one.Smoke.At(one.At + Vector3.up * .75f);
            one.Kindle = () => Kindle(one);
            one.Add = () => AddWood(one);
            one.Use = () => Use(one);
            fires.Add(one);
        }

        private void TickFires(float step)
        {
            foreach (Campfire one in fires)
            {
                bool far = Far(one.At);
                if (one.Root.gameObject.activeSelf == far) one.Root.gameObject.SetActive(!far);
                if (far) continue;
                Fire fire = one.Fire;
                one.Shown = Mathf.MoveTowards(one.Shown, fire.Burning ? .5f + .5f * Mathf.Min(1f, fire.Fuel / Fire.HoursPerWood) : 0f, step * .5f);
                one.Light = Mathf.MoveTowards(one.Light, fire.Glow, step * .6f);
                bool flames = one.Shown > .02f;
                if (one.Flames.activeSelf != flames) one.Flames.SetActive(flames);
                if (flames)
                {
                    one.Flames.transform.localScale = Vector3.one * one.Shown;
                    one.Flare = Mathf.MoveTowards(one.Flare, 0f, step * .5f);
                    flare.SetFloat("_Flare", one.Flare);
                    one.Painted.SetPropertyBlock(flare);
                }
                one.Embers.Tick(step, fire.Burning || fire.Embers ? Mathf.Clamp01(one.Light * 1.5f) : 0f);
                one.Sparks.Tick(step, fire.Burning ? one.Shown : 0f);
                one.Smoke.Tick(step, fire.Burning ? .9f : fire.Embers ? .35f : 0f);
                if (one.Light > .02f) Play.Lamps.Shine(one.At + Vector3.up * .55f, new Color(1f, .56f, .24f), 9f, 1.2f * one.Light, true);
            }
            TickPressed(step);
        }

        private void OfferFires()
        {
            foreach (Campfire one in fires)
            {
                if ((one.At - Play.Walker.Position).sqrMagnitude > 25f) continue;
                Vector3 middle = one.At + Vector3.up * .3f;
                Fire fire = one.Fire;
                if (!fire.Burning)
                {
                    if (fire.Embers) Consider(middle, "add wood", one.Add);
                    else Consider(middle, "light the fire", one.Kindle);
                    continue;
                }
                // What waits in the pot comes first: the pot and the flames are too close to aim between.
                bool waits = data.Jobs.TryGetValue(Station.Campfire, out Job job) && job.Waiting > 0 && Mathf.Abs(job.X - one.At.x) + Mathf.Abs(job.Z - one.At.z) < .1f;
                if (fire.Fuel < Fire.Low && Fire.Fuelling(Play.State, Play.Me) != null) Consider(middle, "add wood", one.Add);
                else if (!waits) Consider(middle, "cook, or hold to warm your hands", one.Use);
                if (fire.Takes) Consider(one.Wood + Vector3.up * .15f, "add wood", one.Add);
            }
        }

        private void Kindle(Campfire one)
        {
            if (!Play.State.CanPay(Play.Me, Fire.Kindling, false))
            {
                Play.Say("Three sticks would light it");
                return;
            }
            Deed("pickup", one.At, () =>
            {
                if (Play.State.Pay(Play.Me, Fire.Kindling, false)) Feed(one, "The sticks take, and the fire wakes");
            });
        }

        private void AddWood(Campfire one)
        {
            if (Fire.Fuelling(Play.State, Play.Me) == null)
            {
                Play.Say("A log, or two sticks, would feed it");
                return;
            }
            Deed("pickup", one.At, () =>
            {
                Need[] wood = Fire.Fuelling(Play.State, Play.Me);
                if (wood != null && Play.State.Pay(Play.Me, wood, false)) Feed(one, "The fire settles in");
            });
        }

        private void Feed(Campfire one, string words)
        {
            bool was = one.Fire.Burning;
            one.Fire.Feed();
            one.Flare = 1f;
            Play.Say(words);
            if (!was) Play.Tell("lit", "campfire", 1f, one.At);
        }

        /// <summary>E on a burning fire: a tap opens the page, holding warms the hands.</summary>
        private void Use(Campfire one)
        {
            if (Play.Keys == null)
            {
                Play.Open("craft", Station.Campfire);
                return;
            }
            pressed = one;
            held = 0f;
            warmed = false;
        }

        private void TickPressed(float step)
        {
            if (pressed == null) return;
            if (Play.Keys != null && Play.Keys[Key.E].isPressed)
            {
                if ((held += step) < Hold) return;
                IHands hands = Play.Get<IHands>();
                if (hands != null && !hands.Busy) hands.Do("warmhands", pressed.At + Vector3.up * .5f);
                if (!warmed) Play.Say("Warmth creeps back into your fingers");
                warmed = true;
                return;
            }
            pressed = null;
            if (!warmed) Play.Open("craft", Station.Campfire);
        }
    }
}
