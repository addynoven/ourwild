using System.Collections;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The way of <c>-grass</c>: the living grass filmed. Six seconds standing still in a meadow, eight walking
    /// through it, then turned round to one's own path; then what it costs, on against off.
    /// </summary>
    internal sealed partial class AutoPlayer
    {
        private IEnumerator Grass()
        {
            yield return Step("film the grass", 500f, FilmGrass());
        }

        private IEnumerator FilmGrass()
        {
            GrassTrail.On = true;
            Hour(16f);
            const float long_ = 12f;
            var home = CabinPlace;
            float x = 0f, z = 0f, yaw = 0f, best = float.MaxValue;
            // The most open, level and green stretch near the cabin.
            for (int i = 0; i < 600; i++)
            {
                float a = i * 2.4f, far = 18f + i * .25f;
                float px = home.X + Mathf.Sin(a) * far, pz = home.Z + Mathf.Cos(a) * far;
                float way = i * 1.7f, bad = 0f;
                for (int step = 0; step <= 6; step++)
                {
                    float qx = px + Mathf.Sin(way) * step * long_ / 6f, qz = pz + Mathf.Cos(way) * step * long_ / 6f;
                    if (!Wildbrush.World.Shaping.Grows(World, qx, qz) || World.OnWall(qx, qz) || World.Height(qx, qz) < Water + .6f) bad += 100f;
                    bad += Wildbrush.Scenery.ForestRules.Wood(World, qx, qz) + Mathf.Abs(World.Height(qx, qz) - World.Height(px, pz)) * .2f;
                }
                if (bad >= best) continue;
                (best, x, z, yaw) = (bad, px, pz, way * Mathf.Rad2Deg);
            }
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Walker.Put(Ground(x, z), yaw, 24f, false);
            yield return Wait(5f);
            Report.Note($"grass filmed from {x:F0} {z:F0}, looking {yaw:F0}");
            filming = true;
            StartCoroutine(Film(""));
            // Film time: Film sets the capture rate, so a frame is a twentieth of a second.
            yield return null;
            for (float t = 0f; t < 6f; t += Time.deltaTime) yield return null;
            Vector3 at = Ground(x, z);
            for (float t = 0f; t < 8f; t += Time.deltaTime)
            {
                Vector3 next = Vector3.Lerp(Ground(x, z), Ground(x + forward.x * long_, z + forward.z * long_), t / 8f);
                at = Ground(next.x, next.z);
                Walker.Put(at, yaw, 22f, false);
                yield return null;
            }
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                float turned = Mathf.SmoothStep(0f, 1f, t / 2.5f);
                Walker.Put(at, yaw + 180f * turned, Mathf.Lerp(22f, 30f, turned), false);
                yield return null;
            }
            filming = false;
            Time.captureFramerate = 0;
            yield return Wait(1f);
            yield return Weigh(false);
            yield return Weigh(true);
            yield return Weigh(false);
            yield return Weigh(true);
        }

        /// <summary>Frame and card time of the same view, let run as fast as it can.</summary>
        private IEnumerator Weigh(bool on)
        {
            GrassTrail.On = on;
            Application.targetFrameRate = -1;
            for (int i = 0; i < 60; i++) yield return null;
            var one = new FrameTiming[1];
            double card = 0, whole = 0;
            int cards = 0;
            const int frames = 240;
            for (int i = 0; i < frames; i++)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                whole += Time.unscaledDeltaTime * 1000.0;
                if (FrameTimingManager.GetLatestTimings(1, one) == 1 && one[0].gpuFrameTime > 0) { card += one[0].gpuFrameTime; cards++; }
            }
            Application.targetFrameRate = 60;
            Report.Note($"grass {(on ? "on" : "off")}: {whole / frames:F2} ms a frame, {(cards > 0 ? (card / cards).ToString("F2") : "no")} ms on the card");
        }
    }
}
