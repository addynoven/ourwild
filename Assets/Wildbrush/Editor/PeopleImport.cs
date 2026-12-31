using UnityEditor;
using UnityEngine;

namespace Wildbrush.Editor
{
    /// <summary>
    /// How the friends' model is imported: Humanoid, so that its movements go onto any other person too.
    /// Only for Together/Resources/People/.
    /// </summary>
    internal sealed class PeopleImport : AssetPostprocessor
    {
        private const string Folder = "Assets/Wildbrush/Features/Adventure/Play/Together/Resources/People/";

        private bool Ours => assetPath.StartsWith(Folder, System.StringComparison.Ordinal);

        public override uint GetVersion() => 3;

        private void OnPreprocessModel()
        {
            if (!Ours) return;
            var model = (ModelImporter)assetImporter;
            model.globalScale = 1f;
            model.useFileScale = true;
            model.animationType = ModelImporterAnimationType.Human;
            model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            model.optimizeGameObjects = false; // the game reads and moves bones
            model.importCameras = false;
            model.importLights = false;
            model.importBlendShapes = false;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = ModelImporterTangents.None;
            model.isReadable = true; // a second of the same person gets the mesh with another jacket
            model.meshCompression = ModelImporterMeshCompression.Off; // the UVs name the dyed parts
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        /// <summary>The portraits, for choosing who to be: flat pictures with a see-through ground.</summary>
        private void OnPreprocessTexture()
        {
            if (!Ours) return;
            var picture = (TextureImporter)assetImporter;
            picture.textureType = TextureImporterType.Default;
            picture.alphaIsTransparency = true;
            picture.mipmapEnabled = false;
            picture.wrapMode = TextureWrapMode.Clamp;
            picture.maxTextureSize = 256;
            TextureImporterPlatformSettings web = picture.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 256;
            web.format = TextureImporterFormat.DXT5Crunched;
            web.crunchedCompression = true;
            web.compressionQuality = 50;
            picture.SetPlatformTextureSettings(web);
        }

        private void OnPreprocessAnimation()
        {
            if (!Ours) return;
            var model = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.loopTime = !clip.name.EndsWith("PickUp", System.StringComparison.Ordinal);
                // The game moves the friend; the clip keeps its own heights and turns of the hips.
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
            }
            model.clipAnimations = clips;
        }
    }
}
