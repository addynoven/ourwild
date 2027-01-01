using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Making things: campfires, what takes its time at a place, meals and the garden.</summary>
    public sealed partial class Craft : Part, ISharing, ITimeAway
    {
        /// <summary>Beyond this far nothing is moved or drawn.</summary>
        private const float Near = 120f;

        private readonly CraftData data = new CraftData();
        /// <summary>For the two games that try the valley.</summary>
        internal CraftData Data => data;
        private readonly Shapes shapes = new Shapes();
        private readonly List<Puffs> puffs = new List<Puffs>();
        private Transform root;
        private Material vapour;
        private Offer best;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("craft", 55, () => new Craft());

        public override void Begin()
        {
            root = new GameObject("Craft").transform;
            root.SetParent(Play.Root, false);
            // As the chimney smoke, but it does not fade when one stands close: for steam, dust and drops.
            vapour = new Material(Play.Kit.Smoke);
            vapour.SetFloat("_Drift", 0f);
            Garden.Starter(Play.State);
            BeginFires();
            BeginBeds();
            BeginJobs();
        }

        public void Pass(float hours, int dawns) => data.Away(Play.Hour, hours, dawns, Play.State.Day, Play.State.Known.Contains("grow_warm"));

        public override void Tick(float step)
        {
            float hours = data.Pass(Play.Hour);
            if (hours > 0f) data.Burn(hours);
            // With friends the host's beds grow and are told: a guest's own night would count twice.
            if (Play.Get<Together>()?.Follows ?? false) data.Day = Play.State.Day;
            else data.Nights(Play.State.Day, Play.State.Known.Contains("grow_warm"));
            TickFires(step);
            TickBeds(step);
            TickJobs(step);
        }

        public override bool Offers(out Offer offer)
        {
            best = new Offer { Far = float.PositiveInfinity };
            OfferFires();
            OfferBeds();
            OfferJobs();
            offer = best;
            return best.Do != null;
        }

        /// <summary>Keep this one if it is better aimed at than what there is.</summary>
        private void Consider(Vector3 at, string words, Action act, float within = 2.6f)
        {
            float far = Play.Aim(at, within);
            if (!(far < best.Far)) return;
            best = new Offer { At = at, Words = words, Do = act, Far = far };
        }

        public override void Heard(in Happening what)
        {
            if (what.What == "make") Make(what.Which);
            else if (what.What == "eat") Eat(what.Which);
            else if (what.What == "morning")
                foreach (Job job in data.Jobs.Values) job.Left = 0f;
        }

        /// <summary>A deed of the hands, and what it does when they meet the thing. Without hands it is done at once.</summary>
        private void Deed(string deed, Vector3 at, Action touch)
        {
            IHands hands = Play.Get<IHands>();
            if (hands == null)
            {
                touch();
                return;
            }
            bool done = false;
            hands.Do(deed, at, () =>
            {
                if (done) return;
                done = true;
                touch();
            });
        }

        private Puffs NewPuffs(Transform parent, Material material, int count, Color colour, float rise, float spread, float from, float to, float life)
        {
            var made = new Puffs(parent, material, count) { Colour = colour, Rise = rise, Spread = spread, From = from, To = to, Life = life };
            puffs.Add(made);
            return made;
        }

        /// <summary>A model that stands on its own; null while its file is missing.</summary>
        private static GameObject Show(string name, Transform parent, Vector3 at, float yaw, bool near = false)
        {
            Model model = Models.Get(name);
            if (model == null) return null;
            GameObject shown = Models.Spawn(model, parent, near);
            shown.transform.position = at;
            shown.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * shown.transform.rotation;
            return shown;
        }

        private bool Far(Vector3 at) => (at - Play.Walker.Position).sqrMagnitude > Near * Near;

        private CraftShares shares;

        public IShares Shares => shares ??= new CraftShares(data, () => Play.State.Day);

        public override void Write(BinaryWriter to) => data.Write(to);

        public override void Read(BinaryReader from) => data.Read(from);

        public override void End()
        {
            foreach (Puffs one in puffs) one.Discard();
            puffs.Clear();
            shapes.Discard();
            if (vapour != null) UnityEngine.Object.Destroy(vapour);
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
