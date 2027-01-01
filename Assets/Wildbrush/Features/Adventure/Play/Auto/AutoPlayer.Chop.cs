using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The way of <c>-chop</c>: a standing dead tree from the first stroke to the last log, then a living one (its pictures begin "living-"), every frame a picture.</summary>
    internal sealed partial class AutoPlayer
    {
        private const int ChopRate = 20;
        private bool filming;

        private IEnumerator Chop()
        {
            yield return Step("chop a dead tree", 400f, ChopOne(false));
            yield return Step("fell a living tree", 400f, ChopOne(true));
        }

        private IEnumerator ChopOne(bool living)
        {
            Hour(16f);
            Gathering gathering = Play.Get<IPlants>() as Gathering;
            Lying tree = null;
            MapPlace home = CabinPlace;
            string kind = living ? "living" : "dead";
            // Further and further round the cabin until one stands there.
            for (int i = 0; i < 160 && tree == null; i++)
            {
                float a = i * 2.4f, far = 30f + i * 2.2f;
                float x = home.X + Mathf.Sin(a) * far, z = home.Z + Mathf.Cos(a) * far;
                if (World.Height(x, z) < Water + .3f) continue;
                Walker.Put(Ground(x, z), 0f, 0f, false);
                yield return Wait(.6f);
                tree = living ? gathering?.StandingLiving(Walker.Position) : gathering?.StandingDead(Walker.Position);
                // A living one is offered only with the axe already in the hand.
                if (living) Play.Get<IHands>()?.Hold("axe");
            }
            if (tree == null) yield return new Trial.Failed($"no {kind} tree stands anywhere near");
            Report.Note($"a {kind} tree {tree.Long:F1} m high at {tree.At.x:F0} {tree.At.z:F0}");
            used = false;
            for (int i = 0; i < 12 && !used; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                Vector3 feet = Ground(tree.At.x + Mathf.Sin(a) * 1.9f, tree.At.z + Mathf.Cos(a) * 1.9f);
                Walker.Put(feet, i * 30f + 180f, 5f, false);
                yield return Wait(i == 0 ? 4f : .5f);
                Vector3 at = Walker.Position;
                if (new Vector2(at.x - feet.x, at.z - feet.z).magnitude > .5f) continue;
                yield return FaceAt(tree.Point(at));
                yield return Wait(.3f);
                used = Says(new[] { living ? "fell" : "chop" });
            }
            if (!used) yield return new Trial.Failed("the axe was not offered");
            // From the first stroke to the last log: the notch, the crack, the fall, the thump, the two lying presses.
            filming = true;
            StartCoroutine(Film(living ? "living-" : ""));
            bool by = false;
            for (int round = 0; round < 8 && !tree.Empty; round++)
            {
                // Once, and then on without a step: the logs at the feet must not get in the axe's way.
                if (tree.Felled && !by)
                {
                    by = true;
                    yield return ByTheTrunk(tree);
                }
                yield return FaceAt(tree.Point(Walker.Position));
                yield return Wait(.3f);
                int was = tree.Used;
                yield return Tap(Key.E);
                float until = Now + 60f;
                while (tree.Used == was && Now < until) yield return null;
                if (tree.Used == was) yield return new Trial.Failed($"press {round + 1} did nothing");
                if (tree.Falling) yield return Watch(tree);
                else yield return Wait(1.5f);
            }
            yield return Wait(2f);
            filming = false;
            Time.captureFramerate = 0;
            if (!tree.Empty) yield return new Trial.Failed("it still stands");
        }

        /// <summary>Up at it, and down with it as it goes.</summary>
        private IEnumerator Watch(Lying tree)
        {
            for (float t = 0f; t < DeadTree.Total + 1.5f; t += Time.deltaTime)
            {
                float over = DeadTree.Angle(t, tree.Final) * Mathf.Deg2Rad;
                Vector3 way = Quaternion.Euler(0f, tree.FallYaw, 0f) * Vector3.forward;
                Vector3 middle = tree.Foot + (way * Mathf.Sin(over) + Vector3.up * Mathf.Cos(over)) * tree.Long * .45f;
                AutoRules.LookAt(Walker.Eye, middle, out float yaw, out float pitch);
                studio.Drive = new Explore.Controls { Look = AutoRules.Turn(Walker.Yaw, Walker.Pitch, yaw, Mathf.Clamp(pitch, -50f, 60f), 90f * Mathf.Min(Time.deltaTime, .05f)) };
                yield return null;
            }
            studio.Drive = default;
        }

        /// <summary>A step from the lying trunk, on the side one is on.</summary>
        private IEnumerator ByTheTrunk(Lying tree)
        {
            Vector3 along = Quaternion.Euler(0f, tree.FallYaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, along);
            Vector3 middle = tree.Foot + along * (tree.Long * .35f);
            if (Vector3.Dot(side, Walker.Position - middle) < 0f) side = -side;
            Vector3 feet = middle + side * 1.6f;
            Walker.Put(Ground(feet.x, feet.z), Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg, 25f, false);
            yield return Wait(.8f);
        }

        /// <summary>The game's clock goes on by one picture's time, however long a picture takes.</summary>
        private IEnumerator Film(string prefix)
        {
            Time.captureFramerate = ChopRate;
            studio.Quiet = true;
            for (int i = 0; filming && i < 900; i++)
            {
                yield return new WaitForEndOfFrame();
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(AutoRun.Folder, $"{prefix}film-{i:000}.jpg"), shot.EncodeToJPG(88));
                Destroy(shot);
            }
            studio.Quiet = false;
        }
    }
}
