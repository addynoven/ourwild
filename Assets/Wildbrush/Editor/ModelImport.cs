using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Wildbrush.Editor
{
    /// <summary>
    /// How the adventure's models and their pictures are imported (docs/adventure-models.md). Only for
    /// Features/Scenery/Models/; nothing else is touched.
    /// </summary>
    internal sealed class ModelImport : AssetPostprocessor
    {
        private const string Folder = "Assets/Wildbrush/Features/Scenery/Models/";

        /// <summary>The game cannot read tools/: the cabin part's plan is copied in beside the models.</summary>
        [InitializeOnLoadMethod]
        private static void CabinPlan()
        {
            const string from = "tools/models/cabin/plan.json", to = Folder + "Resources/Models/CabinPlan.json";
            if (!System.IO.File.Exists(from)) return;
            string text = System.IO.File.ReadAllText(from);
            if (System.IO.File.Exists(to) && System.IO.File.ReadAllText(to) == text) return;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to));
            System.IO.File.WriteAllText(to, text);
            AssetDatabase.ImportAsset(to);
        }

        private bool Ours => assetPath.StartsWith(Folder, System.StringComparison.Ordinal);

        public override uint GetVersion() => 3;

        private void OnPreprocessModel()
        {
            if (!Ours) return;
            var model = (ModelImporter)assetImporter;
            model.globalScale = 1f;
            model.useFileScale = true;
            // Has to be said here; a still model just gets no clips.
            model.animationType = ModelImporterAnimationType.Generic;
            model.preserveHierarchy = true; // the names of the LODs survive a file with one object
            model.importCameras = false;
            model.importLights = false;
            model.importBlendShapes = false;
            model.importNormals = ModelImporterNormals.Import; // smooth or hard as the file says
            model.importTangents = ModelImporterTangents.None;
            model.isReadable = false;
            model.meshCompression = ModelImporterMeshCompression.Low; // more would spoil the colours' wind channel
            model.generateSecondaryUV = false;
            // Read so that the names are known; taken off the renderers again below.
            model.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            // The own arms and body are dyed in the game on a copy (PersonClothes); their UVs name the parts.
            if (assetPath.EndsWith("/PlayerArms.fbx", System.StringComparison.Ordinal) || assetPath.EndsWith("/PlayerBody.fbx", System.StringComparison.Ordinal))
            {
                model.isReadable = true;
                model.meshCompression = ModelImporterMeshCompression.Off;
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!Ours) return;
            var model = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
            model.importAnimation = clips.Length > 0;
            foreach (ModelImporterClipAnimation clip in clips) clip.loopTime = Scenery.ModelNames.Loops(clip.name);
            model.clipAnimations = clips;
        }

        /// <summary>The materials' names, and the picture each names, go into the mesh's name.</summary>
        private void OnPostprocessModel(GameObject root)
        {
            if (!Ours) return;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var skin = renderer as SkinnedMeshRenderer;
                Mesh mesh = skin != null ? skin.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null) continue;
                var said = new List<string>();
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null) said.Add("Solid");
                    else said.Add(material.mainTexture != null ? material.name + "=" + material.mainTexture.name : material.name);
                }
                mesh.name = renderer.name.Split(Scenery.ModelNames.Bar)[0] + Scenery.ModelNames.Bar + string.Join(",", said);
                renderer.sharedMaterials = new Material[renderer.sharedMaterials.Length];
            }
        }

        private void OnPreprocessTexture()
        {
            if (!Ours) return;
            var picture = (TextureImporter)assetImporter;
            picture.textureType = TextureImporterType.Default;
            picture.maxTextureSize = 1024;
            picture.mipmapEnabled = true;
            picture.mipMapsPreserveCoverage = true;
            picture.alphaTestReferenceValue = .5f;
            picture.alphaIsTransparency = true;
            picture.isReadable = false;
            picture.wrapMode = TextureWrapMode.Clamp;
            picture.textureCompression = TextureImporterCompression.Compressed;
            bool isIcon = System.IO.Path.GetFileName(assetPath).StartsWith("Icon", System.StringComparison.Ordinal);
            foreach ((string platform, TextureImporterFormat format) in new[]
                     { ("WebGL", TextureImporterFormat.DXT5Crunched), ("Standalone", TextureImporterFormat.BC7) })
            {
                TextureImporterPlatformSettings own = picture.GetPlatformTextureSettings(platform);
                own.overridden = true;
                if (platform == "WebGL")
                {
                    own.maxTextureSize = isIcon ? 256 : 1024;
                    own.format = format;
                    own.crunchedCompression = true;
                    own.compressionQuality = isIcon ? 50 : 75;
                }
                else
                {
                    own.maxTextureSize = 1024;
                    own.format = format;
                    own.compressionQuality = 75;
                }
                picture.SetPlatformTextureSettings(own);
            }
        }
    }
}
