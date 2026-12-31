using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // What was left behind: it lies there with a soft glint, comes to the hand, and is read.
    public sealed partial class Places
    {
        private const float ShownWithin = 45f, GlintWithin = 26f, Size = 1.7f, Leaves = .4f;

        /// <summary>One find where it lies.</summary>
        private sealed class Lying
        {
            public Treasure What;
            /// <summary>Known once its place stands.</summary>
            public bool Put;
            public Vector3 At;
            public GameObject Shown;
            /// <summary>Seconds since it was taken; under 0 it still lies here.</summary>
            public float Gone = -1f;
        }

        private static readonly string[] Photos =
        {
            "A photograph: a table by the lake, two cups on it", "A photograph: the cabin, when its wood was new",
            "A photograph: snow up to the windows", "A photograph: a rowboat, and a very proud fish", "A photograph: the tower on the hill, all lit up"
        };
        private static readonly string[] Carvings =
        {
            "A small wooden fox, worn smooth by a thumb", "A small wooden owl. One ear is missing", "A small wooden trout, scales and all",
            "A small wooden bear, asleep", "A small wooden duck. It would float", "A small wooden deer, listening"
        };
        private static readonly string[] Keys =
        {
            "A cold, heavy key. Somewhere a lock is waiting", "A key with a blue ribbon, almost white by now", "A tiny key, for a tiny secret"
        };

        private readonly List<Vector3> nooks = new List<Vector3>();
        private Mesh star;
        private string letter;
        private float letterIn;

        private void TickFinds(float step)
        {
            foreach (Site site in sites)
            {
                if (site.Finds.Count == 0 || site.Far > site.Place.Radius + ShownWithin + 5f) continue;
                for (int i = site.Finds.Count - 1; i >= 0; i--)
                {
                    Lying one = site.Finds[i];
                    if (one.Gone >= 0f)
                    {
                        if (ToHand(one, step)) site.Finds.RemoveAt(i);
                        continue;
                    }
                    if (site.Still == null || site.Next <= site.Scene.Pieces.Count) continue;
                    if (!one.Put) Lay(site, one);
                    float far = Vector3.Distance(one.At, Play.Walker.Eye);
                    if (far < ShownWithin && one.Shown == null) Show(one);
                    else if (far > ShownWithin + 4f && one.Shown != null)
                    {
                        Object.Destroy(one.Shown);
                        one.Shown = null;
                    }
                    if (far < GlintWithin) Glint(one.At + Vector3.up * .12f, .05f + far * .004f, 2.8f, .9f, one.What.Nook * .9f);
                }
            }
            if (letter == null || (letterIn -= step) > 0f) return;
            string id = letter;
            letter = null;
            if (!Play.Open("letter", id)) Play.Say(Blueprints.Of(id)?.Name ?? "The ink ran, but it can be read", 3.5f);
        }

        /// <summary>
        /// Where it lies: first the spots of the plan that one can reach, then the nooks of the scene. What the plan
        /// has under the ground (a cellar) is left out: the land has no hole there.
        /// </summary>
        private void Lay(Site site, Lying one)
        {
            nooks.Clear();
            if (site.Building != null)
                foreach ((string _, PlanPlace spot) in site.Building.Each(p => p.Spots))
                    if (spot.Kind == "find" && spot.At.y > site.At.y - .3f)
                        nooks.Add(spot.At);
            foreach (SceneNook nook in site.Scene.Nooks) nooks.Add(NookAt(site, nook));
            one.At = nooks[Mathf.Min(one.What.Nook, nooks.Count - 1)];
            one.Put = true;
        }

        /// <summary>Dry, and not inside a trunk: else a little nearer to the middle.</summary>
        private Vector3 NookAt(Site site, SceneNook nook)
        {
            Vector3 at = default;
            for (float share = 1f; share > .2f; share -= .15f)
            {
                at = Out(site, nook.X * share, nook.Y, nook.Z * share, false);
                if (at.y - nook.Y > WorldData.WaterLevel + .05f && !InTree(site, at, .6f)) break;
            }
            return at;
        }

        private void Show(Lying one)
        {
            Model model = Models.Get(Items.Of(one.What.Item).Model);
            one.Shown = Models.Spawn(model ?? Models.Get("Crate"), Play.Root);
            if (one.Shown == null) return;
            // Half of it in the hand is small: a little larger on the ground, else nobody sees it in the fern.
            float size = model == null ? .3f : Size, low = model?.Bounds.min.y ?? 0f;
            one.Shown.transform.SetPositionAndRotation(one.At + Vector3.up * (.015f - low * size), Quaternion.Euler(0f, one.At.x * 57f % 360f, 0f));
            one.Shown.transform.localScale = Vector3.one * size;
        }

        /// <summary>It comes to the hand and is gone. True when it is over.</summary>
        private bool ToHand(Lying one, float step)
        {
            one.Gone += step;
            float t = Mathf.Clamp01(one.Gone / Leaves);
            if (one.Shown == null) return true;
            Vector3 hand = Play.Walker.Eye + Play.Camera.transform.rotation * new Vector3(.18f, -.36f, .45f);
            float soft = Mathf.SmoothStep(0f, 1f, t);
            one.Shown.transform.position = Vector3.Lerp(one.At, hand, soft) + Vector3.up * (.12f * Mathf.Sin(t * Mathf.PI));
            one.Shown.transform.localScale = Vector3.one * (Size * Mathf.Lerp(1f, .25f, soft));
            if (t < 1f) return false;
            Object.Destroy(one.Shown);
            one.Shown = null;
            return true;
        }

        private void OfferFind(Site site, ref Offer offer)
        {
            Lying best = null;
            float least = offer.Far;
            foreach (Lying one in site.Finds)
            {
                if (one.Gone >= 0f || one.Shown == null) continue;
                float far = Play.Aim(one.At, 2.6f);
                if (far >= least) continue;
                least = far;
                best = one;
            }
            if (best != null) offer = OfferOf(site, best, least);
        }

        // Apart, so that nothing is made while nothing is offered.
        private Offer OfferOf(Site site, Lying one, float far) => new Offer
        {
            At = one.At + Vector3.up * .1f, Far = far, Words = "take the " + Items.Of(one.What.Item).Name.ToLowerInvariant(), Do = () => Reach(site, one)
        };

        private void Reach(Site site, Lying one)
        {
            var hands = Play.Get<IHands>();
            if (hands == null) Take(site, one);
            else hands.Do("pickup", one.At, () => Take(site, one));
        }

        /// <summary>The hand has met it. A full bag says so by itself, and it stays.</summary>
        private void Take(Site site, Lying one)
        {
            if (one.Gone >= 0f || Play.Gain(one.What.Item, 1, one.At) == 0) return;
            one.Gone = 0f;
            taken.Add(one.What.Id);
            string id = one.What.Id;
            switch (one.What.Item)
            {
                case "blueprint":
                    Blueprint plan = Blueprints.Next(Play.State, site.Place.Type);
                    if (plan != null)
                    {
                        Play.State.Known.Add(id = plan.Id);
                        Read(id);
                    }
                    else Play.Say("I know this one by heart", 3f);
                    break;
                case "letter":
                    // Read here, it does not wait on the table at home as well.
                    Play.State.Known.Add(id);
                    Read(id);
                    break;
                case "photo": Play.Say(Photos[(one.What.Number - 1) % Photos.Length], 4f); break;
                case "carving": Play.Say(Carvings[(one.What.Number - 1) % Carvings.Length], 4f); break;
                case "old_key": Play.Say(Keys[(one.What.Number - 1) % Keys.Length], 4f); break;
                case "radio_part":
                    int have = Play.State.Have(Play.Me, "radio_part");
                    Play.Say(have >= AdventureState.TowerParts ? "That is all of them. Up to the tower" : "A part of the old radio. The tower on the hill is missing it", 4f);
                    break;
            }
            // The page of each find in the sketchbook, and one of the twenty-four.
            Play.State.Note(id);
            Play.Tell("found", id, 1f, one.At);
            Play.Studio.KeepSoon();
        }

        /// <summary>Open it when the hand is back.</summary>
        private void Read(string id)
        {
            letter = id;
            letterIn = .8f;
        }

        /// <summary>A small star that comes, turns a little and goes, every so many seconds.</summary>
        private void Glint(Vector3 at, float size, float every, float lasts, float later)
        {
            float t = Mathf.Repeat(now + later, every) / lasts;
            if (t < 1f) Star(at, size * Mathf.Sin(t * Mathf.PI), now * 20f % 360f);
        }

        private void Star(Vector3 at, float size, float turn)
        {
            Vector3 to = Play.Camera.transform.position - at;
            if (size <= .001f || to.sqrMagnitude < .01f) return;
            if (star == null) star = MakeStar();
            Graphics.RenderMesh(new RenderParams(Models.Material("Glow")), star, 0,
                Matrix4x4.TRS(at + to.normalized * .1f, Quaternion.LookRotation(to) * Quaternion.Euler(0f, 0f, turn), Vector3.one * size));
        }

        private static Mesh MakeStar()
        {
            const int Points = 8;
            var points = new Vector3[Points + 1];
            var colours = new Color[Points + 1];
            var sides = new int[Points * 6];
            Color warm = new Color(1f, .87f, .60f).linear;
            warm.a = 0f; // no wind
            colours[0] = warm;
            for (int i = 0; i < Points; i++)
            {
                float a = i * Mathf.PI / 4f, r = i % 2 == 0 ? 1f : .16f;
                points[i + 1] = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f);
                colours[i + 1] = warm;
                int next = (i + 1) % Points + 1;
                // Seen from both sides.
                new[] { 0, i + 1, next, 0, next, i + 1 }.CopyTo(sides, i * 6);
            }
            var mesh = new Mesh { name = "Glint", vertices = points, colors = colours, uv = new Vector2[Points + 1], triangles = sides };
            var up = new Vector3[Points + 1];
            for (int i = 0; i < up.Length; i++) up[i] = Vector3.forward;
            mesh.normals = up;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
