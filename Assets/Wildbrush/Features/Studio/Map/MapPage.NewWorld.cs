using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>"New world": a dark screen over the map with the kinds, a line for words and Surprise me.</summary>
    internal sealed partial class MapPage
    {
        private bool choosing;
        private string kind, understood;
        private IEnumerator<float> building;
        private float built;
        private WorldData next;
        /// <summary>The leaf's size switch. The maker knows small worlds only: a large one is empty, or
        /// (<see cref="madeLand"/>) one of the lands the adventures use.</summary>
        private bool large, madeLand;
        /// <summary>The big maker has many tiny pieces: several of them a frame.</summary>
        private bool manyAFrame;
        private const double MakingShare = 10; // milliseconds of a frame

        private Rect EmptyWord => Spot(110f, 110f, 120f, 34f);
        private Rect MadeWord => Spot(250f, 110f, 200f, 34f);

        private Rect SmallWord => Spot(150f, 182f, 100f, 30f);
        private Rect LargeWord => Spot(260f, 182f, 180f, 30f);

        void IWorldChooser.ChooseWorld()
        {
            if (Maker != null) Choose();
        }

        private void Choose()
        {
            Lift();
            choosing = true;
            large = madeLand = manyAFrame = false;
            words = "";
            understood = null;
            building = null;
            kind = Maker.Kinds.Count > 0 ? Maker.Kinds[0].key : null;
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

        private Rect WordsLine => Spot(60f, 244f, 440f, 40f);

        private Rect Card(int i) => Spot(30f + i % 3 * 170f, 82f + i / 3 * 52f, 160f, 44f);

        /// <summary>True while the leaf is up: then the pointer and the keys are its own.</summary>
        private bool MakingTick(Keyboard keys, Mouse mouse)
        {
            typing = false;
            if (!choosing) return false;
            if (building != null)
            {
                // One piece of a small world a frame; of a large one as many as fit.
                var clock = System.Diagnostics.Stopwatch.StartNew();
                // A page left alone draws fewer pictures: each then does more, so that nobody waits longer.
                int rate = Application.targetFrameRate;
                double most = rate > 0 && rate < 60 ? MakingShare * 60 / rate : MakingShare;
                bool more;
                do more = building.MoveNext();
                while (more && manyAFrame && clock.Elapsed.TotalMilliseconds < most);
                if (more)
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
            typing = !large;
            if (!large && keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) && words.Trim().Length > 0)
                Make(Maker.FromWords(words, out understood));
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return true;
            Vector2 p = mouse.position.ReadValue();
            var at = new Vector2(p.x, Screen.height - p.y);
            if (SmallWord.Contains(at) || LargeWord.Contains(at))
            {
                large = LargeWord.Contains(at);
                return true;
            }
            if (large)
            {
                if (EmptyWord.Contains(at) || MadeWord.Contains(at)) madeLand = MadeWord.Contains(at);
                else if (Spot(250f, 340f, 160f, 48f).Contains(at)) MakeLarge();
                else if (Spot(430f, 340f, 100f, 48f).Contains(at) || !Leaf().Contains(at)) choosing = false;
                return true;
            }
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

        /// <summary>A land 1.5 km wide, empty or made; one step of undo takes the old world back.</summary>
        private void MakeLarge()
        {
            int seed = Random.Range(1, 100000);
            if (madeLand)
            {
                manyAFrame = true;
                built = 0f;
                building = MadeLand(seed).GetEnumerator();
                return;
            }
            choosing = false;
            studio.Replace(new WorldData(seed, WorldData.BigSize));
            See();
        }

        /// <summary>The adventures' land of this seed with nothing of their story: land, water, woods and paint.</summary>
        private IEnumerable<float> MadeLand(int seed)
        {
            var world = new WorldData(seed, WorldData.BigSize);
            foreach (float share in BigMaker.Steps(seed, world)) yield return share;
            // Stepping in begins where the maker would have set the player down: dry, and looking somewhere.
            if (Spots.First(world, PlaceType.Start, out MapPlace start))
                world.Left = new Departure { X = start.X, Y = world.Height(start.X, start.Z), Z = start.Z, Yaw = start.Yaw, Pitch = -3f };
            world.Spots.Clear();
            world.Hour = DayClock.Start;
            next = world;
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
            Ui.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, .93f));
            Ui.Name(Spot(0f, 22f, 560f, 44f), "New world", 34f * u, Cream);
            if (building != null)
            {
                Ui.Name(Spot(0f, 180f, 560f, 44f), "painting it... " + Mathf.RoundToInt(built * 100f) + " %", 24f * u, Cream);
                Ui.Fill(Spot(130f, 240f, 300f, 5f), new Color(Cream.r, Cream.g, Cream.b, .2f));
                Ui.Fill(Spot(130f, 240f, 300f * Mathf.Clamp01(built), 5f), Cream);
                return;
            }
            Ui.Word(SmallWord, "Small", 20f * u, !large);
            Ui.Word(LargeWord, "Large · 1.5 km", 20f * u, large);
            if (large)
            {
                Ui.Word(EmptyWord, "Empty", 22f * u, !madeLand);
                Ui.Word(MadeWord, "A made land", 22f * u, madeLand);
                Ui.Label(Spot(40f, 240f, 480f, 30f), madeLand ? "a valley with water and woods, to paint on from" : "an empty land, yours to paint", 15f * u, Cream);
                Ui.Label(Spot(40f, 270f, 480f, 30f), "undo brings your old world back", 13f * u, Gold);
                Ui.Word(Spot(250f, 340f, 160f, 48f), "Make it", 24f * u, true);
                Ui.Word(Spot(430f, 340f, 100f, 48f), "Back", 20f * u, false);
                return;
            }
            for (int i = 0; i < Maker.Kinds.Count; i++)
            {
                (string key, string name) = Maker.Kinds[i];
                Ui.Word(Card(i), name, 20f * u, key == kind && words.Length == 0);
            }
            Ui.Caps(Spot(280f, 0f, 0f, 0f).x, Spot(0f, 220f, 0f, 0f).y, "or say it: a foggy island with a lake", 11f * u, Cream);
            Field(WordsLine, "map-words", 20f * u, 120);
            if (understood != null) Ui.Label(Spot(20f, 294f, 520f, 24f), understood, 13f * u, Gold);
            Ui.Word(Spot(40f, 340f, 180f, 48f), "Surprise me", 22f * u, false);
            Ui.Word(Spot(250f, 340f, 160f, 48f), "Make it", 24f * u, true);
            Ui.Word(Spot(430f, 340f, 100f, 48f), "Back", 20f * u, false);
        }
    }
}
