using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Two switches. <see cref="On"/> (keyword <c>WILDBRUSH_PC</c>) is the PC's graphics, the same for every look:
    /// finer models, living grass, real shadows of sun and moon, better water, soft lights. <see cref="Dreaming"/>
    /// (<c>_PcDream</c>) is the theme of the world on show (<see cref="Show"/>, <see cref="WorldLooks"/>): Dreamy's
    /// colours, mist, sky and mood. Only on Windows and Linux; the browser, the phone and <c>-oldlook</c> have neither.
    /// </summary>
    public static class PcLook
    {
        public static bool On { get; private set; }

        /// <summary>The world on show is in Dreamy's theme.</summary>
        public static bool Dreaming { get; private set; }

        /// <summary>The height of the land (or water) at a place, told by who has the world.</summary>
        public static Func<float, float, float> Land;
        private static float ground;

        /// <summary>Metres from the eye that still cast and show shadows.</summary>
        public const float ShadowFar = 80f;
        private const int ShadowSize = 2048;

        /// <summary>The PC's graphics under "Graphics: light": no real shadows, plain fog, thinner grass.</summary>
        public static bool Simple { get; private set; }

        /// <summary>Real shadows of sun and moon are cast.</summary>
        public static bool Shadows => On && !Simple;

        /// <summary>This game can show more than Classic: the choice is offered only then.</summary>
        public static bool Can { get; private set; }

        private static WorldLook world = WorldLooks.Classic;
        private static string forced;
        private static Camera eye;
        private static (bool, bool, bool, bool, bool) now;

        /// <summary>A world of this look is put on show: before any of its meshes is made.</summary>
        public static void Show(string id)
        {
            world = WorldLooks.Of(forced ?? id);
            if (eye != null) Apply();
        }

        private static (bool, bool, bool, bool, bool) Wish()
        {
            bool can = Can && !weighOld;
            (bool on, bool fine, bool grass, bool simple) = WorldLooks.Switches(can, PictureChoice.Wanted == Picture.Light);
            return (on, fine, grass && living, simple, WorldLooks.Dreams(world, can));
        }

        private static void Apply()
        {
            (bool, bool, bool, bool, bool) wish = Wish();
            if (wish != now) Switch(eye, wish);
        }

        /// <summary>Parts switched off one by one, to weigh them (<c>-pccost</c>).</summary>
        private static bool shadows = true, air = true, living = true;

        private static bool weighOld, cost;
        private static Light sun;
        private static PcAirPass pass;

        public static void Attach(Camera camera)
        {
            string[] args = Environment.GetCommandLineArgs();
            Can = WorldLooks.Able(Application.platform, Array.IndexOf(args, "-oldlook") >= 0);
            // For pictures by script: every world in the PC's own look, whatever it says.
            if (Array.IndexOf(args, "-dreamy") >= 0) forced = WorldLooks.Dreamy.Id;
            if (forced != null) world = WorldLooks.Of(forced);
            eye = camera;
            cost = Array.IndexOf(args, "-pccost") >= 0;
            RenderPipelineManager.beginCameraRendering += (context, rendering) =>
            {
                if (rendering == camera) Frame(camera);
            };
            Switch(camera, Wish());
        }

        private static void Switch(Camera camera, (bool, bool, bool, bool, bool) wish)
        {
            now = wish;
            (bool on, bool fine, bool grass, bool simple, bool dream) = wish;
            On = on;
            Simple = simple;
            Dreaming = dream;
            FineModels.On = fine;
            GrassTrail.On = grass;
            Shader.SetGlobalFloat("_PcDream", dream ? 1f : 0f);
            Shader.SetGlobalFloat("_PcSteps", simple ? 5f : 24f);
            if (!on || dream) ClassicPc.Drop();
            if (on) Shader.EnableKeyword("WILDBRUSH_PC");
            else Shader.DisableKeyword("WILDBRUSH_PC");
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderShadows = Shadows;
            if (sun != null) sun.enabled = Shadows;
            if (!Shadows) return;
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
            Apply();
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
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-toLight);
                sun.enabled = shadows && Shadows;
            }

            // Snow shows every edge: its shadows are softer.
            float winter = Weather.Winter;
            Set("_PcShadows", new Vector4(1f / ShadowSize, Mathf.Lerp(2.2f, 3.6f, winter), ShadowFar, shadows && Shadows ? 1f : 0f));
            Set("_PcToLight", toLight);
            // Classic keeps its own sky, mist and colours: only its shade, light limit and water are told.
            if (!Dreaming)
            {
                ClassicPc.Apply(low, night);
                return;
            }
            // Green and brown carry strong tints; white snow would turn mint and violet, so winter has gentle ones.
            Set("_PcShade", Vector4.Lerp(
                Mix(new Color(.34f, .48f, .86f), new Color(.24f, .28f, .74f), new Color(.52f, .58f, .90f), low, night),
                Mix(new Color(.60f, .68f, .98f), new Color(.48f, .54f, .85f), new Color(.52f, .58f, .90f), low, night), winter));
            Set("_PcSunned", Vector4.Lerp(
                Mix(new Color(.98f, 1.10f, 1.02f), new Color(1.28f, .88f, .74f), new Color(1.0f, 1.10f, 1.35f), low, night),
                Mix(new Color(1.26f, 1.12f, 1.30f), new Color(1.24f, .98f, .93f), new Color(1.0f, 1.10f, 1.35f), low, night), winter));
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

        private static readonly string[] Parts = { "whole", "no shadows", "no fog march", "no living grass", "old look" };
        private static readonly FrameTiming[] timing = new FrameTiming[1];
        private static int part, frames;
        private static double sum;
        private static readonly float[] walls = new float[121];
        private static int count;

        private static void Weigh()
        {
            const int Settle = 90, Measure = 121;
            FrameTimingManager.CaptureFrameTimings();
            // Nothing may hold the frames back while they are weighed.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (frames >= Settle && frames < Settle + Measure) walls[frames - Settle] = Time.unscaledDeltaTime * 1000f;
            if (++frames > Settle && FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
            {
                sum += timing[0].gpuFrameTime;
                count++;
            }
            if (frames < Settle + Measure) return;
            // The middle one of all: a hitch of the scripted run is not the picture's cost.
            Array.Sort(walls);
            Debug.Log($"pc cost: {Parts[part]}: card {(count > 0 ? sum / count : -1):F2} ms frame {walls[Measure / 2]:F2} ms, slowest of twenty {walls[Measure * 19 / 20]:F2} ms ({Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName})");
            part = (part + 1) % Parts.Length;
            frames = count = 0;
            sum = 0;
            shadows = part != 1;
            air = part != 2;
            living = part != 3;
            weighOld = part == 4;
        }
    }
}
