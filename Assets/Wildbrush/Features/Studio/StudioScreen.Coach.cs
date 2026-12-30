// While one walks the picture is left alone: each control is named once (World/Touch/Coach.cs), a thing in
// reach is named twice and then only dotted, and a tap brings the buttons back.
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    public sealed partial class StudioScreen
    {
        private const string CoachKey = "coach.v1";

        private Coach coach;
        private bool keepCoach, worded;
        private Vector3 stoodAt;
        private float turnedFrom, walkedFar, turnedFar;
        private Vector3? offer;
        private readonly float[] lesson = new float[3];

        internal Coach Coach => coach ??= new Coach(keepCoach ? PlayerPrefs.GetString(CoachKey, "") : null);

        /// <summary>The walker has just come down.</summary>
        private void Arrived()
        {
            Coach.Arrive();
            walkedFar = turnedFar = 0f;
            stoodAt = Walker.Position;
            turnedFrom = Walker.Yaw;
        }

        /// <summary>One step of walking is done: what of it has the player now shown they know?</summary>
        private void Watch(Keyboard keys)
        {
            Coach.Tick(Time.unscaledDeltaTime);
            Vector3 step = Walker.Position - stoodAt;
            step.y = 0f;
            walkedFar += step.magnitude;
            turnedFar += Mathf.Abs(Mathf.DeltaAngle(turnedFrom, Walker.Yaw));
            stoodAt = Walker.Position;
            turnedFrom = Walker.Yaw;
            if (walkedFar > .5f) Coach.Did(Lesson.Move);
            if (turnedFar > 12f) Coach.Did(Lesson.Look);
            if (keys != null && keys.spaceKey.wasPressedThisFrame || Touching && finger.SpacePressed) Coach.Did(Lesson.Jump);
            KeepCoach();
        }

        private void KeepCoach()
        {
            if (!Coach.Changed || !keepCoach) return;
            Coach.Changed = false;
            PlayerPrefs.SetString(CoachKey, Coach.Keep());
            PlayerPrefs.Save();
        }

        /// <summary>A short tap, as shares of the picture with y from the top: on the dot it uses the thing.</summary>
        private void Tapped(float x, float y)
        {
            if (Walker == null || Moving || PageOpen) return;
            if (offer.HasValue && !worded)
            {
                Vector3 at = view.WorldToScreenPoint(offer.Value);
                var tap = new Vector2(x * Screen.width, (1f - y) * Screen.height);
                if (at.z > 0f && Vector2.Distance(tap, at) < 48f * TouchRatio)
                {
                    PressE();
                    return;
                }
            }
            Coach.Tap();
        }

        /// <summary>The soft dot on a thing whose word has been shown enough.</summary>
        private void DrawDot()
        {
            if (!offer.HasValue || worded || Quiet || Shutter || Walker == null || Moving) return;
            Vector3 at = view.WorldToScreenPoint(offer.Value);
            if (at.z <= 0f) return;
            float side = Mathf.Max(10f, Screen.height / 48f);
            Ui.Icon(new Rect(at.x - side / 2f, Screen.height - at.y - side / 2f, side, side), "knob", new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, .85f));
        }

        /// <summary>The computer's three words, low in the middle, each gone once used.</summary>
        private void DrawLessons()
        {
            if (Walker == null || Moving || Quiet || Shutter) return;
            string line = "";
            float most = 0f;
            string[] names = { "WASD move", "mouse look", "Space jump" };
            for (int i = 0; i < 3; i++)
            {
                if (Event.current.type == EventType.Repaint)
                    lesson[i] = Mathf.MoveTowards(lesson[i], Coach.Hint((Lesson)i) ? 1f : 0f, Time.unscaledDeltaTime * 2f);
                if (lesson[i] <= 0f) continue;
                line += (line.Length > 0 ? "     " : "") + names[i];
                most = Mathf.Max(most, lesson[i]);
            }
            if (line.Length == 0) return;
            float size = Mathf.Max(15, Screen.height / 46);
            Ui.Name(new Rect(0f, Screen.height * .86f, Screen.width, size * 2f), line, size, new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, most));
        }
    }
}
