using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// Lets a laptop stay cooler: lowers the frame rate to 30 on an idle page or title after 3 seconds,
    /// and to 15 when the window is not in front (30 while together with friends, since messages run in Update).
    /// Any input brings the normal rate back on the next frame.
    /// </summary>
    internal sealed class Calm : MonoBehaviour
    {
        private const int CalmFps = 30, AwayFps = 15;
        private const float IdleSeconds = 3f, FindEvery = .25f, StickDeadzone = .1f;
        private static readonly string[] Scripted =
        {
            "-auto", "-walk", "-look", "-chop", "-ways", "-pair", "-lead", "-trial",
            "-title", "-titleviews", "-tour", "-stills", "-seastills", "-film",
            "-shots", "-pages", "-worlds", "-map", "-seasons", "-proof", "-fps"
        };

        private StudioScreen studio;
        private int normalFps = 60;
        private float lastTouched, nextFind;
        private bool wasFocused = true;

        /// <summary>Adds this component only on desktop play, never in scripted runs, phones, or the browser.</summary>
        public static void Attach(GameObject host, int normalFps)
        {
            if (Application.isMobilePlatform || WebPage.InBrowser || Bypassed()) return;
            Calm calm = host.AddComponent<Calm>();
            calm.normalFps = normalFps > 0 ? normalFps : 60;
        }

        private static bool Bypassed()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < Scripted.Length; i++)
                if (Array.IndexOf(args, Scripted[i]) >= 0) return true;
            return false;
        }

        private void Awake()
        {
            lastTouched = Time.unscaledTime;
            wasFocused = Application.isFocused;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            bool focused = Application.isFocused;
            if (focused && !wasFocused) lastTouched = now;
            wasFocused = focused;

            if (studio == null && now >= nextFind)
            {
                studio = FindAnyObjectByType<StudioScreen>();
                nextFind = now + FindEvery;
            }
            bool loading = TitleScreen.Up && !ShaderWarm.Done || studio != null && studio.Settling;

            int wanted;
            if (loading) wanted = normalFps;
            else if (!focused)
            {
                // Friends' messages are sent in Update, so stay at 30 while in a valley.
                // Valley.Session is internal to Wildbrush.Adventure.Play; Phase covers active sessions.
                bool together = Valley.Phase != ValleyPhase.None && Valley.Phase != ValleyPhase.Over;
                wanted = together ? CalmFps : AwayFps;
            }
            else
            {
                if (Touched()) lastTouched = now;
                bool page = TitleScreen.Up || studio != null && studio.PageOpen;
                bool walking = studio != null && studio.Walker != null && !page;
                wanted = !walking && page && now - lastTouched >= IdleSeconds ? CalmFps : normalFps;
            }

            if (Application.targetFrameRate != wanted) Application.targetFrameRate = wanted;
        }

        private static bool Touched()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && Pressed(keys.anyKey)) return true;

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.delta.ReadValue().sqrMagnitude > 0f || mouse.scroll.ReadValue().sqrMagnitude > 0f) return true;
                if (Pressed(mouse.leftButton) || Pressed(mouse.rightButton) || Pressed(mouse.middleButton)
                    || Pressed(mouse.forwardButton) || Pressed(mouse.backButton))
                    return true;
            }

            Touchscreen touch = Touchscreen.current;
            if (touch != null)
            {
                ReadOnlyArray<TouchControl> touches = touch.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    TouchControl finger = touches[i];
                    if (Pressed(finger.press) || finger.delta.ReadValue().sqrMagnitude > 0f) return true;
                }
            }

            ReadOnlyArray<Gamepad> pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
                if (PadTouched(pads[i])) return true;
            return false;
        }

        private static bool PadTouched(Gamepad pad)
        {
            const float deadSqr = StickDeadzone * StickDeadzone;
            if (pad.leftStick.ReadValue().sqrMagnitude > deadSqr || pad.rightStick.ReadValue().sqrMagnitude > deadSqr) return true;
            if (pad.dpad.ReadValue().sqrMagnitude > 0f) return true;
            if (pad.leftTrigger.ReadValue() > StickDeadzone || pad.rightTrigger.ReadValue() > StickDeadzone) return true;
            return Pressed(pad.buttonSouth) || Pressed(pad.buttonNorth) || Pressed(pad.buttonEast) || Pressed(pad.buttonWest)
                || Pressed(pad.leftShoulder) || Pressed(pad.rightShoulder)
                || Pressed(pad.leftStickButton) || Pressed(pad.rightStickButton)
                || Pressed(pad.startButton) || Pressed(pad.selectButton);
        }

        private static bool Pressed(ButtonControl button) => button.isPressed || button.wasPressedThisFrame;
    }
}
