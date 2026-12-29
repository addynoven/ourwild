using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// In the browser: at most 60 frames a second, and on a slow machine a coarser picture first, then
    /// grass that stops sooner.
    /// </summary>
    internal sealed class Pace : MonoBehaviour
    {
        private const float Window = 2.5f, Slow = 36f, Quick = 55f;
        private static readonly (float scale, float grass)[] Steps =
        {
            (1f, 62f), (.85f, 62f), (.72f, 62f), (.6f, 62f), (.6f, 44f), (.5f, 34f), (.42f, 26f)
        };

        private StudioScreen studio;
        private float since, settle = 4f;
        private int frames, step, good;

        private void Start()
        {
            studio = FindAnyObjectByType<StudioScreen>();
        }

        private void Update()
        {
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
            Debug.Log($"pace: {rate:F0} fps at step {step}");
            since = 0f;
            frames = 0;
            good = rate > Quick ? good + 1 : 0;
            if (rate < Slow && step < Steps.Length - 1) Set(step + 1);
            // Finer again only after a long quick stretch, so that it does not swing to and fro.
            else if (good >= 6 && step > 0) Set(step - 1);
        }

        private void Set(int next)
        {
            step = next;
            good = 0;
            settle = 1f;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
                pipeline.renderScale = Steps[step].scale;
            // A visited world opens late, after the page has fetched it.
            if (studio == null) studio = FindAnyObjectByType<StudioScreen>();
            if (studio != null) studio.View.GrassFar = Steps[step].grass;
            Shader.SetGlobalFloat("_WaterDetail", step < 3 ? 1f : 0f);
            Debug.Log($"pace: step {step}, render scale {Steps[step].scale}, grass {Steps[step].grass}");
        }
    }
}
