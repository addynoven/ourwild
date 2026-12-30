using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Small notes at the left edge: the picture and "+2 Chanterelle", softly in and out.</summary>
    internal sealed class GatherNotes
    {
        private const float Stays = 2.5f, Comes = .25f, Goes = .5f;
        private const int Most = 5;

        private sealed class Note
        {
            public string Item, Words;
            public int Count;
            /// <summary>Seconds shown so far, and since it last grew.</summary>
            public float Age, Rest, Row;
        }

        private readonly List<Note> notes = new List<Note>();
        private readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        public void Add(string item, int count)
        {
            Note note = notes.Find(n => n.Item == item && n.Rest < Stays);
            if (note == null)
            {
                notes.Add(note = new Note { Item = item, Row = notes.Count });
                if (notes.Count > Most) notes.RemoveAt(0);
            }
            note.Count += count;
            note.Rest = 0f;
            note.Words = "+" + note.Count + " " + Items.Of(item).Name;
        }

        public void Tick(float step)
        {
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                Note note = notes[i];
                note.Age += step;
                note.Rest += step;
                note.Row = Mathf.Lerp(note.Row, i, 1f - Mathf.Exp(-9f * step));
                if (note.Rest > Stays + Goes) notes.RemoveAt(i);
            }
        }

        public void Draw()
        {
            if (notes.Count == 0 || Event.current.type != EventType.Repaint) return;
            float unit = Mathf.Max(1f, Screen.height / 720f), was = Ui.Alpha;
            foreach (Note note in notes)
            {
                float come = Mathf.SmoothStep(0f, 1f, Ui.Come(note.Age, Comes)), go = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((note.Rest - Stays) / Goes));
                Ui.Alpha = was * come * go;
                float x = (26f - 14f * (1f - come)) * unit, y = Screen.height * .40f + note.Row * 42f * unit, side = 34f * unit;
                Texture2D icon = Icon(note.Item);
                if (icon != null) Ui.Picture(new Rect(x, y, side, side), icon, Color.white);
                Ui.Name(new Rect(icon != null ? x + side + 10f * unit : x, y, 320f * unit, side), note.Words, 18f * unit, Ui.Cream, TextAnchor.MiddleLeft);
            }
            Ui.Alpha = was;
        }

        private Texture2D Icon(string item)
        {
            if (!icons.TryGetValue(item, out Texture2D icon)) icons[item] = icon = Resources.Load<Texture2D>("Models/" + Items.Of(item).Icon);
            return icon;
        }
    }
}
