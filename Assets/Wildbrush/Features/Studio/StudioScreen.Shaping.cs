// What the land brushes need from the screen. after Shadeland (MIT), src/ui/editor.js
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    public sealed partial class StudioScreen
    {
        private GUIStyle number;

        /// <summary>Shift, the brush's strength (, and .) and the cliff's height (; and ').</summary>
        private bool ShapingKeys(Keyboard keys)
        {
            Shaping.Shift = keys.shiftKey.isPressed;
            if (!Shaping.Holds(Tool.Kind) && Tool.Kind != ToolKind.Push) return false;
            float more = (keys.periodKey.wasPressedThisFrame ? .1f : 0f) - (keys.commaKey.wasPressedThisFrame ? .1f : 0f);
            if (more != 0f)
            {
                Shaping.Strength += more;
                Say("strength " + Mathf.RoundToInt(Shaping.Strength * 100) + "%", 1.5f);
            }
            float higher = (keys.quoteKey.wasPressedThisFrame ? .5f : 0f) - (keys.semicolonKey.wasPressedThisFrame ? .5f : 0f);
            if (Tool.Kind == ToolKind.Cliff && higher != 0f)
            {
                Shaping.CliffHeight += higher;
                Say("cliff " + Shaping.CliffHeight.ToString("0.#") + " m high", 1.5f);
            }
            return false;
        }

        /// <summary>A held button keeps working, also while the pointer rests.</summary>
        private void ShapingMouse(Mouse mouse)
        {
            // The stroke is over: draw the shore it moved once more, now exactly.
            if (!brush.Stroking && !Shaping.SeaTouched.Empty)
            {
                Changed(Shaping.SeaTouched);
                Shaping.SeaTouched = new Area();
            }
            if (!mouse.leftButton.isPressed || !brush.Stroking || !aim.HasValue) return;
            Stroke(brush.Hold(Tool, aim.Value.x, aim.Value.z, Time.deltaTime), false);
            if (Shaping.Refused != null) Say(Shaping.Refused, 1.5f);
        }

        /// <summary>The height above the sea, small and quiet beside the brush.</summary>
        private void ShapingReadout()
        {
            if (Quiet || !aim.HasValue || !Shaping.Shapes(Tool.Kind) || Event.current.type != EventType.Repaint) return;
            Vector3 at = view.WorldToScreenPoint(aim.Value);
            if (at.z <= 0f) return;
            if (number == null) number = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft };
            number.fontSize = Mathf.Max(11, Screen.height / 80);
            var where = new Rect(at.x + number.fontSize * 1.4f, Screen.height - at.y + number.fontSize * .4f, number.fontSize * 8f, number.fontSize * 2f);
            string words = Shaping.Readout(World, aim.Value.x, aim.Value.z);
            number.normal.textColor = new Color(.08f, .05f, .12f, .5f);
            GUI.Label(new Rect(where.x + 1, where.y + 1, where.width, where.height), words, number);
            number.normal.textColor = new Color(1f, .94f, .86f, .75f);
            GUI.Label(where, words, number);
        }
    }
}
