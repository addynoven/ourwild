using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Scenery
{
    /// <summary>Lays Reference/sketch/post.py over everything the camera draws.</summary>
    public sealed class PaintedFilter : ScriptableRenderPass
    {
        /// <summary>To compare pictures with and without the filter.</summary>
        public static bool Off;

        /// <summary>The "light" picture: the painting's colours in one pass, as on a phone.</summary>
        public static bool Plain;

        /// <summary>0 as ever; more and the painting fades out near the eye, so that outlines there stay sharp.</summary>
        public static float NearClear;

        /// <summary>0 as ever; towards 1 the filter's own dark edges and dark front lift.</summary>
        public static float Open;

        /// <summary>How much more they lift while the eye looks down at its own feet, where all the picture is foreground.</summary>
        public static float DownOpen;

        private static bool Depth => !PhoneLook.On && !Plain && Application.platform != RuntimePlatform.WebGLPlayer;

        private readonly Material material;

        private sealed class Data
        {
            public Material Material;
            public TextureHandle Source, Squares, K1, Painted, Mixed, Quarter, QuarterB, Eighth, EighthB, Result;
            public Vector4 Step;
            public float Scale;
        }

        public PaintedFilter()
        {
            material = new Material(Resources.Load<Shader>("Painted"));
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        public static void Attach(Camera camera)
        {
            var filter = new PaintedFilter();
            RenderPipelineManager.beginCameraRendering += (context, rendering) =>
            {
                // Dreamy has its own pass over the picture (PcAirPass).
                if (rendering == camera && !Off && !PcLook.Dreaming)
                {
                    LookFile.Tick();
                    // A phone's one pass does not read the depth, and the web pays too much for it: not asked for there.
                    float near = Depth ? NearClear : 0f;
                    filter.ConfigureInput(near > 0f ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
                    Shader.SetGlobalFloat("_PaintNear", near);
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.4f, .85f, -camera.transform.forward.y));
                    Shader.SetGlobalFloat("_PaintOpen", Mathf.Clamp01(Open + (1f - Open) * DownOpen * down));
                    camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(filter);
                }
            };
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            TextureHandle source = resources.activeColorTexture;
            TextureDesc desc = graph.GetTextureDesc(source);
            int w = desc.width, h = desc.height;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.clearBuffer = false;
            desc.depthBufferBits = 0;
            desc.filterMode = FilterMode.Bilinear;
            desc.wrapMode = TextureWrapMode.Clamp;

            // A phone cannot afford the painting's many reads a pixel: one pass for its colours.
            if (PhoneLook.On || Plain)
            {
                desc.name = "_PaintResult";
                TextureHandle result = graph.CreateTexture(desc);
                using (var builder = graph.AddUnsafePass<Data>("Painted filter", out Data data))
                {
                    data.Material = material;
                    data.Source = source;
                    data.Result = result;
                    builder.UseTexture(source);
                    builder.UseTexture(result, AccessFlags.Write);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((Data d, UnsafeGraphContext context) =>
                    {
                        CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                        CoreUtils.SetRenderTarget(cmd, d.Result);
                        Blitter.BlitTexture(cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, 5);
                    });
                    resources.cameraColor = result;
                }
                return;
            }

            TextureHandle Texture(string name, int divide)
            {
                TextureDesc d = desc;
                d.name = name;
                d.width = Mathf.Max(1, w / divide);
                d.height = Mathf.Max(1, h / divide);
                return graph.CreateTexture(d);
            }

            using (var builder = graph.AddUnsafePass<Data>("Painted filter", out Data data))
            {
                data.Material = material;
                data.Source = source;
                // Half floats: how little a square differs is a very small number.
                TextureDesc exact = desc;
                exact.name = "_PaintSquares";
                exact.colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;
                data.Squares = graph.CreateTexture(exact);
                data.K1 = Texture("_PaintK1", 1);
                data.Painted = Texture("_PaintK2", 1);
                data.Mixed = Texture("_PaintMixed", 1);
                data.Quarter = Texture("_PaintQuarter", 4);
                data.QuarterB = Texture("_PaintQuarterB", 4);
                data.Eighth = Texture("_PaintEighth", 8);
                data.EighthB = Texture("_PaintEighthB", 8);
                data.Result = Texture("_PaintResult", 1);
                data.Scale = Mathf.Max(1f, h / 900f);
                data.Step = new Vector4(data.Scale / w, data.Scale / h);

                builder.UseTexture(data.Source);
                foreach (TextureHandle t in new[] { data.Squares, data.K1, data.Painted, data.Mixed, data.Quarter, data.QuarterB, data.Eighth, data.EighthB })
                    builder.UseTexture(t, AccessFlags.ReadWrite);
                builder.UseTexture(data.Result, AccessFlags.Write);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                if (NearClear > 0f && Depth) builder.UseAllGlobalTextures(true);
                builder.SetRenderFunc((Data d, UnsafeGraphContext context) => Run(d, CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), w, h));
                resources.cameraColor = data.Result;
            }
        }

        private static void Run(Data d, CommandBuffer cmd, int w, int h)
        {
            void Blit(TextureHandle from, TextureHandle to, int pass)
            {
                CoreUtils.SetRenderTarget(cmd, to);
                Blitter.BlitTexture(cmd, from, new Vector4(1, 1, 0, 0), d.Material, pass);
            }

            cmd.SetGlobalVector("_Texel", d.Step);
            // The painting, twice over. Each in two halves: 13 reads a pixel in the place of 25, and the same picture.
            Blit(d.Source, d.Squares, 6);
            Blit(d.Squares, d.K1, 0);
            Blit(d.K1, d.Squares, 6);
            Blit(d.Squares, d.Painted, 0);
            cmd.SetGlobalTexture("_Painted", d.Painted);
            Blit(d.Source, d.Mixed, 1);

            // The soft glaze: a quarter-size copy, blurred.
            cmd.SetGlobalVector("_Texel", new Vector4(1f / w, 1f / h));
            cmd.SetGlobalFloat("_Cut", 0);
            Blit(d.Mixed, d.Quarter, 2);
            Blur(d.Quarter, d.QuarterB, w / 4, h / 4);

            // Bloom: only what is brighter than the cut, an eighth of the size.
            cmd.SetGlobalVector("_Texel", new Vector4(2f / w, 2f / h));
            cmd.SetGlobalFloat("_Cut", .60f);
            Blit(d.Mixed, d.Eighth, 2);
            Blur(d.Eighth, d.EighthB, w / 8, h / 8);

            cmd.SetGlobalTexture("_Bloom", d.Eighth);
            cmd.SetGlobalTexture("_Glaze", d.Quarter);
            Blit(d.Mixed, d.Result, 4);

            void Blur(TextureHandle a, TextureHandle b, int width, int height)
            {
                cmd.SetGlobalVector("_Along", new Vector4(d.Scale / width, 0));
                Blit(a, b, 3);
                cmd.SetGlobalVector("_Along", new Vector4(0, d.Scale / height));
                Blit(b, a, 3);
            }
        }
    }
}
