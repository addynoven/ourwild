#if WILDBRUSH_SPEEDTEST
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// Test builds only, from the settings page: stand at one spot, leave out one thing at a time for a few
    /// seconds each, and log what each costs as "speedtest:" lines. Under a minute, then the game goes on.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    internal sealed class SpeedTest : MonoBehaviour
    {
        private const float Settle = 1f, Measure = 3f;

        private StudioScreen studio;
        private Camera view;
        private Pace pace;
        private bool running;

        public static void Offer(GameObject on, StudioScreen studio, Camera view, Pace pace)
        {
            var test = on.AddComponent<SpeedTest>();
            test.studio = studio;
            test.view = view;
            test.pace = pace;
            TouchOverlay.SpeedTest = () =>
            {
                if (!test.running) test.StartCoroutine(test.Run());
            };
            if (TestStart.Flag("speedtest")) test.StartCoroutine(test.AtStart());
        }

        // Started from outside: wait until the world stands.
        private IEnumerator AtStart()
        {
            yield return new WaitForSecondsRealtime(5f);
            while (studio.View.Waiting > 0) yield return null;
            yield return Run();
        }

        // After the studio has placed the eye: the test stands at the middle of the world, looking ahead.
        private void LateUpdate()
        {
            if (!running) return;
            float ground = Mathf.Max(studio.World.Height(0f, 0f), 0f);
            view.transform.SetPositionAndRotation(new Vector3(0f, ground + 1.7f, 0f), Quaternion.Euler(3f, 0f, 0f));
            Atmosphere.Fog(0f);
        }

        private IEnumerator Run()
        {
            running = true;
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            pace.enabled = false;
            // No limit of our own: a phone still never draws faster than its screen.
            Application.targetFrameRate = 1000;
            Vector3 looked = studio.Orbit.Target;
            float scale = pipeline.renderScale, grass = studio.View.GrassFar;
            float full = Mathf.Min(1f, 720f / Mathf.Min(Screen.width, Screen.height));
            pipeline.renderScale = full;
            studio.View.GrassFar = 40f;
            studio.Orbit.Target = Vector3.zero; // the grass is kept around here
            Debug.Log($"speedtest: start, screen {Screen.width}x{Screen.height}, render scale {full:F2}, {SystemInfo.graphicsDeviceName}, display {Screen.currentResolution.refreshRateRatio.value:F0} Hz");
            yield return new WaitForSecondsRealtime(2f);

            yield return Stretch("everything");
            studio.View.GrassFar = 0f;
            yield return Stretch("no grass");
            studio.View.GrassFar = 40f;
            yield return Without("no bushes and flowers", "Plants");
            yield return Without("no trees", "Trees", "Tops");
            yield return Without("no far woods", "Woods", "Wood tops");
            yield return Without("no ground", "Ground", "Beyond");
            yield return Without("no water", "Water");
            CameraClearFlags clear = view.clearFlags;
            view.clearFlags = CameraClearFlags.SolidColor;
            yield return Without("no mist and sky", "Mist", "Rays", "Specks", "Smoke");
            view.clearFlags = clear;
            TouchOverlay.Hidden = true;
            yield return Stretch("no interface");
            TouchOverlay.Hidden = false;
            PaintedFilter.Off = true;
            yield return Stretch("no paint filter");
            PaintedFilter.Off = false;
            pipeline.renderScale = full * .5f;
            yield return Stretch("half resolution");

            pipeline.renderScale = scale;
            studio.View.GrassFar = grass;
            studio.Orbit.Target = looked;
            pace.enabled = true;
            pace.Apply();
            running = false;
            Debug.Log("speedtest: done");
        }

        private IEnumerator Without(string what, params string[] names)
        {
            var hidden = new List<Renderer>();
            foreach (MeshRenderer each in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (each.enabled && Array.IndexOf(names, each.name) >= 0)
                {
                    each.enabled = false;
                    hidden.Add(each);
                }
            yield return Stretch(what);
            foreach (Renderer each in hidden)
                if (each != null) each.enabled = true;
        }

        private IEnumerator Stretch(string what)
        {
            yield return new WaitForSecondsRealtime(Settle);
            ProfilerRecorder triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            float began = Time.realtimeSinceStartup;
            int frames = 0, timed = 0;
            double gpu = 0, cpu = 0;
            var timing = new FrameTiming[1];
            while (Time.realtimeSinceStartup - began < Measure || frames < 3)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                frames++;
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0 || timing[0].gpuFrameTime <= 0) continue;
                gpu += timing[0].gpuFrameTime;
                cpu += timing[0].cpuMainThreadFrameTime;
                timed++;
            }
            float ms = (Time.realtimeSinceStartup - began) * 1000f / frames;
            long drawn = triangles.Valid ? triangles.LastValue : 0, calls = draws.Valid ? draws.LastValue : 0;
            triangles.Dispose();
            draws.Dispose();
            // A release app may not count them: then, what is in the meshes the eye sees.
            string how = "";
            if (drawn == 0)
            {
                how = " (counted from meshes)";
                calls = 0;
                foreach (MeshRenderer each in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var filter = each.GetComponent<MeshFilter>();
                    if (!each.enabled || !each.isVisible || filter == null || filter.sharedMesh == null) continue;
                    Mesh mesh = filter.sharedMesh;
                    for (int i = 0; i < mesh.subMeshCount; i++) drawn += mesh.GetIndexCount(i) / 3;
                    calls += mesh.subMeshCount;
                }
            }
            // The frame time stops at the screen's refresh; the graphics chip's own time shows what is to spare.
            string inside = timed > 0 ? $" (gpu {gpu / timed:F1}, cpu {cpu / timed:F1})" : " (gpu time not told)";
            Debug.Log($"speedtest: {what}: {ms:F1} ms{inside}, {drawn} triangles, {calls} draw calls{how}");
        }
    }
}
#endif
