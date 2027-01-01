using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The player's own hands and body: a tool on each of the digits 1 to 5, and every deed other parts ask for.
    /// What happens when is in <see cref="HandWork"/> and <see cref="Deed"/>, how it moves in
    /// <see cref="HandFeel"/>; here it meets the scene.
    /// </summary>
    public sealed class Hands : Part, IHands
    {
        private const float LooksAhead = .6f, AsksEvery = .2f, Walks = .5f;
        private static readonly Key[] Digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
        private static readonly string[] Rows = { "Row" };
        private static readonly string[] Drives = { "Drive" };
        private float driveLength;
        private static readonly Color Flame = new Color(1f, .62f, .30f), Starlight = new Color(.45f, .60f, 1f);

        private readonly HandWork work = new HandWork();
        private readonly HandFeel feel = new HandFeel();
        private readonly Tools tools = new Tools();
        private readonly bool[] owned = new bool[Tools.Order.Length];

        private WalkerBody body;
        private bool unseen;
        private readonly Dictionary<string, Meal> meals = new Dictionary<string, Meal>(StringComparer.Ordinal);
        private Transform gripLeft, gripRight;
        private PersonClothes clothes;
        private float rowLength, rowing;
        private string told;
        private bool hadIt, bagged, rooted;
        /// <summary>The cabin; far in the north if there is none.</summary>
        private Vector3 thing, flame, home = new Vector3(0f, 0f, 1e5f);
        private float asked, free = LooksAhead, reach = 9f, light, sinceHit = 99f, lastHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("hands", 10, () => new Hands());

        public string Held => Play.Me.Held;
        public bool Busy => work.Busy;
        public string Doing => work.Now?.Id;

        public Vector3 Tip => work.Raised <= 0f || body == null ? Hip : work.Shown == Tools.Rod ? body.Tip : body.Fist;

        /// <summary>Where a hand hangs, out of sight.</summary>
        private Vector3 Hip => Play.Walker.Eye + Quaternion.Euler(0f, Play.Walker.Yaw, 0f) * new Vector3(.27f, -.6f, .25f);

        public override void Begin()
        {
            body = new GameObject("Hands and body").AddComponent<WalkerBody>();
            body.transform.SetParent(Play.Root, false);
            Model arms = Get("PlayerArms", "arms"), own = Get("PlayerBody", "body");
            GameObject armsShape = Models.Spawn(arms, body.transform, true), ownShape = Models.Spawn(own, body.transform);
            body.Make(armsShape, arms.Actions, ownShape, own.Actions);
            foreach (Transform bone in armsShape.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "GripL") gripLeft = bone;
                if (bone.name == "GripR") gripRight = bone;
            }
            clothes = new PersonClothes(armsShape, ownShape);
            clothes.Wear(Person);
            foreach (string id in Tools.Order) Bring(id);
            Bring("map");
            if (arms.Actions.TryGetValue(Rows[0], out AnimationClip row)) rowLength = row.length;
            if (arms.Actions.TryGetValue(Drives[0], out AnimationClip drive)) driveLength = drive.length;
            tools.Load();
            work.Met += Met;
            if (Spots.First(Play.World, PlaceType.Cabin, out MapPlace cabin)) home = new Vector3(cabin.X, 0f, cabin.Z);
            told = Held;
            if (told != null && !body.Has(told)) Bring(told);
            Look();
            hadIt = Owns(told);
            bagged = InBag(told);
            lastHeight = Play.Walker.Position.y;
        }

        /// <summary>Who one is: in a valley what the others see, else what was chosen on the page.</summary>
        private static int Person => Valley.Session?.Person ?? Together.PlayerPerson;

        private static Model Get(string name, string standIn) => Models.Get(name) ?? StandIns.Make(standIn);

        private void Bring(string id)
        {
            // Nobody modelled a watering can: water comes out of the mug.
            Model model = id == Deed.Can ? Get("Mug", "mug") : Get(Items.Of(id).Model, id == "pick" ? "axe" : Array.IndexOf(Tools.Order, id) >= 0 ? id : "mug");
            (Carry how, string[] holds, float round) = Tools.Carried(id);
            GameObject shape = Models.Spawn(model, body.transform, true);
            if (how == Carry.Dish && gripLeft != null && gripRight != null)
            {
                // A meal is not in one fist: the body holds an empty thing, and the meal is laid on both hands.
                var meal = new Meal(id, shape, model.Bounds, body.transform);
                meals[id] = meal;
                (shape, how) = (meal.Root, Carry.Upright);
            }
            body.Item(id, shape, model.Bounds, how, holds, round);
        }

        private bool InBag(string id) => id != null && Play.Me.Bag.Count(id) > 0;

        private bool Owns(string id) => InBag(id) || id != null && Play.State.Store.Count(id) > 0;

        /// <summary>What there is to choose from now.</summary>
        private void Look()
        {
            for (int i = 0; i < owned.Length; i++) owned[i] = Owns(Tools.Order[i]);
        }

        public void Hold(string item)
        {
            if (string.IsNullOrEmpty(item)) item = null;
            Play.Me.Held = item;
            Told();
        }

        /// <summary>Whoever changed it, everyone hears of it once.</summary>
        private void Told()
        {
            if (told == Held) return;
            told = Held;
            hadIt = Owns(told);
            bagged = InBag(told);
            if (told != null && !body.Has(told)) Bring(told); // a fish, a letter: anything may be held
            Look();
            tools.Show();
            Play.Tell("tool", told ?? "");
        }

        public bool Do(string deed, Vector3 at, Action touch = null, Action done = null, string with = null)
        {
            if (!work.Leave()) return false;
            Deed wanted = Deed.Of(deed);
            if (wanted.Id != deed) Debug.LogWarning($"hands: no deed \"{deed}\", done as {wanted.Id}");
            if (!work.Begin(wanted, Careful(deed, touch), Careful(deed, done), Play.Kind("strong"), with)) return false;
            thing = at;
            if (with != null && !body.Has(with)) Bring(with);
            if (wanted.Tool != null && !body.Has(wanted.Tool)) Bring(wanted.Tool);
            if (wanted.Keeps && Held != wanted.Tool) Hold(wanted.Tool);
            return true;
        }

        /// <summary>A mistake in what another part does with a deed is written down, and the hands go on.</summary>
        private static Action Careful(string deed, Action act) => act == null ? (Action)null : () =>
        {
            try { act(); }
            catch (Exception e) { Debug.LogError($"what \"{deed}\" was to do failed: {e}"); }
        };

        private void Met(Deed deed)
        {
            if (deed.Nod > 0f) sinceHit = 0f;
            if (deed.Noise != null) Play.Tell("noise", deed.Noise, deed.Loud, thing);
        }

        private void Pressed()
        {
            Keyboard keys = Play.Keys;
            if (keys == null) return;
            string tool = keys.fKey.wasPressedThisFrame && !(Play.Get<ILine>()?.Holds ?? false) && !(Play.Get<IWheel>()?.Pushes ?? false) ? Tools.Lantern : null;
            for (int i = 0; i < Digits.Length; i++)
                if (keys[Digits[i]].wasPressedThisFrame)
                    tool = Tools.Order[i];
            if (tool == null || !work.Leave()) return;
            Look();
            bool have = Owns(tool);
            if (!have && Held != tool)
            {
                Play.Say($"No {Items.Of(tool).Name.ToLowerInvariant()} yet", 1.6f);
                tools.Show();
            }
            Hold(Tools.Press(tool, Held, have));
        }

        public override void Tick(float step)
        {
            Explorer walker = Play.Walker;
            Pressed();
            asked -= step;
            if (asked <= 0f)
            {
                asked = AsksEvery;
                free = walker.Ahead(LooksAhead);
                reach = 9f * (1f + Play.Kind("night"));
                // Given away or put in no bag of ours: it is not in the hand any more either.
                // Also when it left the bag for the store: then it lies there.
                bool inBag = InBag(Held);
                if (hadIt && !Owns(Held) || bagged && !inBag) Hold(null);
                bagged = inBag && Held != null;
            }
            Told();
            clothes.Wear(Person);

            bool boat = walker.Rowing > 0, oars = boat && walker.Pull > .05f;
            float turn = 0f;
            Quaternion car = Quaternion.identity;
            bool wheel = Play.Get<IWheel>()?.Holding(out turn, out car) ?? false;
            // At the wheel the tool goes down, as at the oars.
            work.Tick(step, oars || wheel ? null : Held, body.Speed > Walks && !boat && !wheel);
            // Somebody else who holds the walker still (a room that is being built) also lets go himself.
            if (work.Rooted && !walker.Rooted) walker.Rooted = rooted = true;
            else if (!work.Rooted && rooted) walker.Rooted = rooted = false;
            tools.Tick(step);

            float height = walker.Position.y, climbed = height - lastHeight;
            lastHeight = height;
            // Set down somewhere else, or on the water: nothing to give with.
            float rise = boat || step <= 0f || Mathf.Abs(climbed) > 1f ? 0f : climbed / step;
            feel.Tick(step, boat ? 0f : body.Speed, walker.Stride, walker.Yaw, walker.Pitch, rise, free, work.Weight, walker.Grounded, work.Shown == Tools.Lantern);

            Transform eye = Play.Camera.transform;
            Nod(eye, step);
            HandPose pose = Pose(walker, eye, oars, step);
            if (wheel && work.Shown == null && !work.Busy) Wheel(ref pose, turn, car);
            // Seen from outside the car the camera is not the eye: a whole person sits there instead.
            bool outside = Play.Get<IWheel>()?.Outside ?? false;
            if (outside != unseen) body.gameObject.SetActive(!(unseen = outside));
            if (!outside) body.Follow(walker, eye, pose, step);
            if (pose.Item != null && meals.TryGetValue(pose.Item, out Meal laid)) laid.Place(eye, gripLeft, gripRight);
            Lights(walker, step);
        }

        /// <summary>The camera, set by the walker in every frame, gives a little with a hit and bends to low things.</summary>
        private void Nod(Transform eye, float step)
        {
            sinceHit += step;
            Deed deed = work.Acting;
            if (deed == null) return;
            float nod = HandFeel.Nod(sinceHit) * deed.Nod;
            float low = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, 1.4f, Play.Walker.Eye.y - thing.y));
            eye.position += Vector3.down * (deed.Bend * low * work.Toward);
            eye.rotation *= Quaternion.Euler(nod, 0f, nod * .3f);
        }

        private HandPose Pose(Explorer walker, Transform eye, bool oars, float step)
        {
            var pose = new HandPose { Item = work.Shown, Raised = work.Raised, Offset = feel.Offset, Turn = feel.Turn, Swing = feel.Swing };
            if (work.Shown == Tools.Rod && Play.Get<ILine>() is ILine line && line.Out)
            {
                pose.Bend = line.Bend;
                pose.Towards = line.Towards;
            }
            // "Knows the way home."
            if (work.Shown == "compass") pose.Towards = home;
            rowing = Mathf.MoveTowards(rowing, oars && rowLength > 0f && work.Shown == null && !work.Busy ? 1f : 0f, step * 3f);
            if (rowing > 0f)
            {
                pose.Raised = Mathf.Max(pose.Raised, rowing);
                pose.Act = Rows;
                pose.ActTime = walker.Stroke * rowLength;
                pose.ActWeight = 1f;
                return pose;
            }
            Deed deed = work.Acting;
            if (deed == null) return pose;
            pose.Act = deed.Actions;
            pose.LetGo = deed.Lets && work.Clip >= deed.Hits[deed.Hits.Length - 1];
            pose.ActTime = work.Clip;
            pose.ActWeight = work.Weight;
            Vector3 there = eye.InverseTransformPoint(thing), aim = HandFeel.Aim(there, deed.Meets, deed.Aims) * work.Toward;
            pose.Offset += there.normalized * aim.z;
            pose.Turn += new Vector3(aim.x, aim.y, 0f);
            return pose;
        }

        /// <summary>Both hands on the rim: the action runs from full left to full right, and the turn picks the moment.</summary>
        private void Wheel(ref HandPose pose, float turn, Quaternion car)
        {
            pose = new HandPose
            {
                Raised = 1f, Act = Drives, ActWeight = 1f, Held = car,
                ActTime = Mathf.Clamp01(turn * .5f + .5f) * driveLength,
            };
        }

        /// <summary>The lantern lights nine metres. Without it a little starlight stays round the walker at night.</summary>
        private void Lights(Explorer walker, float step)
        {
            light = Mathf.MoveTowards(light, Held == Tools.Lantern ? 1f : 0f, step / (HandWork.Down + HandWork.Up));
            // Put down for a moment, to pick something up, it goes on shining by the side.
            Vector3 at = (!unseen && work.Shown == Tools.Lantern && work.Raised > 0f ? body.Middle : Hip) - walker.Eye;
            flame = light <= 0f ? at : Vector3.Lerp(flame, at, 1f - Mathf.Exp(-14f * step));
            float dark = Mathf.Max(Atmosphere.Night, Play.Get<ICaves>()?.Depth ?? 0f), on = Mathf.SmoothStep(0f, 1f, light);
            if (on > 0f) Play.Lamps.Shine(walker.Eye + flame, Flame, reach, Mathf.Lerp(.5f, 1f, dark) * on, true);
            if (on < 1f && dark > .2f && !(Play.Get<ICabin>()?.Inside ?? false))
                Play.Lamps.Shine(walker.Eye + Vector3.up * .3f, Starlight, 6f, .1f * dark * (1f - on));
        }

        public override void Draw() => tools.Draw(Held, owned);

        public override void End()
        {
            if (rooted && Play.Walker != null) Play.Walker.Rooted = false;
            clothes?.Destroy();
            foreach (Meal meal in meals.Values) meal.Destroy();
        }
    }
}
