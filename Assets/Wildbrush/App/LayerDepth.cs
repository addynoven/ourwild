#if !UNITY_WEBGL || UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.App
{
    /// <summary>
    /// Writes the distances of what a camera drew into a float picture. It reads the depth the pictures themselves
    /// were drawn with, so that everything that wrote depth is in it, with or without a pass of its own for that.
    /// </summary>
    internal sealed class LayerDepth : ScriptableRenderPass
    {
        private readonly Material material;
        private RTHandle handle;

        private sealed class Data
        {
            public Material Material;
            public TextureHandle Source, Target;
        }

        public RenderTexture Target { get; private set; }
        /// <summary>How many times it has written.</summary>
        public int Taken { get; private set; }

        private LayerDepth()
        {
            material = new Material(Resources.Load<Shader>("LayerDepth"));
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
            requiresIntermediateTexture = true;
        }

        public static LayerDepth Attach(Camera camera)
        {
            var pass = new LayerDepth();
            RenderPipelineManager.beginCameraRendering += (context, rendering) =>
            {
                if (rendering == camera && pass.Target != null) camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
            };
            return pass;
        }

        public void Size(int width, int height)
        {
            Release();
            if (width == 0) return;
            Target = new RenderTexture(width, height, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point };
            Target.Create();
            handle = RTHandles.Alloc(Target);
        }

        private void Release()
        {
            if (Target == null) return;
            handle.Release();
            Target.Release();
            Object.Destroy(Target);
            Target = null;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            TextureHandle target = graph.ImportTexture(handle);
            using (var builder = graph.AddRasterRenderPass<Data>("Layer distances", out Data data))
            {
                data.Material = material;
                data.Source = resources.activeDepthTexture;
                data.Target = target;
                builder.UseTexture(data.Source);
                builder.SetRenderAttachment(target, 0);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((Data d, RasterGraphContext context) =>
                {
                    // Turned over when the two are stored the other way up.
                    bool flip = context.GetTextureUVOrigin(in d.Source) != context.GetTextureUVOrigin(in d.Target);
                    Blitter.BlitTexture(context.cmd, d.Source, flip ? new Vector4(1, -1, 0, 1) : new Vector4(1, 1, 0, 0), d.Material, 0);
                });
            }
            Taken++;
        }
    }
}
#endif
