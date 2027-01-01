using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The water of the PC look. The look paints the finished picture by its brightness, which would turn water navy,
    /// so the water is drawn once more after it (Water.shader, pass "PcWater") with colours of its own for the hour.
    /// </summary>
    public static class PcWater
    {
        private readonly struct Row
        {
            public readonly int Deep, Mid, Light, Shallow, Far, Path, Dash;
            public readonly float PathStrength;

            public Row(int deep, int mid, int light, int shallow, int far, int path, float pathStrength, int dash)
            {
                Deep = deep;
                Mid = mid;
                Light = light;
                Shallow = shallow;
                Far = far;
                Path = path;
                PathStrength = pathStrength;
                Dash = dash;
            }
        }

        // The hours of PcRow, in its order: sunrise, day, sunset, night.
        private static readonly Row Sunrise = new Row(0x3a72b2, 0x5a92c8, 0x86b8dc, 0x9cc8d2, 0xd6d4e4, 0xffe8b0, .8f, 0xf6f6ec);
        private static readonly Row Day = new Row(0x1196b6, 0x27b9cc, 0x5cd8d8, 0x8fdcc6, 0xdcfbf6, 0xf2fff2, .3f, 0xecfffb);
        private static readonly Row Sunset = new Row(0x1c4ea6, 0x2e6cc4, 0x5c8ed6, 0x8aa0c4, 0xe6b4be, 0xffcc8c, 1f, 0xffe4d0);
        private static readonly Row Night = new Row(0x07296a, 0x0b468a, 0x1474a2, 0x2a86a0, 0x2c8cbc, 0xb4ecf0, .85f, 0x8edce6);

        // The sky's colour in patches on the water, and how deep it turns at one's feet; by the same hours.
        private static readonly Vector4 Rose = new Vector4(.35f, 0f, .6f, 0f), Feet = new Vector4(0f, .55f, 0f, 0f);

        private static Pass pass;
        private static Camera of;

        public static void Attach(Camera camera)
        {
            of = camera;
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.beginCameraRendering += Begin;
        }

        private static void Begin(ScriptableRenderContext context, Camera camera)
        {
            // "Graphics: light" has the plain water, which in Classic is also the cheaper one; in Dreamy the painted
            // picture would turn it navy, so there it stays.
            if (camera != of || !PcLook.On || PcLook.Simple && !PcLook.Dreaming) return;
            // Classic keeps Water.shader's own colours (PcWater.hlsl, PcClassicFrag).
            if (PcLook.Dreaming) Colours();
            pass ??= new Pass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        /// <summary>The mix of the hours, as <see cref="PcLook"/> mixes them; rain greys it towards a cool blue.</summary>
        private static void Colours()
        {
            float night = Atmosphere.Night, hour = Atmosphere.Hour;
            float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Max((hour - 15.5f) / 2.5f, (9f - hour) / 2f)));
            float rain = Mathf.Clamp01(Shader.GetGlobalVector("_Weather").x);
            var weights = new Vector4(hour < 12f ? down * (1f - night) : 0f, (1f - down) * (1f - night),
                hour < 12f ? 0f : down * (1f - night), night);
            var rainy = Color.Lerp(PcTone.Of(0x50789c), PcTone.Of(0x14406a), night);

            Color Mix(int a, int b, int c, int d) =>
                Color.Lerp((PcTone.Of(a) * weights.x + PcTone.Of(b) * weights.y + PcTone.Of(c) * weights.z + PcTone.Of(d) * weights.w)
                    / Mathf.Max(1e-4f, weights.x + weights.y + weights.z + weights.w), rainy, rain * .6f);
            void Set(string name, Color value, float a)
            {
                value.a = a;
                Shader.SetGlobalVector(name, value);
            }

            Set("_PcWaterDeep", Mix(Sunrise.Deep, Day.Deep, Sunset.Deep, Night.Deep), 1f);
            Set("_PcWaterMid", Mix(Sunrise.Mid, Day.Mid, Sunset.Mid, Night.Mid), 1f);
            Set("_PcWaterLight", Mix(Sunrise.Light, Day.Light, Sunset.Light, Night.Light), 1f);
            Set("_PcWaterShallow", Mix(Sunrise.Shallow, Day.Shallow, Sunset.Shallow, Night.Shallow), 1f);
            Set("_PcWaterFar", Mix(Sunrise.Far, Day.Far, Sunset.Far, Night.Far), 1f);
            float path = Vector4.Dot(weights, new Vector4(Sunrise.PathStrength, Day.PathStrength, Sunset.PathStrength, Night.PathStrength));
            Set("_PcWaterPath", Mix(Sunrise.Path, Day.Path, Sunset.Path, Night.Path), path * (1f - rain));
            Set("_PcWaterRose", Mix(0xd8a0b4, 0x27b9cc, 0xc488ae, 0x0b468a), Vector4.Dot(weights, Rose) * (1f - rain));
            Set("_PcWaterNear", Mix(0x2c5c9c, 0x0a6aa0, 0x163c8c, 0x052058), Vector4.Dot(weights, Feet));
            // The painted mist is only laid out of doors and dry (PcLook.Frame).
            Set("_PcWaterDash", Mix(Sunrise.Dash, Day.Dash, Sunset.Dash, Night.Dash), Weather.Indoors ? 0f : 1f - rain);
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private static readonly ShaderTagId Tag = new ShaderTagId("PcWater");

            private sealed class Data
            {
                public RendererListHandle Water;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var rendering = frame.Get<UniversalRenderingData>();
                var view = frame.Get<UniversalCameraData>();
                var description = new RendererListDesc(Tag, rendering.cullResults, view.camera)
                {
                    renderQueueRange = RenderQueueRange.all,
                    sortingCriteria = SortingCriteria.CommonOpaque,
                };
                using (var builder = graph.AddRasterRenderPass<Data>("PC water", out Data data))
                {
                    data.Water = graph.CreateRendererList(description);
                    builder.UseRendererList(data.Water);
                    // The depth is read, not bound: the shader leaves out what something stands in front of.
                    builder.SetRenderAttachment(resources.activeColorTexture, 0);
                    builder.UseAllGlobalTextures(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data d, RasterGraphContext context) => context.cmd.DrawRendererList(d.Water));
                }
            }
        }
    }
}
