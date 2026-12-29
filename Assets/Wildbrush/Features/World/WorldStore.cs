using System.IO;
using System.IO.Compression;

namespace Wildbrush.World
{
    /// <summary>One world in one small file.</summary>
    public static class WorldStore
    {
        private const int Magic = 0x57494c44; // "WILD"
        private const int Version = 3; // 2 added where the walker left, 3 the time of day
        private const int MostCabins = 4096;

        public static void Save(WorldData world, string path)
        {
            string fresh = path + ".new";
            using (var file = File.Create(fresh))
            using (var zip = new GZipStream(file, CompressionLevel.Fastest))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(Magic);
                to.Write(Version);
                to.Write(WorldData.Size);
                to.Write(world.Seed);
                foreach (byte[] map in world.Maps) to.Write(map);
                to.Write(world.Cabins.Count);
                foreach (Cabin c in world.Cabins)
                {
                    to.Write(c.X);
                    to.Write(c.Z);
                    to.Write(c.Yaw);
                }
                to.Write(world.Left.HasValue);
                if (world.Left.HasValue)
                {
                    Departure d = world.Left.Value;
                    to.Write(d.X);
                    to.Write(d.Y);
                    to.Write(d.Z);
                    to.Write(d.Yaw);
                    to.Write(d.Pitch);
                    to.Write(d.Flying);
                }
                to.Write(world.Hour);
                to.Write(world.Stopped);
            }
            // Only a whole file replaces the old one.
            // Not File.Replace: the browser's file system does not have it.
            if (File.Exists(path))
            {
                string old = path + ".old";
                File.Delete(old);
                File.Move(path, old);
                File.Move(fresh, path);
                File.Delete(old);
            }
            else File.Move(fresh, path);
        }

        /// <summary>Null if there is no file. Throws <see cref="InvalidDataException"/> if it is not a world.</summary>
        public static WorldData Load(string path)
        {
            if (!File.Exists(path)) return null;
            using (var file = File.OpenRead(path))
            using (var zip = new GZipStream(file, CompressionMode.Decompress))
            using (var from = new BinaryReader(zip))
            {
                try
                {
                    int magic = from.ReadInt32(), version = from.ReadInt32();
                    if (magic != Magic || version < 1 || version > Version || from.ReadInt32() != WorldData.Size)
                        throw new InvalidDataException("Not a world of this version: " + path);
                    var world = new WorldData(from.ReadInt32());
                    foreach (byte[] map in world.Maps)
                    {
                        byte[] read = from.ReadBytes(map.Length);
                        if (read.Length != map.Length) throw new InvalidDataException("World file is cut short: " + path);
                        read.CopyTo(map, 0);
                    }
                    int cabins = from.ReadInt32();
                    if (cabins < 0 || cabins > MostCabins) throw new InvalidDataException("Bad cabin count: " + path);
                    for (int i = 0; i < cabins; i++)
                        world.Cabins.Add(new Cabin { X = from.ReadSingle(), Z = from.ReadSingle(), Yaw = from.ReadSingle() });
                    if (version >= 2 && from.ReadBoolean())
                        world.Left = new Departure
                        {
                            X = from.ReadSingle(), Y = from.ReadSingle(), Z = from.ReadSingle(),
                            Yaw = from.ReadSingle(), Pitch = from.ReadSingle(), Flying = from.ReadBoolean()
                        };
                    if (version >= 3)
                    {
                        float hour = from.ReadSingle();
                        world.Hour = hour >= 0f && hour < 24f ? hour : DayClock.Start;
                        world.Stopped = from.ReadBoolean();
                    }
                    return world;
                }
                // Mono reports a broken or cut off stream as a plain IOException.
                catch (IOException e) when (!(e is FileNotFoundException))
                {
                    throw new InvalidDataException("World file is broken: " + path, e);
                }
            }
        }
    }
}
