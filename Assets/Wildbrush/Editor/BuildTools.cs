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
            PlayerSettings.productName = "Wildbrush";
            PlayerSettings.companyName = "Wildbrush Studio";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "org.wildbrush.wildbrush");
            PlayerSettings.colorSpace = ColorSpace.Gamma; // the sketch mixes its colours as written
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Wildbrush/Build Linux")]
        public static void BuildLinux()
        {
            SetUp();
            string folder = Path.GetFullPath("Builds/alive"); // the other builds may be in use
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Path.Combine(folder, "Wildbrush.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Linux build failed");
        }
    }
}
