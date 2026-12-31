using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Over the menu: what the game may use of the computer, and what it is using.</summary>
    internal sealed class SettingsSheet
    {
        private const float Wide = 460f, High = 500f;
        private const int Rows = 4, Graphics = 0, Frames = 1, Uses = 2;
        private int at;
        private bool telling;

        private static Rect Row(Rect sheet, int i)
        {
            float u = Paper.Unit;
            return new Rect(sheet.x + 30f * u, sheet.y + (50f + i * 70f) * u, sheet.width - 60f * u, 54f * u);
        }

        /// <summary>The one row of the other side: back.</summary>
        private static Rect Under(Rect sheet) => Row(sheet, 5);

        /// <summary>False closes the sheet.</summary>
        private bool Take(int row)
        {
            switch (row)
            {
                case Graphics: PictureChoice.NextPicture(); break;
                case Frames: PictureChoice.NextFrames(); break;
                case Uses: telling = true; break;
                default: return false;
            }
            return true;
        }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            bool enter = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
            Rect sheet = Paper.Middle(Wide, High);
            Vector2 p = mouse != null ? mouse.position.ReadValue() : default;
            var point = new Vector2(p.x, Screen.height - p.y);
            bool clicked = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (telling)
            {
                if (enter || clicked && Under(sheet).Contains(point)) telling = false;
                return true;
            }
            if (mouse != null)
                for (int i = 0; i < Rows; i++)
                {
                    if (!Row(sheet, i).Contains(point)) continue;
                    if (mouse.delta.ReadValue() != Vector2.zero) at = i;
                    if (clicked) return Take(i);
                }
            if (keys == null) return true;
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) at = (at + 1) % Rows;
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) at = (at + Rows - 1) % Rows;
            return !enter || Take(at);
        }

        public void Draw()
        {
            Rect sheet = Paper.Middle(Wide, High);
            Paper.Lay(sheet);
            if (telling)
            {
                float u = Paper.Unit;
                string[] said = PictureChoice.Uses();
                for (int i = 0; i < said.Length; i++)
                    Paper.Write(new Rect(sheet.x + 16f * u, sheet.y + (30f + i * 48f) * u, sheet.width - 32f * u, 42f * u), said[i], 20f, Paper.Ink);
                Paper.Word(Under(sheet), "Back", 30f, true);
                return;
            }
            Paper.Word(Row(sheet, Graphics), PictureChoice.Graphics, 30f, at == Graphics);
            Paper.Word(Row(sheet, Frames), "Frames: " + PictureChoice.Frames, 30f, at == Frames);
            Paper.Word(Row(sheet, Uses), "What the game uses", 30f, at == Uses);
            Paper.Word(Row(sheet, Rows - 1), "Back", 30f, at == Rows - 1);
        }
    }
}
