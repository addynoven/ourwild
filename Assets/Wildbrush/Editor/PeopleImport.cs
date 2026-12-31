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

        public override uint GetVersion() => 1;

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
            model.isReadable = true; // each seat gets the mesh in its own colours
            model.meshCompression = ModelImporterMeshCompression.Off; // the UVs name the dyed parts
            model.materialImportMode = ModelImporterMaterialImportMode.None;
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
