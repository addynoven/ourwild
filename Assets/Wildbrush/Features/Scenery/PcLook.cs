using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The one switch of the PC look: real shadows of sun and moon, fog that light can be seen in, and its own
    /// colours. On for Windows and Linux with "Graphics" at auto or fine; off for the browser, the phone, "light"
    /// and with <c>-oldlook</c>, where the picture stays as it was.
    /// </summary>
    public static class PcLook
    {
        public static bool On { get; private set; }

        /// <summary>Metres from the eye that still cast and show shadows.</summary>
        public const float ShadowFar = 80f;
        private const int ShadowSize = 2048;

        /// <summary>Parts switched off one by one, to weigh them (<c>-pccost</c>).</summary>
        private static bool shadows = true, air = true, lampShadows = true;

        /// <summary>The whole rule of the switch.</summary>
        public static bool Wanted(RuntimePlatform platform, Picture picture, bool oldLook) =>
            !oldLook && picture != Picture.Light
            && (platform == RuntimePlatform.LinuxPlayer || platform == RuntimePlatform.WindowsPlayer
                || platform == RuntimePlatform.LinuxEditor || platform == RuntimePlatform.WindowsEditor);

        private static bool oldLook, cost;
        private static Light sun, lamp;
        private static PcAirPass pass;

        public static void Attach(Camera camera)
        {
            string[] args = Environment.GetCommandLineArgs();
            oldLook = Array.IndexOf(args, "-oldlook") >= 0;
            cost = Array.IndexOf(args, "-pccost") >= 0;
            RenderPipelineManager.beginCameraRendering += (context, rendering) =>
            {
                if (rendering == camera) Frame(camera);
            };
            Switch(camera, Wanted(Application.platform, PictureChoice.Wanted, oldLook));
        }

        private static void Switch(Camera camera, bool on)
        {
            On = on;
            FineModels.On = on;
            GrassTrail.On = on;
            if (on) Shader.EnableKeyword("WILDBRUSH_PC");
            else Shader.DisableKeyword("WILDBRUSH_PC");
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderShadows = on;
            if (sun != null) sun.enabled = on;
            if (lamp != null) lamp.enabled = false;
            if (!on) return;
            if (sun == null)
            {
                sun = new GameObject("PC sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Hard; // softened by our own shader
                sun.shadowStrength = 1f;
                sun.color = Color.white;
                UnityEngine.Object.DontDestroyOnLoad(sun.gameObject);
                RenderSettings.sun = sun;
            }
            sun.enabled = true;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset && !Application.isEditor)
            {
                asset.shadowDistance = ShadowFar;
                asset.shadowCascadeCount = 3;
                asset.mainLightShadowmapResolution = ShadowSize;
                asset.cascade3Split = new Vector2(.15f, .4f);
            }
        }

        private static void Frame(Camera camera)
        {
            bool wanted = Wanted(Application.platform, PictureChoice.Wanted, oldLook);
            if (wanted != On) Switch(camera, wanted);
            if (cost) Weigh();
            if (!On) return;

            float night = Atmosphere.Night, hour = Atmosphere.Hour;
            // 1 while the sun stands low: early and late.
            float low = (1f - night) * Mathf.Clamp01(Mathf.Max((hour - 15.5f) / 2.5f, (9f - hour) / 2f));
            Vector4 from = Shader.GetGlobalVector(night > .5f ? "_MoonDisc" : "_SunDisc");
            var flat = new Vector2(from.x, from.z).normalized;
            // Long shadows: the light stands low, lowest in the evening.
            float high = Mathf.Lerp(Mathf.Lerp(34f, 19f, low), 40f, night) * Mathf.Deg2Rad;
            var toLight = new Vector3(flat.x * Mathf.Cos(high), Mathf.Sin(high), flat.y * Mathf.Cos(high));
            sun.transform.rotation = Quaternion.LookRotation(-toLight);
            sun.enabled = shadows;

            Set("_PcShadows", new Vector4(1f / ShadowSize, 2.2f, ShadowFar, shadows ? 1f : 0f));
            Set("_PcShade", Mix(new Color(.30f, .40f, .74f), new Color(.30f, .30f, .70f), new Color(.52f, .56f, .85f), low, night));
            Set("_PcSunned", Mix(new Color(1.22f, 1.08f, .86f), new Color(1.40f, .94f, .72f), new Color(1.0f, 1.10f, 1.35f), low, night));
            Set("_PcFogCool", Mix(new Color(.16f, .46f, .66f), new Color(.08f, .24f, .55f), new Color(.035f, .065f, .22f), low, night));
            Set("_PcFogWarm", Mix(new Color(.62f, .52f, .54f), new Color(.78f, .45f, .42f), new Color(.08f, .10f, .28f), low, night));
            float thick = Mathf.Lerp(Mathf.Lerp(.016f, .020f, low), .014f, night);
            Set("_PcFog", new Vector4(air ? thick : 0f, 5f, .9f, 120f));
            Set("_PcGrade", new Vector4(Mathf.Lerp(Mathf.Lerp(.86f, .92f, low), .82f, night), Mathf.Lerp(Mathf.Lerp(1.55f, 1.45f, low), 1.35f, night),
                Mathf.Lerp(1.22f, 1.18f, night), .75f));
            Set("_PcLift", new Vector4(.004f, .010f, .055f, .55f));
            Set("_PcInside", new Vector4(Mathf.Lerp(.9f, .62f, night), 1.35f, 1.15f, 0f));

            if (pass == null) pass = new PcAirPass();
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        private static void Set(string name, Vector4 value) => Shader.SetGlobalVector(name, value);

        private static Vector4 Mix(Color day, Color evening, Color night, float low, float dark) =>
            Color.Lerp(Color.Lerp(day, evening, low), night, dark);

        // ---- weighing: GPU milliseconds with one part off after another ----

        private static readonly string[] Parts = { "whole", "no shadows", "no fog march", "old look" };
        private static readonly FrameTiming[] timing = new FrameTiming[1];
        private static int part, frames;
        private static double sum;
        private static int count;

        private static void Weigh()
        {
            const int Settle = 30, Measure = 90;
            FrameTimingManager.CaptureFrameTimings();
            if (++frames > Settle && FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
            {
                sum += timing[0].gpuFrameTime;
                count++;
            }
            if (frames < Settle + Measure) return;
            Debug.Log($"pc cost: {Parts[part]}: card {(count > 0 ? sum / count : -1):F2} ms ({Screen.width}x{Screen.height})");
            part = (part + 1) % Parts.Length;
            frames = count = 0;
            sum = 0;
            shadows = part != 1;
            air = part != 2;
            oldLook = part == 3;
        }
    }
}
