using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// The game's side of sharing, for the browser: it hands the page the world as a file, opens a
    /// visited one, keeps and brings back the player's own, and takes photos. The page (share.js) calls
    /// it by the name "Share" and does all the talking to the server.
    /// </summary>
    public sealed class ShareBridge : MonoBehaviour
    {
        private Kit kit;
        private Camera view;
        private string own;
        private StudioScreen studio;
        private bool taking;
        private bool? mayShare;

        /// <summary>The title stands over the game: the page offers nothing of the world behind it.</summary>
        public static bool AtTitle { get; set; }

        private bool CanShare => !AtTitle && studio != null && studio.May(Explore.Power.ShareWorld);

        private void TellShare()
        {
            bool may = CanShare;
            if (may == mayShare) return;
            mayShare = may;
            WebPage.MayShare(may);
        }

        /// <param name="title">Puts the title over the player's own world and calls the given action once it can be
        /// clicked. A visit by link never gets it.</param>
        public static void Open(Kit kit, Camera camera, string own, Action<StudioScreen, Action> title = null)
        {
            var bridge = new GameObject("Share").AddComponent<ShareBridge>();
            bridge.kit = kit;
            bridge.view = camera;
            bridge.own = own;
            if (WebPage.VisitingBay)
            {
                bridge.studio = StudioScreen.Open(kit, camera, own, true, Bay.Make());
                bridge.Ready();
            }
            else if (WebPage.Visiting) WebPage.AwaitWorld();
            else
            {
                bridge.studio = StudioScreen.Open(kit, camera, own);
                // A link to a brush opens the brush maker at once, as a link to a world opens the world.
                if (title == null || BringsBrush(Application.absoluteURL)) bridge.Ready();
                else title(bridge.studio, bridge.Ready);
            }
        }

        private static bool BringsBrush(string address) =>
            address != null && (address.Contains("?b=") || address.Contains("&b="));

        private void Ready()
        {
            Ask();
            TellShare();
            WebPage.Ready();
        }

        // Temporary files stay in memory in a browser: a visited world is never kept unasked.
        private static string Passing => Path.Combine(Application.temporaryCachePath, "passing.wild");

        /// <summary>From the page: the file of the world that was asked for, as base64.</summary>
        public void Visit(string file)
        {
            if (studio != null) return;
            WorldData world = null;
            bool newer = false;
            try
            {
                File.WriteAllBytes(Passing, Convert.FromBase64String(file));
                newer = WorldStore.IsNewer(Passing);
                if (!newer) world = WorldStore.Load(Passing);
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Debug.LogWarning("Could not read the visited world: " + e.Message);
            }
            if (world == null)
            {
                WebPage.VisitFailed(newer);
                return;
            }
            studio = StudioScreen.Open(kit, view, own, true, world);
            Ready();
        }

        /// <summary>From the page: the world as it should open for a friend.</summary>
        public void Gather()
        {
            if (!CanShare) return;
            WorldStore.Save(studio.Seen(), Passing);
            WebPage.World(File.ReadAllBytes(Passing));
        }

        /// <summary>From the page: is there an own world that would be replaced, and is one kept aside?</summary>
        public void Ask() => WebPage.Own(Keeping.HasOwn(own), File.Exists(Keeping.Aside(own)));

        /// <summary>From the page: this visited world becomes the player's own.</summary>
        public void Adopt()
        {
            if (studio == null || !studio.Visiting || !studio.May(Explore.Power.KeepWorld)) return;
            Keeping.Adopt(studio.Seen(), own);
            WebPage.Kept();
        }

        /// <summary>From the page: the kept world comes back, and this one is kept instead.</summary>
        public void Restore()
        {
            if (studio == null || studio.Visiting || !studio.May(Explore.Power.ReplaceWorld)) return;
            studio.PageHidden(); // save what is on screen first
            studio.Frozen = true;
            if (Keeping.BringBack(own)) WebPage.Kept();
            else studio.Frozen = false;
        }

        /// <summary>From the page: a file the player chose, as base64. It is checked at once, and not replaced yet.</summary>
        public void Offer(string file)
        {
            if (studio != null && !studio.Visiting && studio.May(Explore.Power.ReplaceWorld)) WorldFile.Offer(file);
        }

        /// <summary>From the page: the checked file becomes the player's own, and the world it replaces is kept aside.</summary>
        public void Replace()
        {
            if (studio == null || studio.Visiting || !WorldFile.Waiting || !studio.May(Explore.Power.ReplaceWorld)) return;
            studio.PageHidden(); // save what is on screen first, then nothing is saved over the file
            studio.Frozen = true;
            if (WorldFile.Keep(own)) WebPage.Kept();
            else
            {
                studio.Frozen = false;
                WorldFile.Refuse(WorldFile.CouldNotKeep);
            }
        }

        /// <summary>From the page: 0 while one types into a box on the page, 1 when the keys are the game's.</summary>
        public void Keys(int game)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = game != 0;
#endif
        }

        /// <summary>
        /// From the page: the mouse is free. Unity would otherwise take it again with the next click
        /// anywhere, also one on the page's buttons; the page asks for it back itself.
        /// </summary>
        public void Free()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>From the page's menu, for those without a P key.</summary>
        public void TakePhoto()
        {
            if (studio != null && !studio.PageOpen && !taking) StartCoroutine(Photo());
        }

        private void Update()
        {
            TellShare();
            Keyboard keys = Keyboard.current;
            if (WebPage.InBrowser && studio != null && !studio.PageOpen && !taking && keys != null && keys.pKey.wasPressedThisFrame)
                StartCoroutine(Photo());
        }

        private IEnumerator Photo()
        {
            taking = true;
            yield return PhotoTaker.Take(view, studio, WebPage.Photo);
            taking = false;
        }
    }
}
