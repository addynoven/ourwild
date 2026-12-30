using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.World
{
    /// <summary>
    /// The player's own brushes: one recipe file each, in one folder. A world carries its own copy of the
    /// recipes painted in it, so nothing here can change a world.
    ///
    /// A brush that is changed gets a new id. A world that already has the old one keeps it as it looked,
    /// and painting with the changed brush there starts a layer of its own.
    /// </summary>
    public sealed class MyBrushes
    {
        public const string Ending = ".brush.json";
        public const int Most = 200;
        private readonly string folder;

        public MyBrushes(string folder) => this.folder = folder;

        public static string NewId() => "my-" + Guid.NewGuid().ToString("N").Substring(0, 12);

        /// <summary>By name. A file that cannot be read is left alone and not listed.</summary>
        public List<BrushRecipe> All()
        {
            var found = new List<BrushRecipe>();
            if (!Directory.Exists(folder)) return found;
            foreach (string path in Directory.GetFiles(folder, "*" + Ending))
            {
                BrushRecipe recipe;
                try
                {
                    if (new FileInfo(path).Length > BrushFile.LongestText * 4) continue;
                    recipe = BrushFile.Read(File.ReadAllText(path), new List<string>());
                }
                catch (IOException)
                {
                    continue;
                }
                if (recipe != null && Path.GetFileName(path) == recipe.Id + Ending) found.Add(recipe);
            }
            found.Sort((a, b) =>
            {
                int by = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return by != 0 ? by : string.CompareOrdinal(a.Id, b.Id);
            });
            return found;
        }

        /// <summary>
        /// Write a brush, taking the place of <paramref name="replaces"/> (an id of one's own, or null).
        /// Returns it as it reads back, or null when it is not a recipe or there is no room.
        /// </summary>
        public BrushRecipe Save(BrushRecipe recipe, string replaces = null)
        {
            string text = BrushFile.Write(recipe);
            BrushRecipe read = BrushFile.Read(text, new List<string>());
            if (read == null) return null;
            List<BrushRecipe> all = All();
            if (replaces == null && all.Count >= Most) return null;
            Directory.CreateDirectory(folder);
            string path = At(read.Id), passing = path + ".new";
            File.WriteAllText(passing, text);
            if (File.Exists(path)) File.Delete(path);
            File.Move(passing, path);
            if (replaces != null && replaces != read.Id) Delete(replaces);
            return read;
        }

        public void Delete(string id)
        {
            // Ids are read from our own files, which only take small letters, digits and -.
            string path = At(id);
            if (File.Exists(path)) File.Delete(path);
        }

        public BrushRecipe Copy(BrushRecipe recipe)
        {
            string text = BrushFile.Write(recipe);
            BrushRecipe copy = BrushFile.Read(text, new List<string>());
            if (copy == null) return null;
            string name = copy.Name + " copy";
            copy.Name = name.Length > 40 ? name.Substring(0, 40) : name;
            copy.Id = NewId();
            copy.Maker = "";
            return Save(copy);
        }

        private string At(string id) => Path.Combine(folder, Path.GetFileName(id) + Ending);
    }
}
