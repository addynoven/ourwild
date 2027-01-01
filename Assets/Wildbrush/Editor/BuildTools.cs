using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Editor
{
    /// <summary>Project set-up and the Linux build, so both can be repeated.</summary>
    public static class BuildTools
    {
        private const string Scene = "Assets/Scenes/World.unity";

        [MenuItem("Wildbrush/Set Up Project")]
        public static void SetUp()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            PlayerSettings.productName = "Ourwild";
            PlayerSettings.companyName = "Ourwild";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "org.wildbrush.wildbrush");
            PlayerSettings.colorSpace = ColorSpace.Gamma; // the sketch mixes its colours as written
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Wildbrush/Editor/Icon/ourwild.png");
            if (icon == null) throw new System.Exception("The app's icon is missing");
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build for a browser, in Builds/web.</summary>
        [MenuItem("Wildbrush/Build Web")]
        public static void BuildWeb()
        {
            SetUp();
            var web = UnityEditor.Build.NamedBuildTarget.WebGL;
            PlayerSettings.WebGL.template = "PROJECT:Wildbrush";
            // A plain static host sends no Content-Encoding, so the loader unpacks by itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            // A broken save is caught and starts a new world, so exceptions must work.
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            WebSounds();

            // Another folder by argument, so that a check does not replace the published build.
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-webFolder");
            string folder = Path.GetFullPath(at >= 0 && at + 1 < args.Length ? args[at + 1] : "Builds/web");
            if (Directory.Exists(folder)) Directory.Delete(folder, true); // hashed names would pile up
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = folder,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Web build failed");

            // The page counts the download in megabytes.
            long bytes = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(folder, "Build"))) bytes += new FileInfo(file).Length;
            string page = Path.Combine(folder, "index.html");
            File.WriteAllText(page, File.ReadAllText(page).Replace("__MEGABYTES__",
                (bytes / 1e6).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)));
            Debug.Log($"Web build: {bytes} bytes to download");
        }

        /// <summary>
        /// The browser's own settings for every sound, the other builds keep theirs: lower AAC quality (and
        /// 22.05 kHz on long loops), and the long ones stay packed in memory (unpacked, a minute takes some ten megabytes).
        /// </summary>
        private static void WebSounds()
        {
            const float Long = 5f; // seconds
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Wildbrush" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (importer == null || clip == null) continue;
                bool longClip = clip.length > Long;
                AudioImporterSampleSettings web = importer.defaultSampleSettings;
                web.compressionFormat = AudioCompressionFormat.AAC; // what a browser plays
                web.quality = longClip ? .2f : .35f;
                web.sampleRateSetting = longClip ? AudioSampleRateSetting.OverrideSampleRate : AudioSampleRateSetting.OptimizeSampleRate;
                web.sampleRateOverride = 22050;
                web.loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                if (importer.ContainsSampleSettingsOverride("WebGL") && importer.GetOverrideSampleSettings("WebGL").Equals(web)) continue;
                importer.SetOverrideSampleSettings("WebGL", web);
                importer.SaveAndReimport();
            }
        }

        /// <summary>Every shader of ours through Unity's own compiler for OpenGL, one after the other in two and a half
        /// minutes. A build with a broken one still ends as a success, with a game without trees: look for "Shader error".</summary>
        [MenuItem("Wildbrush/Check Shaders")]
        public static void CheckShaders()
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Wildbrush" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) { bad.Add(path + ": does not load"); continue; }
                ShaderData data = ShaderUtil.GetShaderData(shader);
                for (int s = 0; s < data.SubshaderCount; s++)
                    for (int p = 0; p < data.GetSubshader(s).PassCount; p++)
                    {
                        ShaderData.VariantCompileInfo made = data.GetSubshader(s).GetPass(p).CompileVariant(UnityEditor.Rendering.ShaderType.Vertex,
                            System.Array.Empty<string>(), UnityEditor.Rendering.ShaderCompilerPlatform.OpenGLCore, BuildTarget.StandaloneLinux64);
                        if (made.Success) continue;
                        string why = made.Messages != null && made.Messages.Length > 0 ? made.Messages[0].message : "no message";
                        bad.Add($"{path} pass {p}: {why}");
                    }
            }
            Debug.Log($"Shaders checked: {bad.Count} broken");
            if (bad.Count > 0) throw new System.Exception("Broken shaders:\n" + string.Join("\n", bad));
        }

        [MenuItem("Wildbrush/Build Linux")]
        public static void BuildLinux()
        {
            SetUp();
            // The game runs in OpenGL on Linux; making every shader for a second kind of graphics as well took half the build.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.OpenGLCore });
            // For runs with -cost (Studio/Cost.cs): the times of the main thread, the render thread and the graphics card.
            PlayerSettings.enableFrameTimingStats = true;
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-linuxFolder");
            // The other builds may be in use.
            string folder = Path.GetFullPath(at >= 0 && at + 1 < args.Length ? args[at + 1] : "Builds/alive");
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Path.Combine(folder, "Ourwild.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Linux build failed");
        }

        [MenuItem("Wildbrush/Build Windows")]
        public static void BuildWindows()
        {
            SetUp();
            // From Linux only Mono can be built for Windows.
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-windowsFolder");
            string folder = Path.GetFullPath(at >= 0 && at + 1 < args.Length ? args[at + 1] : "Builds/windows");
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Path.Combine(folder, "Ourwild.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build failed");
        }
    }
}
