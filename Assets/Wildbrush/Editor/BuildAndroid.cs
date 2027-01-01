#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Editor
{
    /// <summary>
    /// The Android app as a Gradle project, never a finished APK: Gradle runs only through safe-gradle
    /// (tools/android.sh). Needs -buildTarget Android.
    /// </summary>
    public static class BuildAndroid
    {
        public const string Id = "com.addynoven.ourwild";
        /// <summary>The folder of tools/icon the app wears (the logo; the others are drawn by make.py).</summary>
        public const string IconChoice = "ourwild";

        public static void Export()
        {
            BuildTools.SetUp();
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, Id);
            PlayerSettings.productName = "Ourwild";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // 29, Android 10: photos and files go to the gallery and Downloads without any permission.
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;
            // The same as the browser build, which is known to look like the desktop.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            AssetDatabase.SaveAssets();

            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-androidFolder");
            string folder = Path.GetFullPath(at >= 0 && at + 1 < args.Length ? args[at + 1] : "Builds/android");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            // The speed test reads the graphics chip's time; the store's app does not pay for counting it.
            bool test = System.Array.IndexOf(args, "-speedTest") >= 0, counted = PlayerSettings.enableFrameTimingStats;
            PlayerSettings.enableFrameTimingStats = test;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/World.unity" },
                locationPathName = folder,
                target = BuildTarget.Android,
                options = BuildOptions.None,
                // A test app has the speed test in its settings; the store's bundle never does.
                extraScriptingDefines = test ? new[] { "WILDBRUSH_SPEEDTEST" } : null
            });
            PlayerSettings.enableFrameTimingStats = counted;
            AssetDatabase.SaveAssets();
            Debug.Log($"Export {report.summary.result}: {report.summary.totalErrors} errors");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Android export failed");
        }
    }

    /// <summary>What the manifest needs beyond Unity's: the app's own links, and no other permission.</summary>
    internal sealed class WildManifest : IPostGenerateGradleAndroidProject
    {
        private const string Android = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(file);
            foreach (XmlElement activity in manifest.SelectNodes("/manifest/application/activity"))
            {
                XmlElement filter = manifest.CreateElement("intent-filter");
                void Add(string tag, string name, string value)
                {
                    XmlElement made = manifest.CreateElement(tag);
                    made.SetAttribute(name, Android, value);
                    filter.AppendChild(made);
                }
                Add("action", "name", "android.intent.action.VIEW");
                Add("category", "name", "android.intent.category.DEFAULT");
                Add("category", "name", "android.intent.category.BROWSABLE");
                Add("data", "scheme", "wildbrush");
                Add("data", "scheme", "ourwild");
                activity.AppendChild(filter);
            }
            manifest.Save(file);
            Icon(Path.Combine(path, "../launcher/src/main/res"));
        }

        /// <summary>
        /// Our adaptive icon with its one-colour layer, over Unity's (tools/icon). Unity runs this for the
        /// library's folder; the icon is the launcher's.
        /// </summary>
        private static void Icon(string res)
        {
            string from = Path.GetFullPath("tools/icon/" + BuildAndroid.IconChoice);
            string drawable = Path.Combine(res, "drawable-nodpi"), anydpi = Path.Combine(res, "mipmap-anydpi-v26");
            Directory.CreateDirectory(drawable);
            Directory.CreateDirectory(anydpi);
            foreach (string layer in new[] { "back", "fore", "mono" })
                File.Copy(Path.Combine(from, layer + ".png"), Path.Combine(drawable, "wild_" + layer + ".png"), true);
            const string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                               "<adaptive-icon xmlns:android=\"http://schemas.android.com/apk/res/android\">\n" +
                               "  <background android:drawable=\"@drawable/wild_back\"/>\n" +
                               "  <foreground android:drawable=\"@drawable/wild_fore\"/>\n" +
                               "  <monochrome android:drawable=\"@drawable/wild_mono\"/>\n" +
                               "</adaptive-icon>\n";
            foreach (string name in new[] { "app_icon.xml", "app_icon_round.xml" })
                File.WriteAllText(Path.Combine(anydpi, name), xml);
        }
    }
}
#endif
