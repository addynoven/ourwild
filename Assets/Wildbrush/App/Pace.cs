using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// In the browser: at most 60 frames a second, and on a slow machine a coarser picture first, then
    /// grass that stops sooner. On a phone: 60 where it can be held, else a steady 30 (Scenery/PhonePace.cs).
    /// </summary>
    internal sealed class Pace : MonoBehaviour
    {
        private const float Window = 2.5f, Slow = 36f, Quick = 55f;
        private static readonly (float scale, float grass, int quality)[] Steps =
        {
            (1f, 62f, 3), (.85f, 62f, 3), (.72f, 62f, 2), (.6f, 62f, 1), (.6f, 44f, 1), (.5f, 34f, 0), (.42f, 26f, 0)
        };

        private StudioScreen studio;
        private float since, settle = 4f;
        private int frames, step, good;
        private bool coarse;
        private int asked;
        private PhonePace phone = new PhonePace();
        private static bool Phone => Application.platform == RuntimePlatform.Android;

        private void Start()
        {
            studio = FindAnyObjectByType<StudioScreen>();
            if (!Phone) return;
            asked = Quality.Wanted;
            phone = new PhonePace((FrameRate)asked);
            Apply();
        }

        /// <summary>Draw as this component last chose (after the speed test has had its turn).</summary>
        public void Apply()
        {
            if (!Phone)
            {
                Set(step);
                return;
            }
            Application.targetFrameRate = phone.Target;
            Draw(phone.Step);
        }

        private void Update()
        {
            // A touch screen's browser begins coarser; a quick one is soon given the finer picture again.
            if (!Phone && !coarse && StudioScreen.OnPhone)
            {
                coarse = true;
                Set(Mathf.Max(step, 2));
            }
            // A choice from the settings holds; "auto" goes back to measuring.
            if (Quality.Wanted != asked)
            {
                asked = Quality.Wanted;
                if (Phone)
                {
                    phone = new PhonePace((FrameRate)asked);
                    Debug.Log($"pace: chosen {(FrameRate)asked}");
                    Apply();
                }
                else if (asked != 0) Set(asked == 1 ? 4 : 1);
                settle = 4f;
                since = 0f;
                frames = 0;
            }
            // A phone measures whatever is chosen: each choice has its own aim.
            if (asked != 0 && !Phone) return;
            // Not while the land is still being built, and not across a hidden tab.
            if (settle > 0f)
            {
                settle -= Time.unscaledDeltaTime;
                return;
            }
            if (Time.unscaledDeltaTime > 2f) return;
            since += Time.unscaledDeltaTime;
            frames++;
            if (since < Window) return;
            float rate = frames / since;
            Debug.Log(Phone ? $"pace: {rate:F0} fps at step {phone.Step}, aiming {phone.Target}" : $"pace: {rate:F0} fps at step {step}");
            since = 0f;
            frames = 0;
            if (Phone)
            {
                if (phone.Measured(rate))
                {
                    Apply();
                    settle = 1f;
                }
                return;
            }
            good = rate > Quick ? good + 1 : 0;
            if (rate < Slow && step < Steps.Length - 1) Set(step + 1);
            // Finer again only after a long quick stretch, so that it does not swing to and fro.
            else if (good >= 6 && step > 0) Set(step - 1);
        }

        private void Draw(int at)
        {
            (int rows, float grass, int quality) = PhonePace.Steps[at];
            float scale = Mathf.Min(1f, rows / (float)Mathf.Max(1, Mathf.Min(Screen.width, Screen.height)));
            Show(scale, grass, quality);
            Debug.Log($"pace: step {at}, render scale {scale:F2}, grass {grass}, aiming {phone.Target}");
        }

        private void Show(float scale, float grass, int quality)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
                pipeline.renderScale = scale;
            // A visited world opens late, after the page has fetched it.
            if (studio == null) studio = FindAnyObjectByType<StudioScreen>();
            if (studio != null) studio.View.GrassFar = grass;
            Quality.Set(quality);
        }

        private void Set(int next)
        {
            step = next;
            good = 0;
            settle = 1f;
            Show(Steps[step].scale, Steps[step].grass, Steps[step].quality);
            Debug.Log($"pace: step {step}, render scale {Steps[step].scale}, grass {Steps[step].grass}");
        }
    }
}
