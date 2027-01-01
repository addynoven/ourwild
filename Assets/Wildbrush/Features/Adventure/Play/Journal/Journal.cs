using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The sketchbook writes itself from what is told, the map gets the places one has been to, and with a
    /// compass in the bag a slim strip shows the way home.
    /// </summary>
    public sealed class Journal : Part
    {
        private const float NoteShows = 3.5f;

        private readonly HashSet<string> drawn = new HashSet<string>(StringComparer.Ordinal);
        private string note;
        private float noteFor, compass;
        private Texture2D home, last;
        private string lastKind;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join()
        {
            Parts.Add("journal", 75, () => new Journal());
            Pages.Add("book", Key.L, (play, about) => new BookPage(play));
            Pages.Add("letter", Key.None, (play, about) => new LetterPage(play, about as string));
        }

        public override void Begin()
        {
            foreach (Sketch sketch in JournalRules.Pages(Play.State))
                if (sketch.Found)
                    drawn.Add(sketch.Id);
            Play.Studio.MapMarks = MapMarks;
            home = Paper.Drawing("Cabin", true);
        }

        public override void End()
        {
            if (Play.Studio == null) return;
            TakePicture();
            Play.Studio.MapMarks = null;
        }

        public override void Heard(in Happening what)
        {
            JournalRules.Heard(Play.State, Play.World, what.What, what.Which, what.Amount, what.At.x, what.At.z);
            if (what.What == "morning" || what.What == "opened" && what.Which == "book") TakePicture();
            if (what.What != "gained" && what.What != "caught" && what.What != "met" && what.What != "found" && what.What != "entered") return;
            foreach (Sketch sketch in JournalRules.Pages(Play.State))
                if (sketch.Found && drawn.Add(sketch.Id))
                {
                    note = "drawn in the sketchbook: " + sketch.Name.ToLowerInvariant();
                    noteFor = NoteShows;
                }
        }

        public override void Tick(float step)
        {
            if (noteFor > 0f) noteFor -= step;
            bool shows = Play.Me.Bag.Count("compass") > 0 && !(Play.Get<ICabin>()?.Inside ?? false) && !(Play.Get<ICaves>()?.Inside ?? false);
            compass = Mathf.MoveTowards(compass, shows ? 1f : 0f, step * 1.5f);
        }

        public override void Draw()
        {
            if (Play.Studio.PageOpen || Play.Studio.Asleep || Play.Studio.Quiet) return;
            float u = Paper.Unit;
            if (noteFor > 0f)
            {
                Ui.Alpha = Mathf.Clamp01(Mathf.Min(noteFor, (NoteShows - noteFor) * 3f));
                Ui.Label(new Rect(24f * u, Screen.height - 74f * u, 420f * u, 24f * u), note, 16f * u, Ui.Cream, TextAnchor.MiddleLeft);
            }
            if (compass > 0f) Compass(u);
            Ui.Alpha = 1f;
        }

        private static readonly string[] Winds = { "N", "E", "S", "W" };
        private MapPlace cabin;
        private bool cabinAsked, hasCabin;
        private int lastSpot = -1;

        private void Compass(float u)
        {
            Ui.Alpha = compass;
            var strip = new Rect(Screen.width * .5f - 190f * u, 16f * u, 380f * u, 34f * u);
            Ui.Panel(strip, new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, .35f), 17f * u);
            float yaw = Play.Walker.Yaw, half = strip.width * .5f - 20f * u;
            for (int i = 0; i < 24; i++)
            {
                if (!JournalRules.OnStrip(i * 15f, yaw, out float tick)) continue;
                float x = strip.center.x + tick * half;
                Ui.Alpha = compass * (1f - tick * tick * .8f);
                if (i % 6 == 0) Ui.Name(new Rect(x - 12f * u, strip.y + 6f * u, 24f * u, 22f * u), Winds[i / 6], (i == 0 ? 20f : 14f) * u, i == 0 ? Ui.Gold : Ui.Cream);
                else Ui.Fill(new Rect(x - u * .5f, strip.center.y - 3f * u, u, 6f * u), Ui.Cream);
            }
            Vector3 at = Play.Walker.Position;
            // OnGUI comes several times a frame: the cabin is looked for once, and a place's kind is only put
            // into words when the last place found is another one.
            if (!cabinAsked)
            {
                cabinAsked = true;
                hasCabin = Spots.First(Play.World, PlaceType.Cabin, out cabin);
            }
            if (hasCabin) Mark(strip, half, u, at, yaw, cabin, home);
            int spot = (int)Play.State.Number(JournalRules.LastPlace) - 1;
            if (spot < 0 || spot >= Play.World.Spots.Count) return;
            MapPlace found = Play.World.Spots[spot];
            // Made in OnGUI only for places without an icon, which all of them are: plain pen lines, no read back.
            if (spot != lastSpot)
            {
                lastSpot = spot;
                lastKind = found.Type.ToString();
                last = Paper.Drawing(lastKind, true);
            }
            Mark(strip, half, u, at, yaw, found, last);
        }

        /// <summary>A place's little drawing under the strip, on a spot of paper; pale at an end when it lies behind.</summary>
        private void Mark(Rect strip, float half, float u, Vector3 from, float yaw, in MapPlace place, Texture2D picture)
        {
            bool ahead = JournalRules.OnStrip(JournalRules.Bearing(from.x, from.z, place.X, place.Z), yaw, out float at);
            var box = new Rect(strip.center.x + at * half - 13f * u, strip.yMax + 2f * u, 26f * u, 26f * u);
            Ui.Alpha = compass * (ahead ? .95f : .4f);
            Ui.Panel(box, Paper.Sheet, 13f * u);
            Paper.Draw(new Rect(box.x + 3f * u, box.y + 3f * u, 20f * u, 20f * u), picture);
        }

        private List<MapMark> MapMarks()
        {
            var marks = new List<MapMark>();
            foreach ((MapPlace place, string name, bool faint) in JournalRules.Marks(Play.State, Play.World))
                marks.Add(new MapMark
                {
                    X = place.X, Z = place.Z, Faint = faint, Name = name,
                    Picture = Paper.Drawing(place.Type.ToString(), !faint)
                });
            return marks;
        }

        /// <summary>The small picture of the start page, one for each map's code.</summary>
        internal static string PictureFile(string code)
        {
            var safe = new System.Text.StringBuilder();
            foreach (char c in code ?? "")
                if (char.IsLetterOrDigit(c) || c == '-')
                    safe.Append(c);
            return Path.Combine(Application.persistentDataPath, "adventure-" + safe + ".png");
        }

        private void TakePicture()
        {
            if (Play.Studio.Quiet || Play.Camera == null || (Play.Get<Together>()?.Follows ?? false)) return;
            RenderTexture shot = Ui.Shot(Play.Camera, 320);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = shot;
            var picture = new Texture2D(shot.width, shot.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, shot.width, shot.height), 0, 0);
            RenderTexture.active = before;
            try
            {
                File.WriteAllBytes(PictureFile(Play.State.Code), picture.EncodeToPNG());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not keep the adventure's picture: " + e.Message);
            }
            UnityEngine.Object.Destroy(picture);
            UnityEngine.Object.Destroy(shot);
        }
    }
}
