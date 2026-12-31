using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The way of <c>-chop</c>: the last strokes at a standing dead tree and its fall, every frame a picture.</summary>
    internal sealed partial class AutoPlayer
    {
        private const int ChopRate = 20;
        private bool filming;

        private IEnumerator Chop()
        {
            yield return Step("chop a dead tree", 400f, ChopOne());
        }

        private IEnumerator ChopOne()
        {
            Hour(16f);
            Gathering gathering = Play.Get<IPlants>() as Gathering;
            Lying tree = null;
            MapPlace home = CabinPlace;
            // Further and further round the cabin until one stands there.
            for (int i = 0; i < 160 && tree == null; i++)
            {
                float a = i * 2.4f, far = 30f + i * 2.2f;
                float x = home.X + Mathf.Sin(a) * far, z = home.Z + Mathf.Cos(a) * far;
                if (World.Height(x, z) < Water + .3f) continue;
                Walker.Put(Ground(x, z), 0f, 0f, false);
                yield return Wait(.6f);
                tree = gathering?.StandingDead(Walker.Position);
            }
            if (tree == null) yield return new Trial.Failed("no dead tree stands anywhere near");
            Report.Note($"a dead tree {tree.High:F1} m high at {tree.At.x:F0} {tree.At.z:F0}, {tree.Times - tree.Used} rounds left");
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
                used = Says(new[] { "chop" });
            }
            if (!used) yield return new Trial.Failed("the axe was not offered");
            for (int round = 0; round < 8 && !tree.Empty; round++)
            {
                yield return FaceAt(tree.Point(Walker.Position));
                yield return Wait(.3f);
                if (tree.Used == tree.Times - 1)
                {
                    filming = true;
                    StartCoroutine(Film());
                }
                int was = tree.Used;
                yield return Tap(Key.E);
                Vector3 foot = tree.At;
                float high = tree.High, until = Now + 60f;
                while (tree.Used == was && Now < until) yield return null;
                if (!tree.Empty)
                {
                    yield return Wait(1.5f);
                    continue;
                }
                // Up at it, and down with it as it goes.
                Vector3 away = foot - Walker.Position;
                away.y = 0f;
                away.Normalize();
                for (float t = 0f; t < 4f; t += Time.deltaTime)
                {
                    float over = Mathf.Pow(Mathf.Clamp01(t / Lying.FallTime), 3f) * 86f * Mathf.Deg2Rad;
                    Vector3 middle = foot + (away * Mathf.Sin(over) + Vector3.up * Mathf.Cos(over)) * high * .45f;
                    AutoRules.LookAt(Walker.Eye, middle, out float yaw, out float pitch);
                    studio.Drive = new Explore.Controls { Look = AutoRules.Turn(Walker.Yaw, Walker.Pitch, yaw, Mathf.Clamp(pitch, -50f, 60f), 90f * Mathf.Min(Time.deltaTime, .05f)) };
                    yield return null;
                }
                studio.Drive = default;
            }
            filming = false;
            Time.captureFramerate = 0;
            if (!tree.Empty) yield return new Trial.Failed("it still stands");
        }

        /// <summary>The game's clock goes on by one picture's time, however long a picture takes.</summary>
        private IEnumerator Film()
        {
            Time.captureFramerate = ChopRate;
            studio.Quiet = true;
            for (int i = 0; filming && i < 400; i++)
            {
                yield return new WaitForEndOfFrame();
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(AutoRun.Folder, $"film-{i:000}.jpg"), shot.EncodeToJPG(88));
                Destroy(shot);
            }
            studio.Quiet = false;
        }
    }
}
