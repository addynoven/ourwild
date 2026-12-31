using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The four people to choose from, drawn like the friends' page; the choice is shared with it.</summary>
    internal sealed class PersonRow
    {
        private readonly Texture2D[] pictures;

        public PersonRow()
        {
            pictures = new Texture2D[ValleyPageRules.People.Length];
            for (int who = 0; who < pictures.Length; who++)
                pictures[who] = Resources.Load<Texture2D>("People/Portrait" + who);
        }

        private static Rect Face(Rect row, int who)
        {
            float wide = row.width / ValleyPageRules.People.Length;
            return new Rect(row.x + wide * who, row.y, wide, row.height);
        }

        /// <summary>True when a face was hit, after keeping that choice.</summary>
        public bool Click(Rect row, Vector2 at)
        {
            for (int who = 0; who < ValleyPageRules.People.Length; who++)
            {
                if (!Face(row, who).Contains(at)) continue;
                Together.PlayerPerson = who;
                return true;
            }
            return false;
        }

        /// <summary>The four to choose from, the chosen one marked; a face without a picture is its name alone.</summary>
        public void Draw(Rect row)
        {
            float u = Paper.Unit;
            int chosen = Together.PlayerPerson;
            Vector2 pointer = Event.current.mousePosition;
            bool painting = Event.current.type == EventType.Repaint;
            for (int who = 0; who < ValleyPageRules.People.Length; who++)
            {
                Rect face = Face(row, who);
                bool mine = who == chosen, over = face.Contains(pointer);
                if (mine) Ui.Fill(face, Paper.Fold);
                if (mine || over) Ui.Fill(new Rect(face.x, face.yMax - 3f * u, face.width, 3f * u), Paper.Rust);
                var name = new Rect(face.x, face.yMax - 27f * u, face.width, 22f * u);
                Texture2D picture = pictures[who];
                if (picture == null) name.y = face.center.y - name.height / 2f;
                else if (painting)
                {
                    GUI.color = new Color(1f, 1f, 1f, Ui.Alpha);
                    GUI.DrawTexture(new Rect(face.x, face.y + 2f * u, face.width, face.height - 30f * u), picture, ScaleMode.ScaleToFit, true);
                    GUI.color = Color.white;
                }
                Paper.Write(name, ValleyPageRules.People[who], 17f, mine ? Paper.Rust : Paper.Ink);
            }
        }
    }
}
