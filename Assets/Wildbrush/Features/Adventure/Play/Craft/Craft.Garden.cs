using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Wildbrush.Adventure.Play
{
    public sealed partial class Craft
    {
        private sealed class Patch
        {
            public Bed Bed;
            public string Name;
            public Vector3 At;
            public Vector3[] Pots;
            public string[] Takes;
            public Transform Root;
            public GameObject[] Wet, Crops;
            public Vector3[] Sizes;
            public Puffs Drops;
            public string Seed;
            public int Stage;
            public float Grown, Damp, Pouring;
            public Action Sow, Water, Reap;
        }

        private static readonly string[] SowWords = { "sow carrots", "sow potatoes", "sow tomatoes", "sow herbs" };
        private static readonly string[] MoreWords =
            { "sow carrots (wheel for other seeds)", "sow potatoes (wheel for other seeds)", "sow tomatoes (wheel for other seeds)", "sow herbs (wheel for other seeds)" };

        private readonly List<Patch> patches = new List<Patch>();
        /// <summary>Which side of the cabin the small beds are on: the one away from the fire.</summary>
        private float yard = -1f;
        private float look;
        private int chosen;

        private void BeginBeds()
        {
            if (Cabin(out Vector3 cabin, out float yaw))
                for (int i = 0; i < 2; i++)
                {
                    Sites.Out(cabin.x, cabin.z, yaw, yard * 6.6f, 4.3f + i * 1.7f, out float x, out float z);
                    var at = new Vector3(x, Play.World.Height(x, z), z);
                    Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                    var pots = new Vector3[3];
                    for (int p = 0; p < 3; p++) pots[p] = at + turn * new Vector3((p - 1) * .48f, .13f, 0f);
                    Patch bed = AddPatch("yard_" + (i + 1), pots, Garden.Outside);
                    GameObject frame = shapes.BedFrame(bed.Root);
                    frame.transform.SetPositionAndRotation(at, turn);
                }
            SyncBeds();
        }

        /// <summary>The greenhouse grows with its steps: look for beds that are new.</summary>
        private void SyncBeds()
        {
            IReadOnlyList<StationAt> all = Play.Get<ICabin>()?.Stations;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                StationAt one = all[i];
                if (one.Kind != "plant" || one.Pots == null || one.Pots.Length == 0) continue;
                Patch had = null;
                foreach (Patch patch in patches)
                    if (patch.Name == one.Name)
                        had = patch;
                string name = one.Name ?? CraftData.FireName(one.At.x, one.At.z);
                if (had == null) AddPatch(name, one.Pots, Garden.Seeds);
                else if (had.Pots.Length != one.Pots.Length || (had.Pots[0] - one.Pots[0]).sqrMagnitude > .001f)
                {
                    Discard(had);
                    AddPatch(name, one.Pots, Garden.Seeds);
                }
            }
        }

        private Patch AddPatch(string name, Vector3[] pots, string[] takes)
        {
            var one = new Patch
            {
                Bed = data.BedAt(name), Name = name, Pots = (Vector3[])pots.Clone(), Takes = takes,
                Wet = new GameObject[pots.Length], Crops = new GameObject[pots.Length], Sizes = new Vector3[pots.Length]
            };
            foreach (Vector3 pot in pots) one.At += pot / pots.Length;
            one.Root = new GameObject("Bed").transform;
            one.Root.SetParent(root, false);
            for (int i = 0; i < pots.Length; i++)
            {
                one.Wet[i] = shapes.Wet(one.Root);
                one.Wet[i].transform.position = pots[i];
                one.Wet[i].SetActive(false);
            }
            one.Drops = NewPuffs(one.Root, vapour, 14, new Color(.66f, .78f, .95f, .85f), -.3f, .28f, .04f, .03f, .9f);
            one.Drops.At(one.At + Vector3.up * .55f);
            one.Sow = () => Sow(one);
            one.Water = () => Water(one);
            one.Reap = () => Reap(one);
            patches.Add(one);
            return one;
        }

        private void Discard(Patch one)
        {
            puffs.Remove(one.Drops);
            one.Drops.Discard();
            UnityEngine.Object.Destroy(one.Root.gameObject);
            patches.Remove(one);
        }

        private void TickBeds(float step)
        {
            if ((look += step) >= 1f)
            {
                look = 0f;
                SyncBeds();
            }
            foreach (Patch one in patches)
            {
                if (Far(one.At)) continue;
                Bed bed = one.Bed;
                one.Damp = Mathf.MoveTowards(one.Damp, bed.WateredDay == Play.State.Day ? 1f : 0f, step);
                one.Pouring = Mathf.Max(0f, one.Pouring - step);
                one.Drops.Tick(step, one.Pouring > 0f ? 1f : 0f);
                bool damp = one.Damp > .02f;
                for (int i = 0; i < one.Wet.Length; i++)
                {
                    if (one.Wet[i].activeSelf != damp) one.Wet[i].SetActive(damp);
                    if (damp) one.Wet[i].transform.localScale = new Vector3(one.Damp, 1f, one.Damp);
                }
                Show(one, step);
            }
        }

        /// <summary>The crops: they shrink away when gone and swell up when new, never pop.</summary>
        private void Show(Patch one, float step)
        {
            Bed bed = one.Bed;
            bool current = bed.Seed == one.Seed && (bed.Empty || bed.Stage == one.Stage);
            if (!current && (one.Seed == null || bed.Seed != null || one.Grown <= 0f))
            {
                for (int i = 0; i < one.Crops.Length; i++)
                    if (one.Crops[i] != null) UnityEngine.Object.Destroy(one.Crops[i]);
                one.Seed = bed.Seed;
                one.Stage = bed.Empty ? 0 : bed.Stage;
                one.Grown = 0f;
                if (bed.Empty) return;
                for (int i = 0; i < one.Crops.Length; i++)
                {
                    one.Crops[i] = Show(Garden.Model(bed.Seed, bed.Stage), one.Root, one.Pots[i], i * 137f);
                    if (one.Crops[i] == null) continue;
                    one.Sizes[i] = one.Crops[i].transform.localScale;
                    one.Crops[i].transform.localScale = one.Sizes[i] * .5f;
                }
                return;
            }
            if (one.Seed == null) return;
            float target = bed.Empty ? 0f : 1f;
            if (Mathf.Approximately(one.Grown, target)) return;
            one.Grown = Mathf.MoveTowards(one.Grown, target, step * .8f);
            float size = bed.Empty ? Mathf.SmoothStep(0f, 1f, one.Grown) : Mathf.Lerp(.5f, 1f, Mathf.SmoothStep(0f, 1f, one.Grown));
            for (int i = 0; i < one.Crops.Length; i++)
                if (one.Crops[i] != null)
                    one.Crops[i].transform.localScale = one.Sizes[i] * size;
        }

        private void OfferBeds()
        {
            foreach (Patch one in patches)
            {
                if ((one.At - Play.Walker.Position).sqrMagnitude > 25f) continue;
                Vector3 at = one.At + Vector3.up * .15f;
                Bed bed = one.Bed;
                if (bed.Ripe) Consider(at, "harvest", one.Reap);
                else if (bed.Thirsty(Play.State.Day)) Consider(at, "water", one.Water);
                else if (bed.Empty && Play.Aim(at) < best.Far)
                {
                    int kinds = Seeds(one, -1, out _);
                    if (kinds == 0) continue;
                    Choose(kinds);
                    Seeds(one, chosen % kinds, out string seed);
                    int word = Array.IndexOf(Garden.Seeds, seed);
                    Consider(at, kinds > 1 ? MoreWords[word] : SowWords[word], one.Sow);
                }
            }
        }

        /// <summary>How many kinds of seed there are for this bed, and the one of them asked for.</summary>
        private int Seeds(Patch one, int wanted, out string seed)
        {
            seed = null;
            int kinds = 0;
            foreach (string id in one.Takes)
            {
                if (Play.State.Have(Play.Me, id) == 0) continue;
                if (kinds == wanted) seed = id;
                kinds++;
            }
            return kinds;
        }

        private void Choose(int kinds)
        {
            if (Play.Mouse != null)
            {
                float wheel = Play.Mouse.scroll.ReadValue().y;
                if (wheel != 0f) chosen = (chosen % kinds + (wheel < 0f ? 1 : kinds - 1)) % kinds;
            }
            if (Play.Keys != null)
                for (int i = 0; i < kinds; i++)
                    if (Play.Keys[Key.Digit1 + i].wasPressedThisFrame)
                        chosen = i;
        }

        private void Sow(Patch one)
        {
            int kinds = Seeds(one, -1, out _);
            if (kinds == 0) return;
            Seeds(one, chosen % kinds, out string seed);
            Deed("pickup", one.At, () =>
            {
                if (!one.Bed.Empty || !Play.State.Pay(Play.Me, new[] { new Need(seed, 1) }, false)) return;
                one.Bed.Sow(seed);
                Play.Say("Tucked into the soil");
                Play.Tell("planted", seed, 1f, one.At);
            });
        }

        private void Water(Patch one) => Deed("water", one.At, () =>
        {
            if (!one.Bed.Water(Play.State.Day)) return;
            Sounds.Cue("water", one.At);
            one.Pouring = 1.4f;
            Play.Say("The soil drinks it in");
        });

        private void Reap(Patch one) => Deed("pickup", one.At, () =>
        {
            if (!one.Bed.Ripe) return;
            string crop = Garden.Crop(one.Bed.Seed);
            bool chest = false;
            Play.Say("Fresh from the bed");
            foreach (Need got in one.Bed.Harvest(Play.Random.NextDouble(), Play.Random.NextDouble()))
            {
                int taken = Items.Of(got.Item).Kind == ItemKind.Seed ? Play.Gain(got.Item, got.Count, one.At) : Play.Gather(got.Item, got.Count, one.At);
                // Nothing grown is lost: what the bag cannot hold waits in the chest.
                if (taken < got.Count && Play.State.Store.Add(got.Item, got.Count - taken) > 0) chest = true;
            }
            if (chest) Play.Say("The rest went to the chest");
            Play.Tell("harvested", crop, 1f, one.At);
        });
    }
}
