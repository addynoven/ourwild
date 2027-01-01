using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Scenery
{
    /// <summary>The PC look over the finished picture: the fog marched at half size, bloom and the grade (PcAir.shader).</summary>
    public sealed class PcAirPass : ScriptableRenderPass
    {
        private readonly Material material;

        private sealed class Data
        {
            public Material Material;
            public TextureHandle Source, Fog, Mixed, Quarter, QuarterB, Eighth, EighthB, Soft, SoftB, Result, Painted;
            public int Width, Height;
            public float Row;
        }

        /// <summary>How much of the picture is the painted row of this hour; the rest is the graded look.</summary>
        public float Row;

        public PcAirPass()
        {
            material = new Material(Resources.Load<Shader>("PcAir"));
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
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
            desc.colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;

            TextureHandle Texture(string name, int divide)
            {
                TextureDesc d = desc;
                d.name = name;
                d.width = Mathf.Max(1, w / divide);
                d.height = Mathf.Max(1, h / divide);
                return graph.CreateTexture(d);
            }

            using (var builder = graph.AddUnsafePass<Data>("PC air", out Data data))
            {
                data.Material = material;
                data.Source = source;
                data.Width = w;
                data.Height = h;
                data.Fog = Texture("_PcFogHalf", 2);
                data.Mixed = Texture("_PcMixed", 1);
                data.Quarter = Texture("_PcQuarter", 4);
                data.QuarterB = Texture("_PcQuarterB", 4);
                data.Eighth = Texture("_PcEighth", 8);
                data.EighthB = Texture("_PcEighthB", 8);
                data.Soft = Texture("_PcSoftA", 4);
                data.SoftB = Texture("_PcSoftB", 4);
                data.Result = Texture("_PcResult", 1);
                data.Painted = Texture("_PcPainted", 1);
                data.Row = Row;
                builder.UseTexture(data.Painted, AccessFlags.ReadWrite);
                builder.UseTexture(source);
                foreach (TextureHandle t in new[] { data.Fog, data.Mixed, data.Quarter, data.QuarterB, data.Eighth, data.EighthB, data.Soft, data.SoftB })
                    builder.UseTexture(t, AccessFlags.ReadWrite);
                builder.UseTexture(data.Result, AccessFlags.ReadWrite);
                builder.UseAllGlobalTextures(true);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((Data d, UnsafeGraphContext context) => Run(d, CommandBufferHelpers.GetNativeCommandBuffer(context.cmd)));
                resources.cameraColor = data.Result;
            }
        }

        private static void Run(Data d, CommandBuffer cmd)
        {
            int w = d.Width, h = d.Height;
            void Blit(TextureHandle from, TextureHandle to, int pass)
            {
                CoreUtils.SetRenderTarget(cmd, to);
                Blitter.BlitTexture(cmd, from, new Vector4(1, 1, 0, 0), d.Material, pass);
            }
            void Blur(TextureHandle a, TextureHandle b, int width, int height)
            {
                cmd.SetGlobalVector("_PcAlong", new Vector4(1f / width, 0));
                Blit(a, b, 3);
                cmd.SetGlobalVector("_PcAlong", new Vector4(0, 1f / height));
                Blit(b, a, 3);
            }

            if (PcDump.Wanted != null) PcDump.Take(cmd, d.Material, d.Source, w, h);
            if (d.Row < 1f) Graded(d, cmd);
            if (d.Row <= 0f) return;

            // The painted row takes the whole picture over; between two hours it is laid over the graded one.
            Blit(d.Source, d.Painted, 6);
            cmd.SetGlobalVector("_PcTexel", new Vector4(1f / w, 1f / h));
            Blit(d.Painted, d.Quarter, 7);
            cmd.SetGlobalVector("_PcTexel", new Vector4(4f / w, 4f / h));
            cmd.SetGlobalFloat("_PcCut", 0f);
            Blit(d.Quarter, d.Eighth, 2);
            Blur(d.Eighth, d.EighthB, w / 8, h / 8);
            Blur(d.Eighth, d.EighthB, w / 24, h / 24);
            cmd.SetGlobalTexture("_PcBloom", d.Eighth);
            cmd.SetGlobalFloat("_PcWeight", d.Row);
            Blit(d.Painted, d.Result, 8);
        }

        private static void Graded(Data d, CommandBuffer cmd)
        {
            int w = d.Width, h = d.Height;
            void Blit(TextureHandle from, TextureHandle to, int pass)
            {
                CoreUtils.SetRenderTarget(cmd, to);
                Blitter.BlitTexture(cmd, from, new Vector4(1, 1, 0, 0), d.Material, pass);
            }
            void Blur(TextureHandle a, TextureHandle b, int width, int height)
            {
                cmd.SetGlobalVector("_PcAlong", new Vector4(1f / width, 0));
                Blit(a, b, 3);
                cmd.SetGlobalVector("_PcAlong", new Vector4(0, 1f / height));
                Blit(b, a, 3);
            }

            Blit(d.Source, d.Fog, 0);
            cmd.SetGlobalVector("_PcTexel", new Vector4(1f / (w / 2), 1f / (h / 2)));
            cmd.SetGlobalTexture("_PcFogMap", d.Fog);
            Blit(d.Source, d.Mixed, 1);

            cmd.SetGlobalVector("_PcTexel", new Vector4(1f / w, 1f / h));
            cmd.SetGlobalFloat("_PcCut", 0f);
            Blit(d.Mixed, d.Soft, 2);
            Blur(d.Soft, d.SoftB, w / 4, h / 4);
            cmd.SetGlobalFloat("_PcCut", .55f);
            Blit(d.Mixed, d.Quarter, 2);
            Blur(d.Quarter, d.QuarterB, w / 4, h / 4);
            cmd.SetGlobalVector("_PcTexel", new Vector4(4f / w, 4f / h));
            cmd.SetGlobalFloat("_PcCut", 0f);
            Blit(d.Quarter, d.Eighth, 2);
            Blur(d.Eighth, d.EighthB, w / 8, h / 8);

            cmd.SetGlobalTexture("_PcBloom", d.Eighth);
            cmd.SetGlobalTexture("_PcSoft", d.Soft);
            Blit(d.Mixed, d.Result, 4);
        }
    }
}
