using System;
using System.IO;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Where a world's cards are kept. A wide world keeps them in its own file. The file of a painted world
    /// keeps no blocks yet, so its cards lie beside it, found again by the world's seed. Once WorldStore
    /// keeps blocks in every world, the block comes first and this shelf can go.
    /// </summary>
    public static class CardShelf
    {
        public static string Folder => Path.Combine(Application.persistentDataPath, "cards");

        private static string File_(WorldData world, string folder) => Path.Combine(folder, world.Seed + ".cards");

        public static CardBook Load(WorldData world, string folder)
        {
            if (world.Big || world.Blocks.ContainsKey(CardBook.Block)) return CardBook.Of(world);
            try
            {
                string file = File_(world, folder);
                if (File.Exists(file) && new FileInfo(file).Length <= WorldData.LargestBlock) return CardBook.Read(File.ReadAllBytes(file));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("cards not read: " + e.Message);
            }
            return new CardBook();
        }

        /// <summary>Into the world, and beside it when its file would not keep them. False when that failed.</summary>
        public static bool Save(CardBook book, WorldData world, string folder)
        {
            if (book.Foreign) return false;
            book.Put(world);
            if (world.Big) return true;
            try
            {
                string file = File_(world, folder);
                if (world.Blocks.TryGetValue(CardBook.Block, out byte[] block))
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(file, block);
                }
                else if (File.Exists(file)) File.Delete(file);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("cards not kept: " + e.Message);
                return false;
            }
        }
    }
}
