using UnityEngine;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.Scenery.Paint;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>The season: its button, its key (O), the slow change, and the tracks it takes.</summary>
    public sealed partial class StudioScreen
    {
        private readonly SeasonGlide glide = new SeasonGlide();
        private readonly Texture2D[] seasonFaces = new Texture2D[4];
        private Footprints prints;

        private void ShowSeason()
        {
            glide.Set(World.Season);
            Weather.Show(glide);
            prints?.Clear(World);
        }

        private void GlideSeason()
        {
            glide.Tick(World.Season, Time.unscaledDeltaTime);
            Weather.Show(glide);
        }

        private void NextSeason()
        {
            if (Visiting) return;
            World.Season = (Season)(((int)World.Season + 1) % 4);
            said = World.Season.ToString().ToLowerInvariant();
            sayUntil = Time.unscaledTime + 2.5f;
            Edited();
        }

        /// <summary>Once a frame while walking, after the animals have moved.</summary>
        private void Tracks()
        {
            Weather.Indoors = Walker != null && Walker.Indoors;
            if (prints == null) prints = new Footprints();
            if (Walker != null)
            {
                if (Walker.Grounded && !Walker.Indoors && Walker.Rowing == 0) prints.Step(World, Walker, Walker.Position);
                foreach (Wildlife.Animal a in Herd.Animals)
                {
                    if (a.Kind == Wildlife.Kind.Deer) prints.Step(World, a, a.At, .75f);
                    else if (a.Kind == Wildlife.Kind.Fox) prints.Step(World, a, a.At, .5f);
                    else if (a.Kind == Wildlife.Kind.Rabbit) prints.Step(World, a, a.At, .35f);
                }
            }
            prints.Draw();
        }

        /// <summary>Where the season's face stands: under the row of word buttons, at the right.</summary>
        private static Rect SeasonAt()
        {
            float side = Small * 4.2f;
            return new Rect(Screen.width - side - Small * .6f, Small * 5.8f, side, side);
        }

        private bool SeasonTakes(Vector2 pointer, bool pressed)
        {
            if (brush.Stroking || Visiting || Walker != null || Moving || Quiet || Shutter) return false;
            if (!SeasonAt().Contains(new Vector2(pointer.x, Screen.height - pointer.y))) return false;
            if (pressed) NextSeason();
            return true;
        }

        private void DrawSeason()
        {
            if (Visiting || Walker != null || Moving || Quiet || Shutter) return;
            int now = (int)World.Season;
            if (seasonFaces[now] == null) seasonFaces[now] = Face(World.Season);
            Rect at = SeasonAt();
            GUI.color = new Color(.08f, .09f, .2f, .42f);
            GUI.DrawTexture(at, Texture2D.whiteTexture);
            GUI.color = Color.white;
            float pad = at.width * .08f;
            GUI.DrawTexture(new Rect(at.x + pad, at.y + pad, at.width - 2 * pad, at.height - 2 * pad), seasonFaces[now]);
        }

        private static Texture2D Face(Season season)
        {
            Color32[] texels = Painters.SeasonIcon(season).Mips(128, 128, .01f)[0];
            for (int i = 0; i < texels.Length; i++)
            {
                // The canvas is premultiplied, the screen is not.
                Color32 c = texels[i];
                if (c.a == 0) continue;
                texels[i] = new Color32((byte)Mathf.Min(255, c.r * 255 / c.a), (byte)Mathf.Min(255, c.g * 255 / c.a),
                    (byte)Mathf.Min(255, c.b * 255 / c.a), c.a);
            }
            var face = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            face.SetPixels32(texels);
            face.Apply(false, true);
            return face;
        }
    }
}
