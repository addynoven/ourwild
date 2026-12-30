using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>"New world": a leaf of paper over the map with kind cards, a line for words and Surprise me.</summary>
    internal sealed partial class MapPage
    {
        private bool choosing;
        private string kind, understood;
        private IEnumerator<float> building;
        private float built;
        private WorldData next;
        private Texture2D leaf;

        private void Choose()
        {
            Lift();
            choosing = true;
            words = "";
            understood = null;
            building = null;
            kind = Maker.Kinds.Count > 0 ? Maker.Kinds[0].key : null;
            if (leaf == null) leaf = Keep(Upload(MapIcons.Paper(560, 420), 560, 420));
        }

        private Rect Leaf()
        {
            float u = LeafUnit;
            return new Rect(Screen.width * .5f - 280f * u, Screen.height * .5f - 210f * u, 560f * u, 420f * u);
        }

        /// <summary>The leaf never larger than the screen it lies on.</summary>
        private float LeafUnit => Mathf.Min(page.Unit, Screen.height / 430f, Screen.width / 580f);

        private Rect Spot(float x, float y, float w, float h)
        {
            Rect on = Leaf();
            float u = LeafUnit;
            return new Rect(on.x + x * u, on.y + y * u, w * u, h * u);
        }

        private Rect Card(int i) => Spot(30f + i % 3 * 170f, 82f + i / 3 * 52f, 160f, 44f);

        /// <summary>True while the leaf is up: then the pointer and the keys are its own.</summary>
        private bool MakingTick(Keyboard keys, Mouse mouse)
        {
            typing = false;
            if (!choosing) return false;
            if (building != null)
            {
                // One piece of the world a frame.
                if (building.MoveNext())
                {
                    built = building.Current;
                    return true;
                }
                building = null;
                choosing = false;
                // One step of undo takes the old world back.
                studio.Replace(next);
                next = null;
                See();
                return true;
            }
            typing = true;
            if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) && words.Trim().Length > 0)
                Make(Maker.FromWords(words, out understood));
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return true;
            Vector2 p = mouse.position.ReadValue();
            var at = new Vector2(p.x, Screen.height - p.y);
            for (int i = 0; i < Maker.Kinds.Count; i++)
                if (Card(i).Contains(at))
                {
                    kind = Maker.Kinds[i].key;
                    words = "";
                }
            if (Spot(40f, 340f, 180f, 48f).Contains(at)) Make(Maker.Surprise());
            else if (Spot(250f, 340f, 160f, 48f).Contains(at))
                Make(words.Trim().Length > 0 ? Maker.FromWords(words, out understood) : Maker.OfKind(kind));
            else if (Spot(430f, 340f, 100f, 48f).Contains(at) || !Leaf().Contains(at)) choosing = false;
            return true;
        }

        private void Make(string code)
        {
            if (code == null)
            {
                understood = "I did not understand that yet";
                return;
            }
            building = Maker.Steps(code, (world, x, z) =>
            {
                world.MadeFrom = code;
                // The maker already looks from the start toward something worth seeing.
                if (!world.Left.HasValue) world.Left = new Departure { X = x, Y = world.Height(x, z), Z = z, Pitch = -3f };
                next = world;
            }).GetEnumerator();
            built = 0f;
        }

        private void MakingDraw()
        {
            if (!choosing) return;
            float u = LeafUnit;
            Picture(Leaf(), leaf);
            Words(Spot(0f, 22f, 560f, 44f), "A new world", serif, 34f * u, InkColor, false);
            if (building != null)
            {
                Words(Spot(0f, 180f, 560f, 44f), "painting it... " + Mathf.RoundToInt(built * 100f) + " %", serif, 24f * u, InkColor, false);
                return;
            }
            for (int i = 0; i < Maker.Kinds.Count; i++)
            {
                (string key, string name) = Maker.Kinds[i];
                if (key == kind && words.Length == 0) Picture(Card(i), stroke);
                Words(Card(i), name, serif, 20f * u, InkColor, false);
            }
            Words(Spot(0f, 214f, 560f, 24f), "or say it: a foggy island with a lake", sans, 15f * u, PencilColor, false);
            Field(Spot(60f, 244f, 440f, 40f), "map-words", 19f * u, 120);
            if (understood != null) Words(Spot(20f, 294f, 520f, 24f), understood, sans, 13f * u, Rust, false);
            Words(Spot(40f, 340f, 180f, 48f), "Surprise me", serif, 22f * u, InkColor, false);
            Picture(Spot(250f, 340f, 160f, 48f), stroke);
            Words(Spot(250f, 340f, 160f, 48f), "Make it", serif, 24f * u, InkColor, false);
            Words(Spot(430f, 340f, 100f, 48f), "Back", serif, 20f * u, PencilColor, false);
        }
    }
}
