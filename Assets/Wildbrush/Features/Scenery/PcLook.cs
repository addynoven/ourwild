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

        /// <summary>The height of the land (or water) at a place, told by who has the world.</summary>
        public static Func<float, float, float> Land;
        private static float ground;

        /// <summary>Metres from the eye that still cast and show shadows.</summary>
        public const float ShadowFar = 80f;
        private const int ShadowSize = 2048;

        /// <summary>Parts switched off one by one, to weigh them (<c>-pccost</c>).</summary>
        private static bool shadows = true, air = true;

        /// <summary>The whole rule of the switch.</summary>
        public static bool Wanted(RuntimePlatform platform, Picture picture, bool oldLook) =>
            !oldLook && picture != Picture.Light
            && (platform == RuntimePlatform.LinuxPlayer || platform == RuntimePlatform.WindowsPlayer
                || platform == RuntimePlatform.LinuxEditor || platform == RuntimePlatform.WindowsEditor);

        private static bool oldLook, cost;
        private static Light sun;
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
            Set("_PcShade", Mix(new Color(.34f, .48f, .86f), new Color(.24f, .28f, .74f), new Color(.52f, .58f, .90f), low, night));
            Set("_PcSunned", Mix(new Color(.98f, 1.10f, 1.02f), new Color(1.28f, .88f, .74f), new Color(1.0f, 1.10f, 1.35f), low, night));
            // The air: away from the light, beside it, towards it. Then the sky high up.
            Set("_PcFogCool", Mix(new Color(.24f, .66f, .84f), new Color(.08f, .33f, .72f), new Color(.06f, .14f, .42f), low, night));
            Set("_PcFogMid", Mix(new Color(.28f, .68f, .82f), new Color(.46f, .30f, .70f), new Color(.08f, .15f, .42f), low, night));
            Set("_PcFogWarm", Mix(new Color(.50f, .70f, .74f), new Color(.92f, .52f, .38f), new Color(.11f, .17f, .44f), low, night));
            Vector4 cool = Mix(new Color(.08f, .38f, .76f), new Color(.04f, .18f, .54f), new Color(.012f, .02f, .11f), low, night);
            cool.w = Mathf.Lerp(Mathf.Lerp(.75f, .85f, low), .35f, night);
            Vector4 weather = Shader.GetGlobalVector("_Weather");
            float rain = Mathf.Clamp01(weather.x);
            Vector4 warm = Mix(new Color(.20f, .52f, .80f), new Color(.80f, .40f, .55f), new Color(.03f, .04f, .16f), low, night);
            var blue = new Color(.07f, .17f, .40f);
            var deep = new Color(.04f, .09f, .28f);
            // A rainy dusk is blue all round: no gold, no pink.
            foreach (string name in new[] { "_PcFogCool", "_PcFogMid", "_PcFogWarm" })
                Set(name, Vector4.Lerp(Shader.GetGlobalVector(name), blue, rain * (1f - night)));
            cool = Vector4.Lerp(cool, new Vector4(deep.r, deep.g, deep.b, cool.w), rain * (1f - night));
            Set("_PcSkyCool", cool);
            Set("_PcSkyWarm", Vector4.Lerp(warm, deep, rain * (1f - night)));
            Set("_PcSkyGold", new Vector4(1f, .72f, .38f, low * (1f - rain) * .85f));
            Set("_PcToLight", toLight);
            // In a room by night the lamps are small warm islands in the blue.
            Shader.SetGlobalFloat("_PcLampCap", Weather.Indoors && night > .5f ? 2.6f : 1000f);
            // Thickness among the far trunks, metres it falls off upwards, the sun's share.
            float thick = Mathf.Lerp(Mathf.Lerp(.034f, .026f, low), .018f, night);
            Set("_PcFog", new Vector4(air ? thick : 0f, 8f, Mathf.Lerp(.18f, .12f, low), 130f));
            Set("_PcGrade", new Vector4(Mathf.Lerp(Mathf.Lerp(1.2f, 1.0f, low), .64f, night) * Mathf.Lerp(1f, .72f, rain), Mathf.Lerp(Mathf.Lerp(1.45f, 1.55f, low), 1.35f, night),
                Mathf.Lerp(Mathf.Lerp(1.38f, 1.6f, low), 1.18f, night), .6f));
            Set("_PcLift", new Vector4(.002f, .008f, .04f, .3f));
            Set("_PcInside", new Vector4(Mathf.Lerp(.9f, .38f, night), 1.35f, 1.15f, 0f));
            PcTone.Blend(low, night, rain);

            // The painted rows out of doors and dry: by the sun's height, and by morning or evening. Rooms and rain
            // keep the graded look.
            float row = Weather.Indoors ? 0f : 1f - rain;
            if (row > 0f)
            {
                float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Max((hour - 15.5f) / 2.5f, (9f - hour) / 2f)));
                float morning = hour < 12f ? down : 0f, evening = hour < 12f ? 0f : down;
                PcRow.Apply(new Vector4(morning * (1f - night), (1f - down) * (1f - night), evening * (1f - night), night));
            }
            // The mist lies on the land under the eye; it follows slowly, so that it does not jump on the way.
            Vector3 eye = camera.transform.position;
            float land = Land != null ? Land(eye.x, eye.z) : eye.y - 1.8f;
            ground = Mathf.Abs(land - ground) > 12f ? land : Mathf.Lerp(ground, land, 1f - Mathf.Exp(-Time.deltaTime * .8f));
            Shader.SetGlobalFloat("_PcFloor", ground);

            if (pass == null) pass = new PcAirPass();
            pass.Row = row;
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
        private static double wall;
        private static int count;

        private static void Weigh()
        {
            const int Settle = 20, Measure = 40;
            FrameTimingManager.CaptureFrameTimings();
            // Nothing may hold the frames back while they are weighed.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (frames > Settle) wall += Time.unscaledDeltaTime * 1000.0;
            if (++frames > Settle && FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
            {
                sum += timing[0].gpuFrameTime;
                count++;
            }
            if (frames < Settle + Measure) return;
            Debug.Log($"pc cost: {Parts[part]}: card {(count > 0 ? sum / count : -1):F2} ms frame {wall / Measure:F2} ms ({Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName})");
            part = (part + 1) % Parts.Length;
            frames = count = 0;
            sum = wall = 0;
            shadows = part != 1;
            air = part != 2;
            oldLook = part == 3;
        }
    }
}
