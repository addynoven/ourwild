using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Wildbrush.Studio
{
    /// <summary>
    /// Brushes by link, in the browser. BrushShare.jslib does the talking with the server and shows the
    /// link; here a brush that arrives (?b=id) is checked as any recipe file is, and opens the brush maker.
    /// The page calls it by the name "BrushShare".
    /// </summary>
    public sealed class BrushShare : MonoBehaviour
    {
        private const string Name = "BrushShare";
        private static BrushRecipe waiting;

        /// <summary>The brush the page's address brought, once checked; null if none.</summary>
        public static BrushRecipe Arrived { get; private set; }

        /// <summary>The arrived brush, once, for the page that shows it.</summary>
        internal static BrushRecipe TakeArrival()
        {
            BrushRecipe recipe = waiting;
            waiting = null;
            return recipe;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WildBrushLink(string receiver);
        [DllImport("__Internal")] private static extern void WildBrushShare(string recipe, string name);
        [DllImport("__Internal")] private static extern void WildBrushReport();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Make()
        {
            var go = new GameObject(Name, typeof(BrushShare));
            DontDestroyOnLoad(go);
            WildBrushLink(Name);
        }

        public static void Share(BrushRecipe recipe) => WildBrushShare(BrushFile.Write(recipe), recipe.Name);
        public static void Report() => WildBrushReport();
        [DllImport("__Internal")] private static extern void WildBrushCopy(string text);
        /// <summary>To the clipboard; in the browser Unity's own does not reach it.</summary>
        public static void Copy(string text) => WildBrushCopy(text);
#else
        /// <summary>The app's sharing, where there is no page.</summary>
        internal static AppSharing InApp;

        public static void Share(BrushRecipe recipe)
        {
            if (InApp != null) InApp.ShareBrush(recipe);
        }

        /// <summary>A brush that came by a link into the app: checked as any is, then shown.</summary>
        internal static void Arrive(string recipe)
        {
            var carrier = new GameObject(Name, typeof(BrushShare));
            DontDestroyOnLoad(carrier);
            carrier.GetComponent<BrushShare>().Visit(recipe);
        }

        public static void Report() { }
        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;
#endif

        /// <summary>From the page: the recipe of the brush in the address.</summary>
        public void Visit(string text)
        {
            BrushRecipe recipe = BrushFile.Read(text, new List<string>());
            if (recipe == null)
            {
                Debug.LogWarning("The shared brush could not be read.");
                return;
            }
            Arrived = waiting = recipe;
        }

        /// <summary>From the page: 0 while a box of the page is up, 1 when the keys are the game's.</summary>
        public void Keys(int game)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = game != 0;
#endif
        }

        private void Update()
        {
            if (waiting == null) return;
            // The studio is there only once the pictures are painted.
            var studio = FindAnyObjectByType<StudioScreen>();
            if (studio != null) studio.OpenBrushMaker();
        }
    }
}
