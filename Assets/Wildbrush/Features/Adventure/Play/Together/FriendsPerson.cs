using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Wildbrush.Scenery;
using Sums = Wildbrush.Adventure.Play.FriendsPersonSums;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// One friend's body: one of the four persons (Resources/People, Humanoid), loaded only when somebody is that
    /// person, or the owner's own (a humanoid prefab Resources/OwnPerson, not in the repo) in place of the first.
    /// A soft shade lies under it, as under the trees.
    /// </summary>
    internal sealed partial class FriendsPerson
    {
        private const string Folder = "People/", Own = "OwnPerson";
        /// <summary>A body whose head or chest is nearer to the eye than this is not drawn: one would look into it.</summary>
        private const float Inside = .6f;
        // Away from the sun, along the ground, as Scenery/ShadeMesh.cs casts its blobs.
        private static readonly Vector3 Away = new Vector3(.95f, 0f, -.31f);

        private readonly GameObject root;
        private readonly Animator animator;
        private PlayableGraph graph;
        private readonly AnimationMixerPlayable moves;
        private readonly AnimationLayerMixerPlayable layers;
        /// <summary>What the right arm does over the body: carry the tool, or eat or drink while sitting.</summary>
        private readonly AnimationMixerPlayable arm;
        private readonly AnimationClipPlayable eats, drinks;
        private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Sums.Moves.Length];
        private readonly float[] lengths = new float[Sums.Moves.Length], weights = new float[Sums.Moves.Length];
        private readonly Renderer near, far;
        private readonly Renderer[] renderers;
        private readonly GameObject shade;
        private readonly Mesh shadeMesh;
        private readonly List<Mesh> dyedMeshes = new List<Mesh>();
        private readonly Vector3[] corners = new Vector3[4];
        private readonly int person;
        private readonly float size;
        private Vector3 last;
        private float speed, phase, time, deedTime, carry;
        /// <summary>The eye is in the body: nothing of it is drawn now.</summary>
        public bool Hidden { get; private set; }
        private string deed = "";
        private bool placed;

        /// <summary>Null when the model cannot be had: the friend stays a lantern.</summary>
        public static FriendsPerson Make(int person, int seat, bool again, Transform parent, Kit kit)
        {
            string path = Folder + Sums.People[person];
            var found = new AnimationClip[Sums.Moves.Length];
            AnimationClip carried = null;
            foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(path))
            {
                string name = ModelNames.Action(clip.name);
                if (name == "Carry") carried = clip;
                for (int i = 0; i < found.Length; i++)
                    if (name == Sums.Moves[i]) found[i] = clip;
            }
            if (carried == null || Array.IndexOf(found, null) >= 0) return Missing("its movements");

            GameObject source = person == 0 ? Resources.Load<GameObject>(Own) : null;
            bool own = source != null && source.TryGetComponent(out Animator its) && its.avatar != null && its.avatar.isHuman;
            if (!own) source = Resources.Load<GameObject>(FineModels.Path("People", Sums.People[person]));
            if (source == null || !source.TryGetComponent(out Animator a) || a.avatar == null || !a.avatar.isHuman)
                return Missing("a humanoid avatar");
            var made = UnityEngine.Object.Instantiate(source, parent, false);
            return new FriendsPerson(made, own, person, again ? Sums.Spare[seat] : null, found, carried, parent, kit);
        }

        private static FriendsPerson Missing(string what)
        {
            Debug.LogWarning($"friend's body without {what}: the lantern instead");
            return null;
        }

        private FriendsPerson(GameObject made, bool own, int who, string jacket, AnimationClip[] found, AnimationClip carried,
            Transform parent, Kit kit)
        {
            root = made;
            person = who;
            size = own ? 1f : Sums.Sizes[who];
            root.transform.localScale *= size;
            renderers = root.GetComponentsInChildren<Renderer>(true);
            shadeMesh = new Mesh();
            shadeMesh.MarkDynamic();
            shadeMesh.vertices = corners;
            shadeMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            shadeMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            shade = Kit.Show(parent, "Friend shade", shadeMesh, kit.Shade);
            animator = root.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (root.TryGetComponent(out LODGroup group)) UnityEngine.Object.Destroy(group);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (own) continue; // an own person keeps its materials
                renderer.receiveShadows = false;
                var skin = renderer as SkinnedMeshRenderer;
                if (skin == null) continue;
                var materials = new Material[skin.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = Models.Material("Solid");
                skin.sharedMaterials = materials;
                if (jacket != null)
                {
                    Mesh original = skin.sharedMesh;
                    Mesh dyed = Dyed(original, jacket);
                    // Only our own copy may be destroyed; never the original from Resources.
                    if (dyed != original) dyedMeshes.Add(dyed);
                    skin.sharedMesh = dyed;
                }
                if (renderer.name.EndsWith("LOD1", StringComparison.Ordinal)) far = renderer;
                else near = renderer;
                if (who == Hiker) Flatten(skin);
            }

            graph = PlayableGraph.Create("friend");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            moves = AnimationMixerPlayable.Create(graph, found.Length);
            for (int i = 0; i < found.Length; i++)
            {
                clips[i] = AnimationClipPlayable.Create(graph, found[i]);
                lengths[i] = found[i].length;
                graph.Connect(clips[i], 0, moves, i);
            }
            // The right arm alone carries the tool, over whatever the body does.
            var mask = new AvatarMask();
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.RightFingers);
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(moves, 0, layers, 0);
            arm = AnimationMixerPlayable.Create(graph, 3);
            eats = AnimationClipPlayable.Create(graph, found[Sums.Eat]);
            drinks = AnimationClipPlayable.Create(graph, found[Sums.Drink]);
            graph.Connect(AnimationClipPlayable.Create(graph, carried), 0, arm, 0);
            graph.Connect(eats, 0, arm, 1);
            graph.Connect(drinks, 0, arm, 2);
            arm.SetInputWeight(0, 1f);
            graph.Connect(arm, 0, layers, 1);
            layers.SetInputWeight(0, 1f);
            layers.SetLayerMaskFromAvatarMask(1, mask);
            AnimationPlayableOutput.Create(graph, "friend", animator).SetSourcePlayable(layers);
            weights[Sums.Stand] = 1f;
        }

        private const int Hiker = 0;
        /// <summary>The Hiker's meshes as they are, and with the backpack pressed into the back for a seat.</summary>
        private readonly List<(SkinnedMeshRenderer skin, Mesh worn, Mesh off)> packs = new List<(SkinnedMeshRenderer, Mesh, Mesh)>(2);
        private bool sat, packOff;

        /// <summary>
        /// The pack is one surface with the body, so nothing is cut out: what stands out behind the back (the
        /// same box tools/models/people/build.py paints as pack) comes in to it. Only before the first movement,
        /// while the bones still stand as the mesh was bound.
        /// </summary>
        private void Flatten(SkinnedMeshRenderer skin)
        {
            const float back = -.07f, hood = -.02f;
            Mesh worn = skin.sharedMesh;
            if (!worn.isReadable || skin.bones.Length == 0 || skin.bones[0] == null) return;
            Matrix4x4 stands = root.transform.worldToLocalMatrix * skin.bones[0].localToWorldMatrix * worn.bindposes[0], into = stands.inverse;
            Vector3[] points = worn.vertices, normals = worn.normals;
            Vector3 flat = into.MultiplyVector(Vector3.back).normalized;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 at = stands.MultiplyPoint3x4(points[i]);
                if (at.z >= back || at.y < .95f || at.y > 1.9f || Mathf.Abs(at.x) > .3f) continue;
                // Above the shoulders there is only the hood to hide in.
                at.z = at.y > 1.52f ? hood : back;
                points[i] = into.MultiplyPoint3x4(at);
                if (i < normals.Length) normals[i] = flat;
            }
            Mesh off = UnityEngine.Object.Instantiate(worn);
            off.vertices = points;
            off.normals = normals;
            dyedMeshes.Add(off);
            packs.Add((skin, worn, off));
        }

        private void Pack(bool off)
        {
            if (off == packOff) return;
            packOff = off;
            foreach ((SkinnedMeshRenderer skin, Mesh worn, Mesh without) in packs) skin.sharedMesh = off ? without : worn;
        }

        /// <summary>A copy of the mesh with another jacket or shirt: UV.x names the dyed part, UV.y its shade.</summary>
        private static Mesh Dyed(Mesh mesh, string jacket)
        {
            if (!mesh.isReadable) return mesh;
            var copy = UnityEngine.Object.Instantiate(mesh);
            Color[] colours = copy.colors;
            Vector2[] parts = copy.uv;
            if (colours.Length != parts.Length) return copy;
            ColorUtility.TryParseHtmlString(jacket, out Color dyed);
            for (int i = 0; i < colours.Length; i++)
            {
                if (Mathf.RoundToInt(parts[i].x) != 1) continue;
                Color dye = dyed.linear * parts[i].y;
                colours[i] = new Color(dye.r, dye.g, dye.b, colours[i].a);
            }
            copy.colors = colours;
            return copy;
        }

        public void Show(bool on)
        {
            root.SetActive(on);
            shade.SetActive(on);
            if (!on) placed = false;
        }

        /// <summary>One frame: where the friend's feet are, what they do, and how far off they are seen.</summary>
        public void Place(Vector3 at, float yaw, float pitch, TogetherFlags flags, string doing, string held,
            Vector3 eye, float step, Func<float, float, float> ground)
        {
            // Sat in the car last frame or not: Seat comes after this, every frame one rides.
            Pack(sat);
            sat = false;
            float distance = Vector3.Distance(eye, at);
            bool asleep = (flags & TogetherFlags.Asleep) != 0, boat = (flags & TogetherFlags.Boat) != 0;
            bool sits = (flags & TogetherFlags.Sitting) != 0 || boat;
            Vector3 gone = placed ? at - last : Vector3.zero;
            gone.y = 0f;
            if (gone.sqrMagnitude > 25f || sits || asleep) gone = Vector3.zero; // through a door, or carried along
            last = at;
            placed = true;
            float now = step > 0f ? gone.magnitude / step : 0f;
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-8f * step));
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            float back = Vector3.Dot(gone, turn * Vector3.forward) < -.5f * gone.magnitude ? -1f : 1f;
            phase = Mathf.Repeat(phase + back * gone.magnitude / Sums.Stride(person, speed, lengths[Sums.Walk], lengths[Sums.Run]), 1f);
            time += step;
            if (doing != deed)
            {
                deed = doing;
                deedTime = 0f;
            }
            else deedTime += step;

            int resting = Sums.Resting(flags, doing, held);
            float going = sits || asleep ? 0f : Sums.Going(speed), running = Sums.Running(speed);
            float ease = step * 6f, sum = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                float wanted = i == resting ? 1f - going : 0f;
                if (i == Sums.Walk) wanted = going * (1f - running);
                if (i == Sums.Run) wanted = going * running;
                weights[i] = Mathf.MoveTowards(weights[i], wanted, ease);
                sum += weights[i];
            }
            var (move, rate, loops) = Sums.Deed(doing);
            for (int i = 0; i < weights.Length; i++)
            {
                moves.SetInputWeight(i, sum > 0f ? weights[i] / sum : 0f);
                float t = i == Sums.Walk || i == Sums.Run ? phase * lengths[i]
                    : asleep ? i == Sums.Sleep ? Mathf.Repeat(time, lengths[i]) : 0f
                    : i == move ? loops ? Mathf.Repeat(deedTime * rate, lengths[i]) : Mathf.Min(deedTime * rate, doing == "pet" ? 1.02f : lengths[i])
                    : Mathf.Repeat(time, lengths[i]);
                clips[i].SetTime(t);
            }
            bool mouth = move == Sums.Eat || move == Sums.Drink, seated = sits && mouth;
            bool tool = held.Length > 0 && held != Tools.Lantern && move != Sums.Chop && move != Sums.Fish
                && !mouth && move != Sums.Knock && !asleep;
            // Sitting, the legs stay as they are and the right arm alone eats or drinks.
            arm.SetInputWeight(0, seated ? 0f : 1f);
            arm.SetInputWeight(1, seated && move == Sums.Eat ? 1f : 0f);
            arm.SetInputWeight(2, seated && move == Sums.Drink ? 1f : 0f);
            eats.SetTime(Mathf.Min(deedTime * rate, lengths[Sums.Eat]));
            drinks.SetTime(Mathf.Min(deedTime * rate, lengths[Sums.Drink]));
            carry = Mathf.MoveTowards(carry, seated ? 1f : tool ? 1f - .15f * (1f - going) : 0f, ease);
            layers.SetInputWeight(1, carry);

            // Lying on the back: a sleeper's position is where the head rests, the feet lie the way they face.
            Vector3 place = asleep ? at + turn * Vector3.forward * (1.62f * size) + Vector3.up * .1f
                : boat ? at - turn * Vector3.forward * .6f - Vector3.up * .2f
                : at;
            root.transform.SetPositionAndRotation(place, asleep ? turn * Quaternion.Euler(-90f, 0f, 0f) : turn);
            graph.Evaluate(0f);

            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            Hidden = head != null && (head.position - eye).sqrMagnitude < Inside * Inside
                || chest != null && (chest.position - eye).sqrMagnitude < Inside * Inside;
            foreach (Renderer renderer in renderers)
                renderer.enabled = !Hidden && (renderer != near || distance <= Sums.Far) && (renderer != far || distance > Sums.Far);
            Shade(at, !Hidden && !asleep && !boat, ground);
            if (asleep) return;
            if (mouth && head != null) OffTheFace(head.position);
            if (head != null) head.rotation = Quaternion.AngleAxis(Mathf.Clamp(pitch, -35f, 35f), root.transform.right) * head.rotation;
            if (!sits && distance <= 30f) Stand(at, ground);
        }

        /// <summary>After <see cref="Place"/>, sitting: the hips come down on this cushion, leaning as the car does.</summary>
        public void Seat(in Sitter sits, Vector3 eye)
        {
            Vector3 cushion = sits.Cushion;
            Quaternion lean = sits.Turn;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;
            sat = true;
            Pack(true);
            root.transform.rotation = lean;
            root.transform.position += cushion + lean * Vector3.up * (.09f * size) - hips.position;
            shade.SetActive(false);
            // The sitting clip is made for a chair higher than these seats: feet up onto the floor, and the driver's hands to the wheel.
            Set(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, sits.FootL);
            Set(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, sits.FootR);
            if (sits.Drives)
            {
                Set(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, sits.HandL);
                Set(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, sits.HandR);
            }
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Hidden = head != null && (head.position - eye).sqrMagnitude < Inside * Inside * .5f;
            float distance = Vector3.Distance(eye, cushion);
            foreach (Renderer renderer in renderers)
                renderer.enabled = !Hidden && (renderer != near || distance <= Sums.Far) && (renderer != far || distance > Sums.Far);
        }

        private void Set(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, Vector3 to)
        {
            Transform last = animator.GetBoneTransform(end);
            if (last != null) Reach(upper, lower, last, to);
        }

        /// <summary>Their arms are not ours: whatever the clip does on this body, the fist stays before the face.</summary>
        private void OffTheFace(Vector3 head)
        {
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) return;
            // The head bone sits at the top of the neck; the skull's middle is above it.
            Vector3 grip = Grip(true), kept = Sums.KeptOff(grip, head + Vector3.up * (.08f * size), .15f * size, Turn * Vector3.forward);
            if (kept != grip) Reach(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, hand, hand.position + (kept - grip));
        }

        /// <summary>The soft shade on the ground, cast a little away from the sun; on a floor it lies at the feet.</summary>
        private void Shade(Vector3 at, bool shown, Func<float, float, float> ground)
        {
            shade.SetActive(shown);
            if (!shown) return;
            bool land = Mathf.Abs(ground(at.x, at.z) - at.y) <= .25f;
            const float radius = .42f;
            Vector3 along = Away * (radius * 1.5f), across = new Vector3(-Away.z, 0f, Away.x) * radius;
            Vector3 centre = at + Away * (radius * .7f);
            for (int i = 0; i < 4; i++)
            {
                float u = i == 2 || i == 3 ? 1f : -1f, v = i == 1 || i == 2 ? 1f : -1f;
                Vector3 p = centre + along * u + across * v;
                p.y = land ? ground(p.x, p.z) + .1f : at.y + .02f;
                corners[i] = p;
            }
            shadeMesh.vertices = corners;
            shadeMesh.RecalculateBounds();
        }

        /// <summary>Feet on the slope. Not on floors and decks, where the ground below says nothing.</summary>
        private void Stand(Vector3 at, Func<float, float, float> ground)
        {
            if (Mathf.Abs(ground(at.x, at.z) - at.y) > .25f) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftFoot), right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || left == null || right == null) return;
            Vector3 l = left.position, r = right.position;
            float up = Mathf.Clamp(ground(l.x, l.z) - at.y, -.3f, .3f), down = Mathf.Clamp(ground(r.x, r.z) - at.y, -.3f, .3f);
            hips.position += Vector3.up * Mathf.Min(0f, Mathf.Min(up, down));
            Reach(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, left, l + Vector3.up * up);
            Reach(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, right, r + Vector3.up * down);
        }

        /// <summary>A leg or an arm bent and turned so that its end comes to the target.</summary>
        private void Reach(HumanBodyBones upperBone, HumanBodyBones lowerBone, Transform foot, Vector3 target)
        {
            Transform upper = animator.GetBoneTransform(upperBone), lower = animator.GetBoneTransform(lowerBone);
            if (upper == null || lower == null) return;
            Quaternion flat = foot.rotation;
            Vector3 thigh = upper.position - lower.position, shin = foot.position - lower.position;
            float a = thigh.magnitude, b = shin.magnitude;
            if (a < .01f || b < .01f) return;
            float far = Mathf.Clamp((target - upper.position).magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            float wanted = Mathf.Acos(Mathf.Clamp((a * a + b * b - far * far) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 axis = Vector3.Cross(thigh, shin);
            if (axis.sqrMagnitude < 1e-8f) axis = -root.transform.right;
            lower.rotation = Quaternion.AngleAxis(wanted - Vector3.Angle(thigh, shin), axis.normalized) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(foot.position - upper.position, target - upper.position) * upper.rotation;
            foot.rotation = flat;
        }

        public Quaternion Turn => root.transform.rotation;

        /// <summary>The hand is at the mouth or on a door: whatever else it held is put away for it.</summary>
        public bool Stows(string held)
        {
            int move = Sums.Deed(deed).Move;
            return held != "mug" && (move == Sums.Eat || move == Sums.Drink || move == Sums.Knock);
        }

        /// <summary>The middle of a fist.</summary>
        public Vector3 Grip(bool right)
        {
            Transform finger = animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            if (finger != null) return finger.position;
            Transform hand = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Transform arm = animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            if (hand == null || arm == null) return root.transform.position + Vector3.up;
            return hand.position + (hand.position - arm.position).normalized * .08f;
        }

        /// <summary>
        /// The tool in the hand. A tool's haft runs up its own Y; which way its head points is read from where
        /// its box hangs over to one side.
        /// </summary>
        public void Hold(Transform tool, Bounds box, string held)
        {
            int move = Sums.Deed(deed).Move;
            bool both = move == Sums.Chop || move == Sums.Fish || deed.Length == 0 && held == "rod";
            bool hafted = held == "axe" || held == "pick", rod = held == "rod";
            Vector3 way, edge, at = Grip(true);
            float grip;
            if (both)
            {
                Vector3 low = Grip(false);
                way = (at - low).normalized;
                at = low;
                grip = box.min.y + (rod ? .12f : .03f);
                edge = Turn * new Vector3(-1f, -.5f, .1f);
            }
            else
            {
                way = Turn * (hafted ? new Vector3(0f, -.1f, 1f) : rod ? new Vector3(0f, .5f, 1f) : Vector3.up).normalized;
                grip = hafted ? box.max.y - .14f : rod ? box.min.y + .12f : box.center.y;
                edge = Turn * (hafted || rod ? Vector3.down : Vector3.forward);
            }
            var blade = new Vector3(box.center.x, 0f, box.center.z);
            blade = blade.sqrMagnitude > 1e-4f ? blade.normalized : Vector3.forward;
            Vector3 flat = Vector3.ProjectOnPlane(edge, way);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(Vector3.up, way);
            Quaternion rotation = Quaternion.LookRotation(flat, way) * Quaternion.Inverse(Quaternion.LookRotation(blade, Vector3.up));
            tool.localScale = Vector3.one;
            tool.SetPositionAndRotation(at - rotation * new Vector3(0f, grip, 0f), rotation);
        }

        /// <summary>Where the lantern hangs: from the left fist, or at the belt while both hands work.</summary>
        public Vector3 Lantern()
        {
            int move = Sums.Deed(deed).Move;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if ((move == Sums.Chop || move == Sums.Fish || move == Sums.PickUp) && hips != null)
                return hips.position - root.transform.right * .24f;
            return Grip(false) - Vector3.up * .06f;
        }

        /// <summary>For staged pictures: drawn on this layer, so that it can be drawn alone.</summary>
        internal void OnLayer(int layer)
        {
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
        }

        public void Destroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (root != null) UnityEngine.Object.Destroy(root);
            if (shade != null) UnityEngine.Object.Destroy(shade);
            UnityEngine.Object.Destroy(shadeMesh);
            foreach (Mesh mesh in dyedMeshes)
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            dyedMeshes.Clear();
        }
    }
}
