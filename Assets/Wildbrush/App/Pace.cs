using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// How fine the game draws. On a PC by the graphics card's own time for a frame (Scenery/DeskPace.cs); in the
    /// browser, which does not tell it, by the frame rate; on a phone 60 where it can be held, else a steady 30
    /// (Scenery/PhonePace.cs). "Graphics: light" and "fine" in the settings hold one picture.
    /// </summary>
    internal sealed class Pace : MonoBehaviour
    {
        private const float Window = 2f;
        private static readonly (float scale, float grass, int quality)[] WebSteps =
        {
            (1f, 62f, 3), (.85f, 62f, 3), (.72f, 62f, 2), (.6f, 62f, 1), (.6f, 44f, 1), (.5f, 34f, 0), (.42f, 26f, 0)
        };
        private const int WebLight = 5;

        private StudioScreen studio;
        private float since, settle = 4f, cardSum;
        private int drawn, cards, step, good, slow;
        private bool coarse, titled, started;
        private Picture asked;
        private int askedFrames, lines;
        private DeskPace desk;
        private PhonePace phone = new PhonePace();
        private readonly FrameTiming[] timing = new FrameTiming[1];
        /// <summary>A copy of the pipeline's asset, so that what is set here is never written into it.</summary>
        private UniversalRenderPipelineAsset pipeline;
        private RenderPipelineAsset had;
        private UniversalAdditionalLightData sun;
        private bool weak;

        private static bool Phone => Application.platform == RuntimePlatform.Android;
        private static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;

        private void Start()
        {
            studio = FindAnyObjectByType<StudioScreen>();
            had = QualitySettings.renderPipeline;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                QualitySettings.renderPipeline = pipeline = Instantiate(asset);
            weak = DeskPace.Weak(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize);
            Debug.Log($"pace: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize} MB{(weak ? ", begins lower" : "")}");
            Choose();
        }

        private void OnDestroy()
        {
            if (pipeline != null)
            {
                QualitySettings.renderPipeline = had;
                Destroy(pipeline);
            }
            Atmosphere.Layers = true;
            PaintedFilter.Plain = false;
        }

        /// <summary>The settings as they now stand, measured afresh.</summary>
        private void Choose()
        {
            started = true;
            asked = PictureChoice.Wanted;
            askedFrames = PictureChoice.Frames;
            desk = new DeskPace(weak ? DeskPace.WeakStart : 0);
            if (Phone)
                phone = new PhonePace(askedFrames == 30 ? FrameRate.SaveBattery
                    : asked == Picture.Auto ? FrameRate.Automatic : FrameRate.Smooth);
            step = asked == Picture.Light ? WebLight : coarse && asked == Picture.Auto ? 2 : 0;
            settle = 4f;
            since = cardSum = 0f;
            drawn = cards = good = 0;
            Apply();
        }

        /// <summary>Draw as this component last chose (after the speed test has had its turn).</summary>
        public void Apply()
        {
            if (!started) return;
            PictureChoice.Cap = 60;
            if (Phone)
            {
                Application.targetFrameRate = titled ? Mathf.Min(30, phone.Target) : phone.Target;
                int at = asked == Picture.Light ? PhonePace.Steps.Length - 1 : phone.Step;
                (int rows, float grass, int quality) = PhonePace.Steps[at];
                Show(rows, 1f, grass, quality);
                Log($"step {at}, aiming {phone.Target}");
            }
            else if (Web)
            {
                (float scale, float grass, int quality) = WebSteps[step];
                Show(DeskPace.FineLines, scale, grass, quality);
                Log($"step {step}");
            }
            else
            {
                DeskPace.Drawing picture = asked == Picture.Light ? DeskPace.Light : asked == Picture.Fine ? DeskPace.Fine : DeskPace.Steps[desk.Step];
                if (asked == Picture.Auto) PictureChoice.Cap = desk.Frames;
                if (pipeline != null)
                {
                    pipeline.msaaSampleCount = picture.Samples;
                    pipeline.shadowDistance = picture.Shadow;
                    pipeline.shadowCascadeCount = picture.Cascades;
                    pipeline.mainLightShadowmapResolution = picture.Map;
                    pipeline.additionalLightsShadowmapResolution = picture.Softest ? 2048 : 1024;
                }
                Soften(picture.Softest);
                Atmosphere.Layers = picture.Layers;
                Show(asked == Picture.Light ? DeskPace.LightLines : asked == Picture.Auto && (weak || desk.Blind) ? DeskPace.CarefulLines : DeskPace.FineLines, picture.Scale, picture.Grass, picture.Quality);
                Log($"step {desk.Step}, {PictureChoice.Graphics}, at most {Mathf.Min(askedFrames, PictureChoice.Cap)} frames");
            }
        }

        /// <summary>How soft the sun's shadows are is set on the sun itself: the pipeline does not let code set it.</summary>
        private void Soften(bool softest)
        {
            if (sun == null)
                foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional && light.shadows != LightShadows.None)
                        sun = light.GetUniversalAdditionalLightData();
            if (sun != null) sun.softShadowQuality = softest ? SoftShadowQuality.High : SoftShadowQuality.Medium;
        }

        private void Log(string what) => Debug.Log($"pace: {what}, {PictureChoice.Wide} x {PictureChoice.High}");

        /// <param name="most">No more lines than this are drawn, however many the screen has.</param>
        private void Show(int most, float scale, float grass, int quality)
        {
            lines = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
            scale = Mathf.Max(.1f, scale * Mathf.Min(1f, most / (float)lines));
            PaintedFilter.Plain = asked == Picture.Light;
            if (pipeline != null) pipeline.renderScale = scale;
            PictureChoice.Wide = Mathf.RoundToInt(Screen.width * scale);
            PictureChoice.High = Mathf.RoundToInt(Screen.height * scale);
            PictureChoice.Step = Web ? step : Phone ? phone.Step : desk.Step;
            // A visited world opens late, after the page has fetched it.
            if (studio == null) studio = FindAnyObjectByType<StudioScreen>();
            if (studio != null) studio.View.GrassFar = grass;
            Quality.Set(quality);
        }

        private void Update()
        {
            // A touch screen's browser begins coarser; a quick one is soon given the finer picture again.
            if (!Phone && !coarse && StudioScreen.OnPhone)
            {
                coarse = true;
                Choose();
            }
            if (PictureChoice.Wanted != asked || PictureChoice.Frames != askedFrames) Choose();
            else if (Mathf.Min(Screen.width, Screen.height) != lines) Apply();
            bool up = TitleScreen.Up || studio != null && studio.PageOpen;
            if (Phone && up != titled)
            {
                titled = up;
                Application.targetFrameRate = titled ? Mathf.Min(30, phone.Target) : phone.Target;
            }
            FrameTimingManager.CaptureFrameTimings();
            // Not while the land is built, a picture is held or nothing is drawn, and not across a hidden tab.
            // Nor while the shaders are built or a land comes in behind the title: that is slow on every machine, once.
            if (PictureChoice.Resting || titled || TitleScreen.Up && !ShaderWarm.Done || studio != null && studio.Settling)
            {
                settle = Mathf.Max(settle, 2f);
                return;
            }
            if (settle > 0f)
            {
                settle -= Time.unscaledDeltaTime;
                return;
            }
            if (Time.unscaledDeltaTime > 2f) return;
            since += Time.unscaledDeltaTime;
            if (OnDemandRendering.willCurrentFrameRender) drawn++;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0d)
            {
                cardSum += (float)timing[0].gpuFrameTime;
                cards++;
            }
            if (since < Window) return;
            float rate = drawn / since, card = cards > 0 ? cardSum / cards : -1f;
            PictureChoice.Rate = rate;
            PictureChoice.CardShare = card < 0f ? -1f : Mathf.Min(1f, card * rate / 1000f);
            since = cardSum = 0f;
            drawn = cards = 0;
            Debug.Log($"pace: {rate:F0} fps, card {(card < 0f ? "not told" : card.ToString("F1") + " ms")}");
            Weigh(card, rate);
        }

        private void Weigh(float card, float rate)
        {
            float aim = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60f;
            if (Phone)
            {
                if (asked != Picture.Light && phone.Measured(rate))
                {
                    Apply();
                    settle = 1f;
                }
                return;
            }
            if (asked != Picture.Auto) return;
            if (!Web)
            {
                if (desk.Measured(card, rate, aim, askedFrames, Time.unscaledTime))
                {
                    Apply();
                    settle = 1f;
                }
                return;
            }
            good = rate > aim * .92f ? good + 1 : 0;
            slow = rate < aim * .6f ? slow + 1 : 0;
            // One slow stretch may be the browser's own doing.
            if (slow >= 2 && step < WebSteps.Length - 1) step++;
            // Finer again only after a long quick stretch, so that it does not swing to and fro.
            else if (good >= 8 && step > 0) step--;
            else return;
            good = slow = 0;
            settle = 1f;
            Apply();
        }
    }
}
