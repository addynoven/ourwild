#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Pictures of made worlds: <c>-worlds folder</c>. One of each kind, the island with a lagoon, each from
    /// above and from its start at eye level, at the same hour. Silent; never touches a saved world.
    /// </summary>
    internal sealed class WorldStills : MonoBehaviour
    {
        private const int Step = 30, Seed = 4821;
        private StudioScreen studio;
        private string folder;

        public static void Start(StudioScreen studio, string folder)
        {
            var stills = studio.gameObject.AddComponent<WorldStills>();
            stills.studio = studio;
            stills.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Step;
            Time.captureDeltaTime = 1f / Step;
            Scripted.TakeOver();
            studio.Quiet = true;
            yield return Wait(2f);
            var kinds = new[]
            {
                WorldKind.Valley, WorldKind.Island, WorldKind.Lakes, WorldKind.Mountains, WorldKind.Coast, WorldKind.DeepWoods
            };
            for (int i = 0; i < kinds.Length; i++)
            {
                WorldCode code = WorldCode.Of(kinds[i], Seed);
                if (kinds[i] == WorldKind.Island) code.Shape = IslandShape.Lagoon;
                studio.Replace(WorldMaker.Make(code));
                studio.World.Hour = 15f;
                studio.World.Stopped = true;
                Debug.Log($"world {i}: {kinds[i]} {code}");
                studio.Orbit.Place(0f, 40f, 300f, new Vector3(0f, 0f, -20f));
                studio.ShowWorld();
                yield return Wait(2f);
                yield return Picture($"{i}-{kinds[i]}-above");
                studio.StepIn();
                while (studio.Moving) yield return null;
                yield return Wait(3f);
                yield return Picture($"{i}-{kinds[i]}-eye");
            }
            Application.Quit();
        }

        private static IEnumerator Wait(float seconds)
        {
            for (int i = 0; i < seconds * Step; i++) yield return null;
        }

        private IEnumerator Picture(string name)
        {
            while (studio.View.Waiting > 0) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            Destroy(shot);
        }
    }
}
#endif
