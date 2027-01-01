using UnityEngine;

namespace Wildbrush.Explore
{
    /// <summary>
    /// One thing in the hand. How it lies in the fist is taken once, from the pose in which it is held at rest;
    /// from then on it goes with the fist, so a blade follows its swing and a mug tilts when one drinks.
    /// The origin of every model is where the fist holds it.
    /// </summary>
    internal sealed class HeldThing
    {
        /// <summary>Degrees from straight ahead to where the fingers round a mug's handle point: there is the cup.</summary>
        private const float CupYaw = -46f;
        /// <summary>At rest an axe shows the side of its head, not its edge: turned so far round its haft from where it bites.</summary>
        private const float ShowsSide = -31f;
        /// <summary>A compass lies in the hand tipped towards the eye.</summary>
        private const float Tipped = -42f;
        /// <summary>It rests on the closed fingers, so that none of them lies over its face: from the fist, as the eye sees it.</summary>
        private static readonly Vector3 OnFingers = new Vector3(-.018f, .05f, -.012f);

        private readonly Transform holder;
        private readonly Bounds size;
        private readonly Carry how;
        private readonly Vector3 along, side;
        private readonly float length, butt;
        private readonly RodBow bow;
        private readonly Transform needle;
        private readonly Quaternion needleRests;
        private readonly Renderer[] bends;
        private MaterialPropertyBlock block;
        private Vector3 tip;
        private static readonly int BowFrom = Shader.PropertyToID("_BowFrom"), BowAlong = Shader.PropertyToID("_BowAlong"), BowBy = Shader.PropertyToID("_BowBy");
        private Quaternion inFist = Quaternion.identity;
        private float points;

        /// <summary>The arms' action that holds it, found once; -1 for none.</summary>
        public int Hold = -1;
        /// <summary>The action whose first frame tells how the thing lies in the fist.</summary>
        public int Lies;
        /// <summary>That action is run through this many seconds and then again; 0 keeps its first frame.</summary>
        public float Round;

        public HeldThing(Transform parent, string name, GameObject thing, Bounds size, Carry how)
        {
            holder = new GameObject("Held " + name).transform;
            holder.SetParent(parent, false);
            // Under a holder, so that whatever turn the file came with stays.
            thing.transform.SetParent(holder, false);
            holder.gameObject.SetActive(false);
            this.size = size;
            this.how = how;
            along = Longest(size, Vector3.zero, out length);
            butt = Vector3.Dot(size.center, along) - length / 2f;
            side = Longest(size, how == Carry.Dish ? Vector3.up : along, out _);
            if (how == Carry.Dial)
                foreach (Transform part in thing.GetComponentsInChildren<Transform>(true))
                    if (part.name.StartsWith("Needle")) needle = part;
            if (needle != null) needleRests = Quaternion.Inverse(holder.rotation) * needle.rotation;
            if (how != Carry.Rod) return;
            bow = new RodBow(butt + length);
            bends = thing.GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        /// <summary>
        /// The axis a thing reaches furthest along, towards the end that is further from its origin;
        /// <paramref name="but"/> is left out.
        /// </summary>
        public static Vector3 Longest(Bounds size, Vector3 but, out float length)
        {
            Vector3 best = Vector3.zero;
            float most = -1f;
            length = 0f;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(but[i]) > .5f) continue;
                float reach = size.size[i] + 2f * Mathf.Abs(size.center[i]);
                if (reach <= most) continue;
                most = reach;
                best = Vector3.zero;
                best[i] = size.center[i] < 0f ? -1f : 1f;
                length = size.size[i];
            }
            return best;
        }

        /// <summary>How much higher than the arms' action has it a thing is held to be seen, metres right, up and ahead.</summary>
        public Vector3 Lift => how == Carry.Hang ? new Vector3(-.03f, .17f, .17f) : how == Carry.Sheet ? new Vector3(0f, .06f, .02f)
            : how == Carry.Dial ? new Vector3(-.06f, .10f, .02f) : Vector3.zero;

        /// <summary>So long that it must be tipped away to be out of sight.</summary>
        public bool Long => how == Carry.Rod;

        public void Show(bool on)
        {
            if (!on) bow?.Still();
            if (holder.gameObject.activeSelf != on) holder.gameObject.SetActive(on);
        }

        /// <summary>The arms are in the pose that holds it at rest: remember how it lies in the fist.</summary>
        public void Take(Quaternion fist, Quaternion eye) => inFist = Quaternion.Inverse(fist) * AtRest(fist * Vector3.up, eye);

        private Quaternion AtRest(Vector3 up, Quaternion eye)
        {
            if (how == Carry.Dial) return Quaternion.AngleAxis(Tipped, eye * Vector3.right) * Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
            if (how == Carry.Upright)
            {
                // What is wider to one side of the fist, as a cup beside its handle, points along the fingers.
                Vector3 wide = Mathf.Abs(along.y) > .5f ? side : along;
                return Quaternion.Euler(0f, eye.eulerAngles.y + CupYaw, 0f) * Quaternion.Inverse(Quaternion.LookRotation(wide, Vector3.up));
            }
            if (how == Carry.Log) return Quaternion.LookRotation(Vector3.ProjectOnPlane(eye * Vector3.forward, up), up) * Quaternion.Inverse(Quaternion.LookRotation(side, along));
            Vector3 face = eye * (how == Carry.Haft ? new Vector3(-.24f, -.70f, .68f) : Vector3.down);
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(face, up), up) * Quaternion.Inverse(Quaternion.LookRotation(side, along));
        }

        /// <param name="fist">Where the fist is and how it is turned.</param>
        /// <param name="other">The other fist, for what both hold.</param>
        /// <param name="pose">How it hangs out of the plumb, and what bends the rod.</param>
        /// <param name="rest">1 while it is only held, 0 in a deed.</param>
        public void Place(Vector3 fist, Quaternion turn, Vector3 other, Transform eye, in HandPose pose, float rest, float step)
        {
            Quaternion lies = turn * inFist;
            switch (how)
            {
                case Carry.Hang:
                    lies = Quaternion.Euler(0f, eye.eulerAngles.y, 0f) * Quaternion.Euler(pose.Swing.x, 0f, pose.Swing.y);
                    // What was modelled standing on the ground, as a basket, hangs by its top.
                    holder.SetPositionAndRotation(fist - lies * new Vector3(0f, size.min.y > -.05f ? size.max.y - .015f : 0f, 0f), lies);
                    break;
                case Carry.Haft:
                    holder.SetPositionAndRotation(fist, lies * Quaternion.AngleAxis(ShowsSide * Mathf.SmoothStep(0f, 1f, rest), along));
                    break;
                case Carry.Log:
                    // In the palm near one end, the rest of it reaching inward, so that the hand is seen.
                    lies = turn * inFist;
                    float inward = Vector3.Dot(lies * along, eye.right) > 0f ? -1f : 1f;
                    holder.SetPositionAndRotation(fist - lies * (size.center - along * (inward * length * .36f)) + eye.forward * .06f, lies);
                    break;
                case Carry.Sheet:
                    Vector3 middle = (fist + other) * .5f + eye.up * .06f;
                    Vector3 face = (eye.position - middle).normalized;
                    lies = Quaternion.LookRotation(Vector3.ProjectOnPlane(eye.up, face), face);
                    holder.SetPositionAndRotation(middle - lies * size.center, lies);
                    break;
                case Carry.Dish:
                    // Level, whatever the fingers do, until it is close to the mouth.
                    float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, .24f, (fist - eye.position).magnitude));
                    lies = Quaternion.Euler(0f, eye.eulerAngles.y, 0f) * Quaternion.Euler(-24f * near, 0f, 0f) * Quaternion.Euler(0f, CupYaw, 0f)
                        * Quaternion.LookRotation(Vector3.back) * Quaternion.Inverse(Quaternion.LookRotation(side, Vector3.up));
                    // The fist has the rim, or the handle of a board.
                    float rim = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(size.size, side)) * .5f - .02f);
                    holder.SetPositionAndRotation(fist - lies * (size.center + side * rim), lies);
                    break;
                case Carry.Dial:
                    holder.SetPositionAndRotation(fist + eye.rotation * OnFingers, lies);
                    if (needle == null) break;
                    // Its red end lies ahead in the file. It swings a little behind the turning head.
                    Vector3 home = pose.Towards - eye.position;
                    float turned = Mathf.Atan2(home.x, home.z) * Mathf.Rad2Deg;
                    points = Mathf.LerpAngle(points, turned, 1f - Mathf.Exp(-5f * step));
                    needle.rotation = lies * Quaternion.Euler(0f, points - eye.eulerAngles.y, 0f) * needleRests;
                    break;
                default:
                    holder.SetPositionAndRotation(fist, lies);
                    break;
            }
            if (bow != null) Bow(pose, step);
        }

        /// <summary>The shader bends the rod's points (Model.shader), here is only told how far.</summary>
        private void Bow(in HandPose pose, float step)
        {
            Vector3 way = holder.rotation * along;
            // The rod is bowed by its own weight: its tip is as far down as its bounds go.
            Vector3 droops = size.center - along * Vector3.Dot(size.center, along);
            Vector3 straight = holder.TransformPoint(along * (butt + length) + droops * 2f);
            bow.Tick(step, way, straight, pose.Towards, pose.Bend);
            tip = bow.Tip(straight, way);
            block.SetVector(BowFrom, holder.position);
            block.SetVector(BowAlong, new Vector4(way.x, way.y, way.z, bow.Free));
            Vector3 by = bow.By;
            block.SetVector(BowBy, new Vector4(by.x, by.y, by.z, bow.Shorter));
            foreach (Renderer one in bends) one.SetPropertyBlock(block);
        }

        /// <summary>The middle of the thing: a lantern's flame.</summary>
        public Vector3 Middle => holder.TransformPoint(size.center);

        /// <summary>Its far end: the tip of the bent rod, the head of the axe.</summary>
        public Vector3 Tip => bow != null ? tip : holder.TransformPoint(along * (butt + length));
    }
}
