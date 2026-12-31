using System;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// Asks no more of the computer than is seen. Title, menus and pages run at 30 frames a second. A window not
    /// in front, minimised, or a hidden tab draws nothing at all, and runs at 15 (30 while together with friends,
    /// since messages go in Update). A page over an adventure stands before a held picture of the land, taken
    /// anew once a second.
    /// </summary>
    internal sealed class Calm : MonoBehaviour
    {
        private const int PageFps = 30, AwayFps = 15, Never = 1000000;
        private const float FindEvery = .25f, HeldFor = 1f;
        private static readonly string[] ByItself =
        {
            "-auto", "-walk", "-look", "-chop", "-ways", "-pair", "-lead", "-trial",
            "-title", "-titleviews", "-tour", "-stills", "-seastills", "-film",
            "-shots", "-pages", "-worlds", "-map", "-seasons", "-proof", "-fps", "-sights"
        };

        /// <summary>Set by -measure: as if another window were in front.</summary>
        public static bool PretendAway;

        private StudioScreen studio;
        private int normalFps = 60;
        private float nextFind, shotAt;
        private RenderTexture held;
        private Camera holding;
        private int mask;
        private bool shown;

        /// <summary>A run that plays or takes pictures by itself: no limits of the player's apply to it.</summary>
        public static bool Scripted()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < ByItself.Length; i++)
                if (Array.IndexOf(args, ByItself[i]) >= 0) return true;
            return false;
        }

        /// <summary>Not in scripted runs, nor on a phone, which stops by itself when put away.</summary>
        public static void Attach(GameObject host, int normalFps)
        {
            if (Application.platform == RuntimePlatform.Android || Scripted()) return;
            Calm calm = host.AddComponent<Calm>();
            calm.normalFps = normalFps > 0 ? normalFps : 60;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (studio == null && now >= nextFind)
            {
                studio = FindAnyObjectByType<StudioScreen>();
                nextFind = now + FindEvery;
            }
            bool loading = TitleScreen.Up && !ShaderWarm.Done || studio != null && studio.Settling && !studio.Backdrop;
            // In the browser only a hidden tab counts: the game loses focus to the page's own buttons.
            bool away = !loading && ((WebPage.InBrowser ? WebPage.Hidden : !Application.isFocused) || PretendAway);
            bool page = TitleScreen.Up || studio != null && studio.PageOpen;

            int wanted = loading ? normalFps : page ? PageFps : normalFps;
            if (away)
            {
                // Valley.Session is internal to Wildbrush.Adventure.Play; Phase covers active sessions.
                bool together = Valley.Phase != ValleyPhase.None && Valley.Phase != ValleyPhase.Over;
                wanted = together ? PageFps : AwayFps;
            }
            wanted = Mathf.Min(wanted, PictureChoice.Frames, PictureChoice.Cap);
            if (Application.targetFrameRate != wanted) Application.targetFrameRate = wanted;

            // The editor and runs without a window are never "in front": they go on drawing.
            bool still = away && (PretendAway || !Application.isEditor && !Application.isBatchMode);
            OnDemandRendering.renderFrameInterval = still ? Never : 1;

            bool hold = !away && !loading && !TitleScreen.Up && studio != null && studio.PaperOpen && studio.Walker != null;
            if (hold) Hold(now);
            else LetGo();
            PictureChoice.Resting = still || shown;
        }

        /// <summary>The land is drawn once into a picture, and then not at all until the next.</summary>
        private void Hold(float now)
        {
            Camera camera = holding != null ? holding : Camera.main;
            if (camera == null) return;
            if (holding == null)
            {
                holding = camera;
                mask = camera.cullingMask;
                shotAt = 0f;
            }
            if (held == null || held.width != Screen.width || held.height != Screen.height)
            {
                if (held != null) held.Release();
                held = new RenderTexture(Screen.width, Screen.height, 24);
                shotAt = 0f;
            }
            bool shoot = now - shotAt >= HeldFor;
            if (shoot) shotAt = now;
            camera.targetTexture = shoot ? held : null;
            camera.cullingMask = shoot ? mask : 0;
            PaintedFilter.Off = !shoot;
            shown = true;
        }

        private void LetGo()
        {
            if (holding != null)
            {
                holding.targetTexture = null;
                holding.cullingMask = mask;
                PaintedFilter.Off = false;
                holding = null;
            }
            if (held != null)
            {
                held.Release();
                Destroy(held);
                held = null;
            }
            shown = false;
        }

        private void OnGUI()
        {
            if (!shown || held == null || Event.current.type != EventType.Repaint) return;
            // Behind every page.
            GUI.depth = 1000;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), held, ScaleMode.StretchToFill, false);
        }

        private void OnDestroy()
        {
            LetGo();
            OnDemandRendering.renderFrameInterval = 1;
        }
    }
}
