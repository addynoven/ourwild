using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Explore;

namespace Wildbrush.Tests
{
    /// <summary>
    /// The arms' actions as Blender made them (tools/models/hands/poses.bin.gz, written with the models by
    /// tools/models/mac.sh hands), played through the game's own blend.
    /// </summary>
    public class HandMotionTests
    {
        private const float Dt = 1f / 60f;
        /// <summary>Degrees a joint may turn from one frame to the next, at sixty a second.</summary>
        private const float Most = 32f;
        /// <summary>No deed is played faster.</summary>
        private const float Fastest = 1.55f;

        private sealed class Frame
        {
            public Quaternion[] Joints;
            public Vector3 Right, Along, Left;
            public float BendRight, BendLeft;
        }

        private static string[] bones;
        private static readonly Dictionary<string, Frame[]> actions = new Dictionary<string, Frame[]>();

        [OneTimeSetUp]
        public void Read()
        {
            using var file = File.OpenRead("tools/models/hands/poses.bin.gz");
            using var read = new BinaryReader(new GZipStream(file, CompressionMode.Decompress));
            bones = new string[read.ReadInt32()];
            for (int i = 0; i < bones.Length; i++) bones[i] = read.ReadString();
            Vector3 V() => new Vector3(read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
            actions.Clear();
            for (int count = read.ReadInt32(); count > 0; count--)
            {
                string name = read.ReadString();
                var frames = new Frame[read.ReadInt32()];
                for (int i = 0; i < frames.Length; i++)
                {
                    var frame = frames[i] = new Frame { Joints = new Quaternion[bones.Length] };
                    for (int b = 0; b < bones.Length; b++)
                        frame.Joints[b] = new Quaternion(read.ReadSingle(), read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
                    frame.Right = V();
                    frame.Along = V();
                    frame.Left = V();
                    V();
                    frame.BendRight = read.ReadSingle();
                    frame.BendLeft = read.ReadSingle();
                }
                actions.Add(name, frames);
            }
        }

        /// <summary>The joints so many seconds into an action, as the engine reads between two keys.</summary>
        private static Quaternion[] At(Frame[] frames, float seconds)
        {
            float at = Mathf.Clamp(seconds * 30f, 0f, frames.Length - 1);
            int i = Mathf.Min((int)at, frames.Length - 2);
            float u = at - i;
            var got = new Quaternion[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                Quaternion p = frames[i].Joints[b], q = frames[i + 1].Joints[b];
                float s = p.x * q.x + p.y * q.y + p.z * q.z + p.w * q.w < 0f ? -u : u;
                var n = new Quaternion(p.x * (1f - u) + q.x * s, p.y * (1f - u) + q.y * s, p.z * (1f - u) + q.z * s, p.w * (1f - u) + q.w * s);
                float length = Mathf.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z + n.w * n.w);
                got[b] = new Quaternion(n.x / length, n.y / length, n.z / length, n.w / length);
            }
            return got;
        }

        private static float Seconds(Frame[] frames) => (frames.Length - 1) / 30f;

        private static void Shows(JointBlend blend, Quaternion[] wanted, ref Quaternion[] last, string where)
        {
            var places = new Vector3[wanted.Length];
            blend.Apply(Dt, wanted, places);
            if (last != null)
                for (int b = 0; b < wanted.Length; b++)
                    if (JointBlend.Angle(last[b], wanted[b]) > Most)
                        Assert.Fail($"{where}: {bones[b]} jumps {JointBlend.Angle(last[b], wanted[b]):0} degrees");
            last = wanted;
        }

        [Test]
        public void NoJointJumpsInAnyAction()
        {
            Assert.GreaterOrEqual(actions.Count, 24);
            foreach (var action in actions)
            {
                var blend = new JointBlend();
                Quaternion[] last = null;
                for (float t = 0f; t <= Seconds(action.Value); t += Dt * Fastest)
                    Shows(blend, At(action.Value, t), ref last, $"{action.Key} at {t:0.00} s");
            }
        }

        [Test]
        public void NoJointJumpsFromAnyActionIntoAnyOther()
        {
            foreach (var from in actions)
            foreach (var to in actions)
                // Left early, in the middle, late and at its end: the change comes at once, with no fade at all.
                foreach (float left in new[] { .2f, .5f, .8f, 1f })
                {
                    var blend = new JointBlend();
                    Quaternion[] last = null;
                    float until = Seconds(from.Value) * left;
                    for (float t = Mathf.Max(0f, until - .2f); t < until; t += Dt)
                        Shows(blend, At(from.Value, t), ref last, from.Key);
                    for (float t = 0f; t < .6f; t += Dt)
                        Shows(blend, At(to.Value, t), ref last, $"{from.Key} into {to.Key} after {t:0.00} s");
                }
        }

        [Test]
        public void ASwitchArrivesAndAStrikeIsNotHeldBack()
        {
            var blend = new JointBlend();
            var q = new[] { Quaternion.identity };
            var p = new Vector3[1];
            blend.Apply(Dt, q, p);
            var there = new Quaternion(0f, Mathf.Sin(.7f), 0f, Mathf.Cos(.7f));
            float left = 0f;
            for (int i = 0; i < 30; i++)
            {
                q[0] = there;
                blend.Apply(Dt, q, p);
                left = JointBlend.Angle(q[0], there);
            }
            Assert.Less(left, 1f, "still on the way after half a second");

            // Twenty degrees a frame is a blow with the axe: shown as asked.
            blend.Reset();
            for (int i = 0; i < 6; i++)
            {
                float half = i * 10f * Mathf.Deg2Rad;
                var asked = new Quaternion(0f, Mathf.Sin(half), 0f, Mathf.Cos(half));
                q[0] = asked;
                blend.Apply(Dt, q, p);
                Assert.Less(JointBlend.Angle(q[0], asked), .1f);
            }
        }

        [Test]
        public void NoWristBendsOverSixtyDegrees()
        {
            foreach (var action in actions)
                for (int i = 0; i < action.Value.Length; i++)
                {
                    Assert.Less(action.Value[i].BendRight, 60f, $"{action.Key}, right wrist at frame {i}");
                    Assert.Less(action.Value[i].BendLeft, 60f, $"{action.Key}, left wrist at frame {i}");
                }
        }

        [Test]
        public void InChoppingBothHandsStayOnTheHandle()
        {
            foreach (string name in new[] { "Chop", "Mine" })
                foreach (Frame frame in actions[name])
                {
                    Vector3 off = frame.Left - frame.Right;
                    float along = Vector3.Dot(off, frame.Along);
                    Assert.Less((off - frame.Along * along).magnitude, .01f, $"{name}: the left hand is off the handle");
                    Assert.That(Mathf.Abs(along), Is.InRange(.06f, .11f), $"{name}: the left hand has slid along it");
                }
        }
    }
}
