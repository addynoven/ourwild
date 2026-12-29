using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Scenery
{
    /// <summary>The sky, the fog and the painted filter. All colour lives in the shaders (Air.hlsl).</summary>
    public static class Atmosphere
    {
        /// <summary>Fog begins this far off when standing on the ground.</summary>
        public const float FogStart = 7f, FogDensity = .0215f;

        public static void Build(Camera camera)
        {
            RenderSettings.skybox = new Material(Resources.Load<Shader>("Sky"));
            RenderSettings.fog = false; // the shaders do their own coloured haze
            RenderSettings.ambientMode = AmbientMode.Flat;

            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            PaintedFilter.Attach(camera);
            Fog(0f);
        }

        /// <summary>Seen from above, the fog starts further off and lies thinner.</summary>
        public static void Fog(float above, float distance = 0f)
        {
            Shader.SetGlobalFloat("_FogStart", Mathf.Lerp(FogStart, distance * .75f, above));
            Shader.SetGlobalFloat("_FogDensity", Mathf.Lerp(FogDensity, FogDensity * .27f, above));
            Shader.SetGlobalFloat("_NearShade", 1f - above); // the dark foreground belongs to the ground
        }
    }
}
