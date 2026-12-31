using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The own arms and body in the clothes of the person one picked, so that they match what a friend sees.
    /// tools/models/hands/build.py marks each point: UV.x the part (0 stays as modelled), UV.y its shade. A person
    /// gets copies of the meshes with those parts dyed; who never chose keeps the models as they are.
    /// </summary>
    internal sealed class PersonClothes
    {
        // Sleeve or jacket, cuff, trousers, shoes, skin: the colours of tools/models/people/folk.py.
        private static readonly string[][] Worn =
        {
            new[] { "#b23a2c", "#932e28", "#444a58", "#5c3c28", "#d99a76" }, // hiker
            new[] { "#e2b01e", "#8c8880", "#5a6131", "#3f4a22", "#d0906f" }, // fisherman
            new[] { "#bea172", "#9c8058", "#6b7042", "#6e4428", "#dc9c7c" }, // explorer
            new[] { "#1f7a78", "#e0cc9c", "#a8905c", "#5e3822", "#dda386" }, // pilot
        };

        private readonly List<(SkinnedMeshRenderer on, Mesh original)> parts = new List<(SkinnedMeshRenderer, Mesh)>();
        private readonly List<Mesh> copies = new List<Mesh>();
        private int worn = -1;

        /// <summary>Made while only the level of detail that is drawn is switched on.</summary>
        public PersonClothes(params GameObject[] models)
        {
            foreach (GameObject model in models)
                foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.enabled && skin.sharedMesh != null)
                        parts.Add((skin, skin.sharedMesh));
        }

        /// <param name="person">0 to 3; anything else: as modelled.</param>
        public void Wear(int person)
        {
            if (person < 0 || person >= Worn.Length) person = -1;
            if (person == worn) return;
            worn = person;
            Destroy();
            if (person < 0) return;
            var colours = new Color[Worn[person].Length];
            for (int i = 0; i < colours.Length; i++)
            {
                ColorUtility.TryParseHtmlString(Worn[person][i], out Color dye);
                colours[i] = dye.linear;
            }
            foreach ((SkinnedMeshRenderer on, Mesh original) in parts)
            {
                if (!original.isReadable) continue;
                Mesh copy = Object.Instantiate(original);
                copy.name = original.name;
                Color[] paint = copy.colors;
                Vector2[] marks = copy.uv;
                if (paint.Length == marks.Length)
                    for (int i = 0; i < paint.Length; i++)
                    {
                        int part = Mathf.RoundToInt(marks[i].x);
                        if (part < 1 || part > colours.Length) continue;
                        Color dyed = colours[part - 1] * marks[i].y;
                        paint[i] = new Color(dyed.r, dyed.g, dyed.b, paint[i].a);
                    }
                copy.colors = paint;
                copies.Add(copy);
                on.sharedMesh = copy;
            }
        }

        /// <summary>The models get their own meshes back and the copies are gone.</summary>
        public void Destroy()
        {
            foreach ((SkinnedMeshRenderer on, Mesh original) in parts)
                if (on != null) on.sharedMesh = original;
            foreach (Mesh copy in copies) Object.Destroy(copy);
            copies.Clear();
        }
    }
}
