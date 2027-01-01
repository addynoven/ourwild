using System;
using System.Collections.Generic;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// What the importer writes into a mesh's name so that the game still knows it: the name from the file
    /// ("Pine_LOD1") and, after a bar, the materials of its sub-meshes ("Solid,Leaf=TreeLeaves").
    /// </summary>
    public static class ModelNames
    {
        public const char Bar = '|';

        /// <summary>The LOD in a mesh's name: 0 when it names none.</summary>
        public static int Lod(string mesh)
        {
            string own = mesh.Split(Bar)[0];
            int at = own.LastIndexOf("_LOD", StringComparison.OrdinalIgnoreCase);
            return at >= 0 && int.TryParse(own.Substring(at + 4).Split('.')[0], out int lod) ? lod : 0;
        }

        /// <summary>Material and picture of each sub-mesh; "Solid" and no picture where nothing is said.</summary>
        public static List<(string material, string picture)> Materials(string mesh, int subMeshes)
        {
            var found = new List<(string, string)>();
            int bar = mesh.IndexOf(Bar);
            string[] said = bar < 0 ? new string[0] : mesh.Substring(bar + 1).Split(',');
            for (int i = 0; i < subMeshes; i++)
            {
                string[] two = i < said.Length ? said[i].Split('=') : new[] { "Solid" };
                found.Add((Known(two[0]), two.Length > 1 ? two[1] : null));
            }
            return found;
        }

        /// <summary>One of the four materials of the agreement; Blender's "Leaf.001" is still Leaf.</summary>
        public static string Known(string material)
        {
            foreach (string name in new[] { "Leaf", "Glow", "Glass" })
                if (material.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return name;
            return "Solid";
        }

        /// <summary>An action's own name: Blender writes "Armature|Walk".</summary>
        public static string Action(string clip)
        {
            int bar = clip.LastIndexOf(Bar);
            return bar < 0 ? clip : clip.Substring(bar + 1);
        }

        private static readonly string[] looping = { "idle", "walk", "run", "trot", "graze", "look", "sway", "burn", "flicker", "breath", "hold", "reel", "warm", "chop", "readmap", "loop" };

        /// <summary>Does this action go round and round?</summary>
        public static bool Loops(string clip)
        {
            string name = Action(clip).ToLowerInvariant();
            foreach (string one in looping)
                if (name.Contains(one)) return true;
            return false;
        }
    }
}
