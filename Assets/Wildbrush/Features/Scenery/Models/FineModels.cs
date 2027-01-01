using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The finer models for PC: a folder "Fine" beside today's files, with the same names. The browser, Android
    /// and the "light" picture keep today's.
    /// </summary>
    public static class FineModels
    {
        public static bool On => !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer
                                 && PictureChoice.Wanted != Picture.Light;

        /// <summary>The Resources path of a model: the fine one where it is on and there is one.</summary>
        public static string Path(string folder, string name) =>
            On && Resources.Load<GameObject>(folder + "/Fine/" + name) != null ? folder + "/Fine/" + name : folder + "/" + name;
    }
}
