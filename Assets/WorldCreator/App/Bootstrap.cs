using UnityEngine;
using WorldCreator.Studio;

namespace WorldCreator.App
{
    internal static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start() => StudioScreen.Open();
    }
}
