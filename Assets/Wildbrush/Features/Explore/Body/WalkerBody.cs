using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Explore
{
    /// <summary>
    /// The player's own arms and body at the walker. The body walks as the walker does and is seen when one
    /// looks down. Empty hands hang by it; for a deed or a thing in the hand they rise before the eye
    /// (<see cref="HandPose"/>). The models are handed in; either may be missing.
    /// </summary>
    public sealed class WalkerBody : MonoBehaviour
    {
        /// <summary>Where the hand goes when a thing is put away: down by so many metres, and tipped forward,
        /// or a long rod would still stand in the view.</summary>
        private const float SinkBy = .55f, SinkTurn = 38f, LongSinkBy = .95f, LongSinkTurn = 78f;
        /// <summary>From this look down on the body can be in view.</summary>
        private const float LooksDown = 8f;
        /// <summary>Empty hands come into view only when one looks down at oneself: from here on, all there at the second.</summary>
        private const float HandsFrom = 26f, HandsAll = 48f, FeetSinkBy = .32f;
        /// <summary>One walking loop is two steps: this much of <see cref="Explorer.Stride"/>.</summary>
        private const float TwoSteps = Mathf.PI * 2f;

        private Transform arms, body, gripRight, gripLeft, armEye, bodyEye;
        private ActionMixer armActions, bodyActions;
        private Renderer[] armsShown = Array.Empty<Renderer>(), bodyShown = Array.Empty<Renderer>();
        private readonly Dictionary<string, HeldThing> things = new Dictionary<string, HeldThing>(StringComparer.Ordinal);
        private HeldThing held;
        private string heldName;
        private Vector3 armsAt, bodyAt, last;
        private Gait gait = new Gait { Idle = 1f };
        private float speed, clock, sunk;
        private int armIdle = -1, armWalk = -1, armRun = -1, armCrouch = -1, act = -1, idle = -1, walk = -1, run = -1, crouch = -1;
        private string[] actOf;
        private readonly JointBlend blend = new JointBlend();
        private Transform[] joints = Array.Empty<Transform>();
        private Quaternion[] turns = Array.Empty<Quaternion>();
        private Vector3[] places = Array.Empty<Vector3>();
        private Transform view;
        private Vector3 viewAt;
        private int followed;

        /// <summary>Metres a second over the ground, softly.</summary>
        public float Speed => speed;
        /// <summary>The right fist, or where it would be.</summary>
        public Vector3 Fist { get; private set; }
        /// <summary>The far end of what is held (the tip of the rod), else the fist.</summary>
        public Vector3 Tip => held != null ? held.Tip : Fist;
        /// <summary>The middle of what is held (the flame of the lantern), else the fist.</summary>
        public Vector3 Middle => held != null ? held.Middle : Fist;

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
                armActions = new ActionMixer(armsModel, armClips, true);
                armIdle = armActions.Find("idle");
                armWalk = armActions.Find("walk", "idle");
                armRun = armActions.Find("run", "walk");
                joints = Array.FindAll(arms.GetComponentsInChildren<Transform>(), t => t != arms);
                turns = new Quaternion[joints.Length];
                places = new Vector3[joints.Length];
                armCrouch = armActions.Find("crouch");
                gripRight = Bone(arms, "GripR");
                gripLeft = Bone(arms, "GripL");
                armsShown = Shown(armsModel);
            }
            if (bodyModel != null)
            {
                body = bodyModel.transform;
                body.SetParent(transform, false);
                bodyEye = Bone(body, "Eye");
                // The eye sits over the walker's own spot: the chest does not fill a look down.
                if (bodyEye != null) bodyAt = Vector3.Scale(Quaternion.Inverse(body.rotation) * (bodyEye.position - body.position), new Vector3(-1, 0, -1));
                else bodyAt = new Vector3(0, 0, -.12f);
                bodyActions = new ActionMixer(bodyModel, bodyClips, true);
                idle = bodyActions.Find("idle");
                walk = bodyActions.Find("walk");
                run = bodyActions.Find("run", "walk");
                crouch = bodyActions.Find("crouch", "idle");
                bodyShown = Shown(bodyModel);
            }
        }

        private static Renderer[] Shown(GameObject model) => Array.FindAll(model.GetComponentsInChildren<Renderer>(), r => r.enabled);

        private static void Show(Renderer[] all, bool on)
        {
            foreach (Renderer one in all)
                if (one.enabled != on) one.enabled = on;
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

        /// <summary>A thing that can be held, by any name.</summary>
        /// <param name="size">Its bounds round its own origin.</param>
        /// <param name="holds">The arms' actions that hold it, in order of liking.</param>
        /// <param name="round">Only this many seconds of that action, again and again; 0 its first frame.
        /// Below zero all of it.</param>
        public void Item(string name, GameObject item, Bounds size, Carry how, string[] holds, float round = -1f)
        {
            if (item == null) return;
            int hold = armActions != null ? armActions.Find(holds) : -1;
            // Which way a blade faces in the fist is read from its swing, not from how it is carried between two.
            int lies = how == Carry.Haft && armActions != null && holds.Length > 1 ? armActions.Find(holds[1], holds[holds.Length - 1]) : -1;
            things[name] = new HeldThing(transform, name, item, size, how)
            {
                Lies = lies < 0 ? (hold < 0 ? armIdle : hold) : lies,
                Hold = hold < 0 ? armIdle : hold,
                Round = round < 0f && armActions != null ? armActions.Length(hold < 0 ? armIdle : hold) : Mathf.Max(0f, round)
            };
        }

        public bool Has(string name) => name != null && things.ContainsKey(name);

        /// <summary>After the walker has moved; the eye's own place and turn are given.</summary>
        public void Follow(Explorer walker, Transform eye, in HandPose pose, float dt)
        {
            clock += dt;
            Vector3 feet = walker.Position;
            var step = new Vector2(feet.x - last.x, feet.z - last.z);
            // A walker set down elsewhere has not run there.
            float now = dt > 0f && step.magnitude < 1f ? step.magnitude / dt : 0f;
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-12f * dt));
            last = feet;
            gait = gait.Towards(Gait.Of(speed, Mathf.Max(walker.Ducking, walker.Creeping)).Creeping(speed), 1f - Mathf.Exp(-8f * dt));
            Legs(walker, feet);
            Arms(walker, eye, pose, dt);
            view = eye;
            viewAt = eye.position;
            followed = Time.frameCount;
        }

        /// <summary>A camera that has flown off without the walker (a photo, a tour) sees no arms in the air.</summary>
        private void LateUpdate()
        {
            if (view == null || followed == Time.frameCount || (view.position - viewAt).sqrMagnitude < .01f) return;
            Show(armsShown, false);
            Show(bodyShown, false);
            held?.Show(false);
        }

        private static float Within(float time, float length) => length > 0f ? Mathf.Repeat(time, length) : 0f;

        private void Legs(Explorer walker, Vector3 feet)
        {
            if (body == null) return;
            bool seen = !walker.Seated && walker.Rowing == 0 && walker.Pitch > LooksDown;
            Show(bodyShown, seen);
            if (!seen) return;
            var turn = Quaternion.Euler(0, walker.Yaw, 0);
            body.SetPositionAndRotation(feet + turn * bodyAt, turn);
            // The feet meet the ground when the eye is lowest.
            float step = Within(walker.Stride, TwoSteps) / TwoSteps;
            bodyActions.At(idle, Within(clock, bodyActions.Length(idle)));
            bodyActions.At(walk, step * bodyActions.Length(walk));
            if (run != walk) bodyActions.At(run, step * bodyActions.Length(run));
            // Crouching goes down once and stays: it is scrubbed by how far the walker has ducked.
            if (crouch != idle) bodyActions.At(crouch, Mathf.Max(walker.Ducking, walker.Creeping) * bodyActions.Length(crouch));
            bodyActions.Weigh(idle, gait.Idle);
            bodyActions.Weigh(walk, gait.Walk);
            bodyActions.Weigh(run, gait.Run);
            bodyActions.Weigh(crouch, gait.Crouch);
            bodyActions.Pose();
            // On bent knees one leans forward: the eye stays over its spot, and the knees come into view.
            if (bodyEye == null) return;
            Vector3 off = feet - bodyEye.position;
            body.position += new Vector3(off.x, 0f, off.z) * gait.Crouch;
        }

        private void Arms(Explorer walker, Transform eye, in HandPose pose, float dt)
        {
            if (pose.Item != heldName)
            {
                held?.Show(false);
                heldName = pose.Item;
                held = null;
                if (heldName != null && things.TryGetValue(heldName, out held))
                {
                    Rest(eye);
                    sunk = 1f;
                }
            }
            float raised = Mathf.SmoothStep(0f, 1f, pose.Raised);
            held?.Show(raised > 0f);
            sunk = Mathf.MoveTowards(sunk, held != null ? 1f : 0f, dt * 4f);

            Quaternion level = Quaternion.Euler(0f, walker.Yaw, 0f), before = eye.rotation * Quaternion.Euler(pose.Turn);
            Vector3 at = eye.position + eye.rotation * (pose.Offset + (held != null ? held.Lift * (1f - Mathf.Clamp01(pose.ActWeight)) : Vector3.zero));
            // Running, the fists pump up into the corners of the view.
            float pumps = walker.Seated || walker.Rowing > 0 ? 0f : gait.Run;
            bool seen = raised > 0f || pumps > .1f || !walker.Seated && walker.Rowing == 0 && walker.Pitch > HandsFrom;
            Show(armsShown, seen);
            if (arms == null || gripRight == null)
            {
                // Without hands to hold it, low on the right of the view.
                Fist = at + before * new Vector3(.2f, -.3f - (1f - raised) * .45f, .55f);
                held?.Place(Fist, before, Fist, eye, pose, 1f, dt);
            }
            if (arms == null || !seen)
            {
                blend.Reset();
                return;
            }

            // By the body the arms walk with it; before the eye they hold, or do.
            float doing = Mathf.SmoothStep(0f, 1f, pose.ActWeight) * raised, holding = held != null ? raised - doing : 0f;
            if (pose.Act != actOf)
            {
                actOf = pose.Act;
                act = actOf != null ? armActions.Find(actOf) : -1;
            }
            if (act < 0) doing = 0f;
            float step = Within(walker.Stride, TwoSteps) / TwoSteps;
            if (armIdle != act) armActions.At(armIdle, Within(clock, armActions.Length(armIdle)));
            if (armWalk != act) armActions.At(armWalk, step * armActions.Length(armWalk));
            if (armRun != act && armRun != armWalk) armActions.At(armRun, step * armActions.Length(armRun));
            if (held != null && (held.Hold != act || doing <= 0f)) armActions.At(held.Hold, Within(clock, held.Round));
            if (doing > 0f) armActions.At(act, Within(pose.ActTime, armActions.Length(act) + .001f));
            float hanging = 1f - doing - holding, low = armCrouch < 0 ? 0f : gait.Crouch;
            if (low > 0f && armCrouch != act) armActions.At(armCrouch, armActions.Length(armCrouch));
            // Standing, walking and running each have their own arms.
            float upright = gait.Idle + gait.Walk + gait.Run, share = hanging * (1f - low);
            if (upright > 0f)
            {
                armActions.Weigh(armIdle, share * gait.Idle / upright);
                armActions.Weigh(armWalk, share * gait.Walk / upright);
                armActions.Weigh(armRun, share * gait.Run / upright);
            }
            else armActions.Weigh(armIdle, share);
            armActions.Weigh(armCrouch, hanging * low);
            if (held != null) armActions.Weigh(held.Hold, holding);
            armActions.Weigh(act, doing);
            armActions.Pose();
            Smooth(dt);

            // The model's eye bone, wherever its action has it, goes to the camera, or over the walker's feet.
            bool rod = held != null && held.Long;
            // Empty hands hang below the view and come up as one looks down.
            float shows = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HandsFrom, HandsAll, walker.Pitch)), pumps);
            float hidden = Mathf.Max(sunk, 1f - shows);
            float down = (1f - raised) * sunk;
            Quaternion sink = Quaternion.Euler(down * (rod ? LongSinkTurn : SinkTurn), 0f, 0f);
            arms.rotation = Quaternion.Slerp(level, before, raised) * sink;
            // Looking at one's own feet they hang lower, or the sleeves would fill half the picture.
            float feet = Mathf.SmoothStep(0f, FeetSinkBy, Mathf.InverseLerp(HandsAll + 8f, 82f, walker.Pitch));
            Vector3 hangs = walker.Position + Vector3.up * (Explorer.EyeHeight - walker.Lower - (1f - raised) * Mathf.Max(hidden * (rod ? LongSinkBy : SinkBy), feet));
            if (walker.Seated || walker.Rowing > 0) hangs = eye.position + Vector3.down * ((rod ? LongSinkBy : SinkBy) * (1f - raised));
            Vector3 pivot = Vector3.Lerp(hangs, at, raised);
            arms.position = armEye != null ? pivot + arms.position - armEye.position : pivot + arms.rotation * armsAt;
            if (gripRight == null) return;
            Fist = gripRight.position;
            held?.Place(Fist, gripRight.rotation, gripLeft != null ? gripLeft.position : Fist, eye, pose, 1f - doing, dt);
        }

        /// <summary>From the pose the arms are really in to the one now asked for, without a jump.</summary>
        private void Smooth(float dt)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                turns[i] = joints[i].localRotation;
                places[i] = Vector3.Scale(joints[i].localPosition, joints[i].parent.lossyScale); // in metres
            }
            blend.Apply(dt, turns, places);
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i].localRotation = turns[i];
                Vector3 by = joints[i].parent.lossyScale;
                joints[i].localPosition = new Vector3(places[i].x / by.x, places[i].y / by.y, places[i].z / by.z);
            }
        }

        /// <summary>For one moment the arms only hold the new thing, to see how it lies in the fist.</summary>
        private void Rest(Transform eye)
        {
            if (arms == null || gripRight == null)
            {
                held.Take(eye.rotation, eye.rotation);
                return;
            }
            arms.rotation = eye.rotation;
            armActions.At(held.Lies, 0f);
            armActions.Weigh(held.Lies, 1f);
            armActions.Pose();
            held.Take(gripRight.rotation, eye.rotation);
        }

        private void OnDestroy()
        {
            armActions?.Dispose();
            bodyActions?.Dispose();
        }

        // ---- the proof spot: a few things by number and one deed at a time, without any rules ----

        /// <summary>Held things by their models' names, lower case.</summary>
        public static readonly string[] Names = { "hands", "rod", "lantern", "axe", "mug" };
        private static readonly Carry[] Carries = { Carry.Upright, Carry.Rod, Carry.Hang, Carry.Haft, Carry.Upright };
        private static readonly string[][] Holds =
            { null, new[] { "holdrod" }, new[] { "holdlantern" }, new[] { "holdaxe", "chop" }, new[] { "holdmug" } };

        private HandPose simple;
        private float reachFor;

        /// <summary>What is held: 0 empty hands, then as in <see cref="Names"/>.</summary>
        public int Held { get; private set; }

        /// <summary>The model for this hand (1 rod, 2 lantern, 3 axe, 4 mug) and its bounds round its own origin.</summary>
        public void Item(int which, GameObject item, Bounds size) =>
            Item(Names[which], item, size, Carries[which], Holds[which], which == 3 ? 0f : -1f);

        public void Hold(int which) => Held = Mathf.Clamp(which, 0, Names.Length - 1);

        /// <summary>Use what is held, or reach out: cast, chop, warm the hands at a fire, else pick up.</summary>
        public void Reach(bool atFire)
        {
            if (armActions == null) return;
            string word = Held == 1 ? "castrod" : Held == 3 ? "chop" : atFire ? "warmhands" : "pickup";
            simple.Act = new[] { word };
            simple.ActTime = 0f;
            reachFor = word == "warmhands" ? 4f : armActions.Length(armActions.Find(word));
        }

        /// <summary><see cref="Follow(Explorer,Transform,in HandPose,float)"/> with what <see cref="Hold"/> and <see cref="Reach"/> asked for.</summary>
        public void Follow(Explorer walker, Transform eye, float dt)
        {
            string wanted = Held > 0 ? Names[Held] : null;
            simple.ActTime += dt;
            bool acts = simple.ActTime < reachFor;
            // The old thing goes down before the new one comes up.
            bool up = simple.Item == wanted && (wanted != null || acts);
            simple.Raised = Mathf.MoveTowards(simple.Raised, up ? 1f : 0f, dt * 5f);
            if (simple.Raised <= 0f) simple.Item = wanted;
            simple.ActWeight = Mathf.MoveTowards(simple.ActWeight, acts ? 1f : 0f, dt * 5f);
            Follow(walker, eye, simple, dt);
        }
    }
}
