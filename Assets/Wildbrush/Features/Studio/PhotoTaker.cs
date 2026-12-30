using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Studio
{
    /// <summary>The camera's view alone, without words or buttons, at least 1920 wide.</summary>
    internal static class PhotoTaker
    {
        private const int PhotoWidth = 1920, WidestPhoto = 4096;

        public static IEnumerator Take(Camera view, StudioScreen studio, Action<byte[]> done)
        {
            studio.Shutter = true;
            int most = Mathf.Min(WidestPhoto, SystemInfo.maxTextureSize);
            float width = Mathf.Max(PhotoWidth, Screen.width), height = width * Screen.height / Screen.width;
            float fit = Mathf.Min(1f, most / Mathf.Max(width, height));
            int w = Mathf.RoundToInt(width * fit), h = Mathf.RoundToInt(height * fit);
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            // A slow machine draws coarser while playing; a photo is taken at full sharpness.
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float scale = pipeline != null ? pipeline.renderScale : 1f;
            if (pipeline != null) pipeline.renderScale = 1f;
            view.targetTexture = target;
            yield return null;
            yield return new WaitForEndOfFrame();
            RenderTexture.active = target;
            var picture = new Texture2D(w, h, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            view.targetTexture = null;
            if (pipeline != null) pipeline.renderScale = scale;
            studio.Shutter = false;
            done(picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
            target.Release();
            UnityEngine.Object.Destroy(target);
        }
    }
}
