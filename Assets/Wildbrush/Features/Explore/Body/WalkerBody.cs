using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Explore
{
    /// <summary>
    /// The player's own arms and body at the walker: Idle, Walk, Run and Crouch from how the walker moves,
    /// blended softly, and what is held. The models are handed in; either may be missing.
    /// </summary>
    public sealed class WalkerBody : MonoBehaviour
    {
        private Transform arms, body, grip, armEye, bodyEye;
        private ActionMixer armActions, bodyActions;
        private readonly Dictionary<int, GameObject> items = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, Bounds> sizes = new Dictionary<int, Bounds>();
        private Vector3 armsAt, bodyAt, last;
        private Gait gait = new Gait { Idle = 1f };
        private float speed, raised = 1f, reached, reachFor;
        private string reachWord;
        private int shown;

        /// <summary>What is held: 0 empty hands, then as <see cref="Item"/> was told.</summary>
        public int Held { get; private set; }

        /// <summary>Held things by their models' names, lower case.</summary>
        public static readonly string[] Names = { "hands", "rod", "lantern", "axe", "mug" };
        private static readonly string[] Holds = { null, "holdrod", "holdlantern", null, "holdmug" };

        /// <param name="armsModel">Null to show none.</param>
        public void Make(GameObject armsModel, IReadOnlyDictionary<string, AnimationClip> armClips,
            GameObject bodyModel, IReadOnlyDictionary<string, AnimationClip> bodyClips)
        {
            if (armsModel != null)
            {
                arms = armsModel.transform;
                arms.SetParent(transform, false);
                armEye = Bone(arms, "Eye");
                // Without an eye bone: modelled from the ground or from the eye, told by where it sits.
                if (armEye == null && Height(armsModel) > 1f) armsAt = Vector3.down * Explorer.EyeHeight;
                armActions = new ActionMixer(armsModel, armClips);
                grip = Bone(arms, "GripR");
            }
            if (bodyModel != null)
            {
                body = bodyModel.transform;
                body.SetParent(transform, false);
                bodyEye = Bone(body, "Eye");
                // The eye sits over the walker's own spot: the chest does not fill a look down.
                if (bodyEye != null) bodyAt = Vector3.Scale(Quaternion.Inverse(body.rotation) * (bodyEye.position - body.position), new Vector3(-1, 0, -1));
                else bodyAt = new Vector3(0, 0, -.12f);
                bodyActions = new ActionMixer(bodyModel, bodyClips);
            }
        }

        private static float Height(GameObject model)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                if (r.enabled) return r.bounds.center.y - model.transform.position.y;
            return 0f;
        }

        private static Transform Bone(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                if (t.name == name) return t;
            return null;
        }

        /// <summary>The model for this hand (1 rod, 2 lantern, 3 axe, 4 mug) and its bounds round its own origin.</summary>
        public void Item(int which, GameObject item, Bounds size)
        {
            if (item == null) return;
            item.transform.SetParent(transform, false);
            item.SetActive(false);
            items[which] = item;
            sizes[which] = size;
        }

        public void Hold(int which) => Held = Mathf.Clamp(which, 0, Names.Length - 1);

        /// <summary>Use what is held, or reach out: cast, chop, warm the hands at a fire, else pick up.</summary>
        public void Reach(bool atFire)
        {
            reachWord = shown == 1 ? "castrod" : shown == 3 ? "chop" : atFire ? "warmhands" : "pickup";
            int action = armActions != null ? armActions.Find(reachWord) : -1;
            reachFor = action >= 0 ? (atFire && reachWord == "warmhands" ? 4f : armActions.Length(action)) : 1.6f;
            reached = 0f;
            armActions?.At(action, 0f);
            bodyActions?.At(bodyActions.Find(reachWord), 0f);
        }

        /// <summary>After the walker has moved; the eye's own place and turn are given.</summary>
        public void Follow(Explorer walker, Transform eye, float dt)
        {
            Vector3 feet = walker.Position;
            var step = new Vector2(feet.x - last.x, feet.z - last.z);
            // A walker set down elsewhere has not run there.
            float now = dt > 0f && step.magnitude < 1f ? step.magnitude / dt : 0f;
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-12f * dt));
            last = feet;
            gait = gait.Towards(Gait.Of(speed, walker.Ducking), 1f - Mathf.Exp(-8f * dt));
            reached = Mathf.Min(reached + dt, reachFor);

            // The old thing goes down before the new one comes up.
            raised = Mathf.MoveTowards(raised, shown == Held ? 1f : 0f, dt * 5f);
            if (shown != Held && raised <= 0f) shown = Held;
            foreach (var pair in items) pair.Value.SetActive(pair.Key == shown);

            if (arms != null)
            {
                Mix(armActions, Holds[shown], walker.Ducking);
                // The arms sway a little behind the bob of the eye.
                float sway = Mathf.Sin(walker.Stride) * .012f * Mathf.Clamp01(speed / Motion.WalkSpeed);
                Vector3 own = armsAt + new Vector3(sway, -(1f - raised) * .45f + Mathf.Abs(sway), 0f);
                arms.rotation = eye.rotation;
                // The model's eye bone, wherever its action has it, is at the camera.
                if (armEye != null) own -= Quaternion.Inverse(arms.rotation) * (armEye.position - arms.position);
                arms.position = eye.position + eye.rotation * own;
                if (items.TryGetValue(shown, out GameObject item)) Place(shown, item.transform, eye);
            }
            if (body != null)
            {
                var turn = Quaternion.Euler(0, walker.Yaw, 0);
                body.SetPositionAndRotation(feet + turn * bodyAt, turn);
                body.gameObject.SetActive(!walker.Seated);
                Mix(bodyActions, null, walker.Ducking);
            }
        }

        /// <summary>In the right fist: the rod and the axe along the grip, the lantern hanging, the mug upright.</summary>
        private void Place(int which, Transform item, Transform eye)
        {
            Bounds size = sizes[which];
            // Without hands to hold it, low on the right of the view.
            Vector3 at = grip != null ? grip.position : eye.position + eye.rotation * new Vector3(.2f, -.3f - (1f - raised) * .45f, .55f);
            Vector3 up = grip != null ? grip.up : eye.rotation * new Vector3(0f, 1f, .5f).normalized;
            if (which == 1 || which == 3)
            {
                // The long side of the model, from its origin at the butt.
                Vector3 e = size.size, c = size.center;
                Vector3 along = e.x > e.y && e.x > e.z ? Vector3.right * Mathf.Sign(c.x)
                    : e.z > e.y ? Vector3.forward * Mathf.Sign(c.z) : Vector3.up;
                float length = Mathf.Max(e.x, e.y, e.z);
                item.rotation = Quaternion.FromToRotation(along, up);
                item.position = at - up * (length * (which == 1 ? .08f : .2f));
            }
            else
            {
                item.rotation = Quaternion.Euler(0, eye.eulerAngles.y + (which == 4 ? 90f : 0f), 0);
                float hold = which == 2 ? size.max.y : size.center.y;
                item.position = at - Vector3.up * hold;
            }
        }

        private void Mix(ActionMixer actions, string held, float ducking)
        {
            if (actions == null) return;
            int idle = actions.Find("idle");
            if (held != null)
            {
                int own = actions.Find(held);
                if (own >= 0) idle = own;
            }
            int walk = actions.Find("walk"), run = actions.Find("run", "walk"), crouch = actions.Find("crouch", "idle");
            // Crouching goes down once and stays: it is scrubbed by how far the walker has ducked.
            actions.At(actions.Find("crouch"), ducking * actions.Length(actions.Find("crouch")));
            int reaching = reachWord != null && reached < reachFor ? actions.Find(reachWord) : -1;
            // In and out over a quarter of a second.
            float reach = reaching >= 0 ? Mathf.Clamp01(Mathf.Min(reached, reachFor - reached) * 4f) : 0f;
            actions.Set((idle, gait.Idle * (1f - reach)), (walk, gait.Walk * (1f - reach)), (run, gait.Run * (1f - reach)),
                (crouch, gait.Crouch * (1f - reach)), (reaching, reach));
        }

        private void OnDestroy()
        {
            armActions?.Dispose();
            bodyActions?.Dispose();
        }
    }
}
