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
        private Transform arms, body, grip;
        private ActionMixer armActions, bodyActions;
        private readonly Dictionary<int, GameObject> items = new Dictionary<int, GameObject>();
        private Vector3 armsAt, last;
        private Gait gait = new Gait { Idle = 1f };
        private float speed, raised = 1f, reaching;
        private int shown;

        /// <summary>What is held: 0 empty hands, then as <see cref="Item"/> was told.</summary>
        public int Held { get; private set; }

        /// <summary>Held things by the word their action may be named with.</summary>
        public static readonly string[] Names = { "hands", "rod", "lantern", "axe", "mug" };

        /// <param name="armsModel">Null to show none.</param>
        public void Make(GameObject armsModel, IReadOnlyDictionary<string, AnimationClip> armClips,
            GameObject bodyModel, IReadOnlyDictionary<string, AnimationClip> bodyClips)
        {
            if (armsModel != null)
            {
                arms = armsModel.transform;
                arms.SetParent(transform, false);
                // Modelled from the ground or from the eye: told by where it sits.
                if (Height(armsModel) > 1f) armsAt = Vector3.down * Explorer.EyeHeight;
                armActions = new ActionMixer(armsModel, armClips);
                grip = Hand(arms);
            }
            if (bodyModel != null)
            {
                body = bodyModel.transform;
                body.SetParent(transform, false);
                bodyActions = new ActionMixer(bodyModel, bodyClips);
            }
        }

        private static float Height(GameObject model)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                if (r.enabled) return r.bounds.center.y - model.transform.position.y;
            return 0f;
        }

        /// <summary>The right hand's bone, or null.</summary>
        private static Transform Hand(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("hand") && (n.EndsWith(".r") || n.EndsWith("_r") || n.Contains("right"))) return t;
            }
            return null;
        }

        /// <summary>The model for this hand (1 rod, 2 lantern, 3 axe, 4 mug).</summary>
        public void Item(int which, GameObject item)
        {
            if (item == null) return;
            item.transform.SetParent(grip != null ? grip : arms != null ? arms : transform, false);
            if (grip == null) item.transform.localPosition = new Vector3(.2f, -.3f, .6f) - armsAt;
            item.SetActive(false);
            items[which] = item;
        }

        public void Hold(int which) => Held = Mathf.Clamp(which, 0, Names.Length - 1);

        /// <summary>Reach out: picking up, or warming the hands.</summary>
        public void Reach() => reaching = 1.6f;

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
            reaching = Mathf.Max(0f, reaching - dt);

            // The old thing goes down before the new one comes up.
            raised = Mathf.MoveTowards(raised, shown == Held ? 1f : 0f, dt * 5f);
            if (shown != Held && raised <= 0f) shown = Held;
            foreach (var pair in items) pair.Value.SetActive(pair.Key == shown);

            if (arms != null)
            {
                // The bob is the eye's own; the arms sway a little behind it.
                float sway = Mathf.Sin(walker.Stride) * .012f * Mathf.Clamp01(speed / Motion.WalkSpeed);
                float reach = Mathf.Sin(Mathf.Clamp01(reaching / 1.6f) * Mathf.PI);
                Vector3 own = armsAt + new Vector3(sway, -(1f - raised) * .45f + Mathf.Abs(sway) - reach * .08f, reach * .16f);
                arms.SetPositionAndRotation(eye.position + eye.rotation * own, eye.rotation);
                Mix(armActions, shown > 0 ? Names[shown] : null);
            }
            if (body != null)
            {
                var turn = Quaternion.Euler(0, walker.Yaw, 0);
                body.SetPositionAndRotation(feet + turn * new Vector3(0, -walker.Ducking * .1f, -.12f), turn);
                body.gameObject.SetActive(!walker.Seated);
                Mix(bodyActions, null);
            }
        }

        private void Mix(ActionMixer actions, string held)
        {
            if (actions == null) return;
            int idle = actions.Find("idle");
            if (held != null)
            {
                int own = actions.Find(held);
                if (own >= 0) idle = own;
            }
            int walk = actions.Find("walk"), run = actions.Find("run", "walk"), crouch = actions.Find("crouch", "idle");
            float reach = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(reaching / 1.6f) * Mathf.PI) * 2f);
            int reachFor = actions.Find("warm", "pick", "reach");
            if (reachFor < 0) reach = 0f;
            actions.Set((idle, gait.Idle * (1f - reach)), (walk, gait.Walk * (1f - reach)), (run, gait.Run * (1f - reach)),
                (crouch, gait.Crouch * (1f - reach)), (reachFor, reach));
        }

        private void OnDestroy()
        {
            armActions?.Dispose();
            bodyActions?.Dispose();
        }
    }
}
