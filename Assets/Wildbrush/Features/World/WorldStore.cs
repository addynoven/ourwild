using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Wildbrush.World
{
    /// <summary>One world in one small file.</summary>
    public static class WorldStore
    {
        private const int Magic = 0x57494c44; // "WILD"
        // 2 added where the walker left, 3 the time of day, 4 brushes as recipes, kept tile by tile,
        // 5 the sea, cliffs and placed things, 6 land in sixteenths up and down, painted ground, more
        // kinds of things, each with a size and a seed, 7 the season, names, the generator's code, where one has been
        // Version 9 keeps big worlds, maps tile by tile. 8 belongs to another line of the game and is
        // refused as a newer one. It is also for small worlds with places or blocks (a maker's cards). A world that
        // needs nothing new is still written as 7, for older games.
        private const int Version = 7, BigVersion = 9;
        // 10 is a huge world: the number of its maker and only the chunks that were changed, then as 9.
        private const int HugeVersion = 10;
        private const int MostThings = Things.Most;
        private const int LongestRecipe = BrushFile.LongestText * 4; // bytes
        private const int MostCabins = 4096;

        public static void Save(WorldData world, string path)
        {
            foreach (bool _ in Writing(world, path)) { }
        }

        /// <summary>Write on until this much time is used. True while there is more to do.</summary>
        public static bool Step(IEnumerator<bool> writing, double milliseconds)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (writing.MoveNext())
                if (watch.Elapsed.TotalMilliseconds >= milliseconds) return true;
            return false;
        }

        /// <summary>
        /// <see cref="Save"/> in small pieces, for where there are no threads (the browser): each step is a little
        /// of the file. The old file is replaced only by the last step; dropping the rest leaves it as it was.
        /// The world's maps must not change meanwhile.
        /// </summary>
        public static IEnumerable<bool> Writing(WorldData world, string path)
        {
            string fresh = path + ".new";
            using (var file = File.Create(fresh))
            using (var zip = new GZipStream(file, CompressionLevel.Fastest))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(Magic);
                int version = world.Huge ? HugeVersion : world.Big || world.Blocks.Count > 0 || world.Spots.Count > 0 ? BigVersion : Version;
                to.Write(version);
                to.Write(world.Size);
                to.Write(world.Seed);
                if (version == HugeVersion)
                    foreach (bool _ in WriteChunks(to, world.Chunks)) yield return true;
                else if (version == BigVersion)
                    foreach (bool _ in WriteTiledMaps(to, world)) yield return true;
                else WriteWholeMaps(to, world);
                foreach (bool _ in WritePainted(to, world, version)) yield return true;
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
                to.Write(world.Things.Count);
                foreach (Thing t in world.Things)
                {
                    to.Write((byte)t.Kind);
                    to.Write(t.X);
                    to.Write(t.Z);
                    to.Write(t.Yaw);
                    to.Write(t.Length);
                    to.Write(t.Size);
                    to.Write(t.Seed);
                }
                to.Write(world.Left.HasValue ? world.Left.Value.Boat : 0);
                WriteAbout(to, world);
                if (version >= BigVersion) WriteGame(to, world);
            }
            // Only a whole file replaces the old one.
#if UNITY_WEBGL && !UNITY_EDITOR
            // The browser's file system has neither a flush to the disk nor File.Replace.
            if (File.Exists(path))
            {
                string old = path + ".old";
                File.Delete(old);
                File.Move(path, old);
                File.Move(fresh, path);
                File.Delete(old);
            }
            else File.Move(fresh, path);
#else
            // On the disk before the old one goes: else a power cut leaves a file of nothing.
            using (var file = new FileStream(fresh, FileMode.Open, FileAccess.ReadWrite)) file.Flush(true);
            if (File.Exists(path)) File.Replace(fresh, path, null);
            else File.Move(fresh, path);
#endif
        }

        private static void WriteWholeMaps(BinaryWriter to, WorldData world)
        {
            var land = new byte[world.Land.Length * 2];
            for (int i = 0; i < world.Land.Length; i++)
            {
                land[i * 2] = (byte)world.Land[i];
                land[i * 2 + 1] = (byte)(world.Land[i] >> 8);
            }
            to.Write(land);
            foreach (byte[] map in world.Maps) to.Write(map);
        }

        /// <summary>The maker, how many chunks were changed, then each: its number, rising, its land and its maps.</summary>
        private static IEnumerable<bool> WriteChunks(BinaryWriter to, ChunkMap chunks)
        {
            to.Write(chunks.Maker);
            List<int> changed = chunks.Changed();
            to.Write(changed.Count);
            var land = new byte[LandChunk.Cells * 2];
            foreach (int i in changed)
            {
                LandChunk chunk = chunks.At(i);
                to.Write((ushort)i);
                Buffer.BlockCopy(chunk.Land, 0, land, 0, land.Length);
                to.Write(land);
                foreach (byte[] map in chunk.Maps) to.Write(map);
                yield return true;
            }
        }

        private static void ReadChunks(BinaryReader from, ChunkMap chunks, string path)
        {
            int all = chunks.Across * chunks.Across, count = from.ReadInt32();
            if (count < 0 || count > all) throw new InvalidDataException("Bad chunk count: " + path);
            for (int n = 0, last = -1; n < count; n++)
            {
                int i = from.ReadUInt16();
                if (i <= last || i >= all) throw new InvalidDataException("Bad chunk: " + path);
                last = i;
                // Its paint is the plan's still; only land and maps were changed.
                LandChunk chunk = chunks.Plan.Chunk(i % chunks.Across, i / chunks.Across);
                Buffer.BlockCopy(Bytes(from, LandChunk.Cells * 2, path), 0, chunk.Land, 0, LandChunk.Cells * 2);
                foreach (byte[] map in chunk.Maps) Bytes(from, LandChunk.Cells, path).CopyTo(map, 0);
                chunks.Put(i, chunk);
            }
        }

        /// <summary>The land, then each map: how many tiles are not empty, then each with its number, rising.</summary>
        private static IEnumerable<bool> WriteTiledMaps(BinaryWriter to, WorldData world)
        {
            const int tile = PaintLayer.Tile;
            int across = world.Size / tile;
            for (int plane = 0; plane <= WorldData.Layers; plane++)
            {
                int wide = plane == 0 ? 2 : 1;
                Array map = plane == 0 ? (Array)world.Land : world.Maps[plane - 1];
                var block = new byte[PaintLayer.TileCells * wide];
                bool Read(int t)
                {
                    int x = t % across * tile, z = t / across * tile;
                    for (int row = 0; row < tile; row++)
                        Buffer.BlockCopy(map, world.Cell(x, z + row) * wide, block, row * tile * wide, tile * wide);
                    return !PaintLayer.Blank(block);
                }
                var used = new List<int>();
                for (int t = 0; t < across * across; t++)
                {
                    if (Read(t)) used.Add(t);
                    if (t % 64 == 63) yield return true;
                }
                to.Write(used.Count);
                foreach (int t in used)
                {
                    Read(t);
                    to.Write((ushort)t);
                    to.Write(block);
                    yield return true;
                }
            }
        }

        private static void ReadTiledMaps(BinaryReader from, WorldData world, string path)
        {
            const int tile = PaintLayer.Tile;
            int across = world.Size / tile;
            for (int plane = 0; plane <= WorldData.Layers; plane++)
            {
                int wide = plane == 0 ? 2 : 1;
                Array map = plane == 0 ? (Array)world.Land : world.Maps[plane - 1];
                int count = from.ReadInt32();
                if (count < 0 || count > across * across) throw new InvalidDataException("Bad tile count: " + path);
                for (int i = 0, last = -1; i < count; i++)
                {
                    int t = from.ReadUInt16();
                    if (t <= last || t >= across * across) throw new InvalidDataException("Bad tile: " + path);
                    last = t;
                    byte[] block = Bytes(from, PaintLayer.TileCells * wide, path);
                    int x = t % across * tile, z = t / across * tile;
                    for (int row = 0; row < tile; row++)
                        Buffer.BlockCopy(block, row * tile * wide, map, world.Cell(x, z + row) * wide, tile * wide);
                }
            }
        }

        /// <summary>
        /// The seed of a huge world of the adventures' lands kept in this file, so that its plan can be made under
        /// a bar before <see cref="Load"/> asks for it all at once. Null for any other file, or none.
        /// </summary>
        public static int? PlanSeed(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (var file = File.OpenRead(path))
                using (var zip = new GZipStream(file, CompressionMode.Decompress))
                using (var from = new BinaryReader(zip))
                {
                    if (from.ReadInt32() != Magic || from.ReadInt32() != HugeVersion) return null;
                    from.ReadInt32();
                    int seed = from.ReadInt32();
                    return from.ReadInt32() == WorldPlans.Lands ? seed : (int?)null;
                }
            }
            // Load says what is wrong with it.
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Was this file written by a later game than this one?</summary>
        public static bool IsNewer(string path)
        {
            using (var file = File.OpenRead(path))
            using (var zip = new GZipStream(file, CompressionMode.Decompress))
            using (var from = new BinaryReader(zip))
            {
                if (from.ReadInt32() != Magic) return false;
                int version = from.ReadInt32();
                if (version != HugeVersion) return version > Version && version != BigVersion;
                // A huge world of a maker this game does not have is a later game's too.
                from.ReadInt32();
                from.ReadInt32();
                return !WorldPlans.Knows(from.ReadInt32());
            }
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
                    bool known = version >= 1 && version <= Version || version == BigVersion || version == HugeVersion;
                    int size = magic == Magic && known ? from.ReadInt32() : 0;
                    bool fits = version == HugeVersion ? size == WorldData.HugeSize
                        : size == WorldData.SmallSize || version == BigVersion && size == WorldData.BigSize;
                    if (!fits) throw new InvalidDataException("Not a world of this version: " + path);
                    int seed = from.ReadInt32();
                    int maker = version == HugeVersion ? from.ReadInt32() : WorldPlans.Blank;
                    if (!WorldPlans.Knows(maker)) throw new InvalidDataException("Unknown maker: " + path);
                    var world = new WorldData(seed, size, maker);
                    if (version == HugeVersion) ReadChunks(from, world.Chunks, path);
                    else if (version == BigVersion) ReadTiledMaps(from, world, path);
                    else ReadMaps(from, world, version, path);
                    if (version >= 4) ReadPainted(from, world, version, path);
                    else
                        // Before recipes, the three brushes had a whole map each, in this order.
                        foreach (BrushRecipe recipe in new[] { BrushRecipe.Forest, BrushRecipe.Meadow, BrushRecipe.Rocks })
                            ReadWholeMap(from, world, recipe, path);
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
                    if (version >= 5) ReadThings(from, world, version, path);
                    if (version >= 7) ReadAbout(from, world, path);
                    if (version >= BigVersion) ReadGame(from, world, path);
                    return world;
                }
                // Mono reports a broken or cut off stream as a plain IOException.
                catch (IOException e) when (!(e is FileNotFoundException))
                {
                    throw new InvalidDataException("World file is broken: " + path, e);
                }
            }
        }

        private static void ReadMaps(BinaryReader from, WorldData world, int version, string path)
        {
            int cells = world.Size * world.Size;
            if (version >= 6)
            {
                byte[] land = Bytes(from, cells * 2, path);
                for (int i = 0; i < cells; i++) world.Land[i] = (short)(land[i * 2] | land[i * 2 + 1] << 8);
                foreach (byte[] map in world.Maps) Bytes(from, cells, path).CopyTo(map, 0);
                return;
            }
            // Before version 6 the land only rose, in quarter metres.
            byte[] raise = Bytes(from, cells, path);
            for (int i = 0; i < cells; i++) world.Land[i] = (short)(raise[i] * 4);
            // Before the sea there were two maps, height and rivers.
            Bytes(from, cells, path).CopyTo(world.Maps[(int)Layer.Water], 0);
            if (version < 5) return;
            Bytes(from, cells, path).CopyTo(world.Maps[(int)Layer.Sea], 0);
            Bytes(from, cells, path).CopyTo(world.Maps[(int)Layer.Cliff], 0);
        }

        private static void ReadThings(BinaryReader from, WorldData world, int version, string path)
        {
            int things = from.ReadInt32();
            if (things < 0 || things > MostThings) throw new InvalidDataException("Bad thing count: " + path);
            for (int i = 0; i < things; i++)
            {
                int kind = from.ReadByte();
                if (kind >= (version >= 6 ? Things.Kinds : (int)ThingKind.Lighthouse + 1)) throw new InvalidDataException("Unknown thing: " + path);
                var t = new Thing
                {
                    Kind = (ThingKind)kind, X = from.ReadSingle(), Z = from.ReadSingle(), Yaw = from.ReadSingle(), Length = from.ReadSingle()
                };
                if (version >= 6)
                {
                    t.Size = from.ReadSingle();
                    t.Seed = from.ReadInt32();
                }
                if (!(Math.Abs(t.X) <= world.Half && Math.Abs(t.Z) <= world.Half && t.Length >= 0f && t.Length <= Things.LongestPier + 1f
                      && Math.Abs(t.Yaw) < 100000f && t.Size >= Things.SmallestSize && t.Size <= Things.LargestSize))
                    throw new InvalidDataException("A thing is out of the world: " + path);
                world.Things.Add(t);
            }
            int rowing = from.ReadInt32();
            if (world.Left.HasValue && rowing > 0 && rowing <= world.Things.Count && world.Things[rowing - 1].Kind == ThingKind.Boat)
            {
                Departure left = world.Left.Value;
                left.Boat = rowing;
                world.Left = left;
            }
        }

        private static byte[] Bytes(BinaryReader from, int count, string path)
        {
            byte[] read = from.ReadBytes(count);
            if (read.Length != count) throw new InvalidDataException("World file is cut short: " + path);
            return read;
        }

        private static void WriteText(BinaryWriter to, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            to.Write(bytes.Length);
            to.Write(bytes);
        }

        /// <summary>
        /// The season, the names, the generator's code and where one has been. What is out of bounds is
        /// brought inside, so that a saved file can always be opened again.
        /// </summary>
        private static void WriteAbout(BinaryWriter to, WorldData world)
        {
            to.Write((byte)((uint)world.Season <= (uint)Season.Spring ? world.Season : Season.Summer));
            int names = Math.Min(world.Names.Count, WorldData.MostNames);
            to.Write(names);
            float Inside(float v) => float.IsNaN(v) ? 0f : Math.Max(-world.Half, Math.Min(world.Half, v));
            for (int i = 0; i < names; i++)
            {
                PlaceName name = world.Names[i];
                to.Write((byte)((uint)name.Kind < WorldData.PlaceKinds ? name.Kind : PlaceKind.Land));
                to.Write(Inside(name.X));
                to.Write(Inside(name.Z));
                WriteText(to, Cut(name.Text, WorldData.LongestName));
                to.Write(name.Own);
            }
            WriteText(to, Cut(world.MadeFrom, WorldData.LongestMadeFrom));
            to.Write(world.Seen);
        }

        private static void ReadAbout(BinaryReader from, WorldData world, string path)
        {
            int season = from.ReadByte();
            if (season > (int)Season.Spring) throw new InvalidDataException("Unknown season: " + path);
            world.Season = (Season)season;
            int names = from.ReadInt32();
            if (names < 0 || names > WorldData.MostNames) throw new InvalidDataException("Bad name count: " + path);
            for (int i = 0; i < names; i++)
            {
                int kind = from.ReadByte();
                if (kind >= WorldData.PlaceKinds) throw new InvalidDataException("Unknown place: " + path);
                var name = new PlaceName { Kind = (PlaceKind)kind, X = from.ReadSingle(), Z = from.ReadSingle() };
                if (!(Math.Abs(name.X) <= world.Half && Math.Abs(name.Z) <= world.Half))
                    throw new InvalidDataException("A name is out of the world: " + path);
                name.Text = ReadShort(from, WorldData.LongestName, path);
                name.Own = from.ReadBoolean();
                world.Names.Add(name);
            }
            world.MadeFrom = ReadShort(from, WorldData.LongestMadeFrom, path);
            Bytes(from, world.Seen.Length, path).CopyTo(world.Seen, 0);
        }

        /// <summary>The places of a made map, then each kind of game's own block: name, length, bytes.</summary>
        private static void WriteGame(BinaryWriter to, WorldData world)
        {
            int places = Math.Min(world.Spots.Count, Spots.Most);
            to.Write(places);
            for (int i = 0; i < places; i++)
            {
                MapPlace place = world.Spots[i];
                to.Write((byte)place.Type);
                to.Write(place.X);
                to.Write(place.Z);
                to.Write(place.Yaw);
                to.Write(place.Radius);
                to.Write(place.Look);
            }
            var kept = new List<KeyValuePair<string, byte[]>>();
            foreach (KeyValuePair<string, byte[]> block in world.Blocks)
                if (block.Value != null && block.Value.Length <= WorldData.LargestBlock && block.Key.Length <= WorldData.LongestBlockName && kept.Count < WorldData.MostBlocks)
                    kept.Add(block);
            to.Write(kept.Count);
            foreach (KeyValuePair<string, byte[]> block in kept)
            {
                WriteText(to, block.Key);
                to.Write(block.Value.Length);
                to.Write(block.Value);
            }
        }

        private static void ReadGame(BinaryReader from, WorldData world, string path)
        {
            int places = from.ReadInt32();
            if (places < 0 || places > Spots.Most) throw new InvalidDataException("Bad place count: " + path);
            for (int i = 0; i < places; i++)
            {
                int type = from.ReadByte();
                if (type >= Spots.Types) throw new InvalidDataException("Unknown place: " + path);
                var place = new MapPlace
                {
                    Type = (PlaceType)type, X = from.ReadSingle(), Z = from.ReadSingle(), Yaw = from.ReadSingle(),
                    Radius = from.ReadSingle(), Look = from.ReadInt32()
                };
                if (!(Math.Abs(place.X) <= world.Half && Math.Abs(place.Z) <= world.Half && Math.Abs(place.Yaw) < 100000f
                      && place.Radius >= 0f && place.Radius <= world.Size))
                    throw new InvalidDataException("A place is out of the world: " + path);
                world.Spots.Add(place);
            }
            int blocks = from.ReadInt32();
            if (blocks < 0 || blocks > WorldData.MostBlocks) throw new InvalidDataException("Bad block count: " + path);
            for (int i = 0; i < blocks; i++)
            {
                string name = ReadShort(from, WorldData.LongestBlockName, path);
                int length = from.ReadInt32();
                if (length < 0 || length > WorldData.LargestBlock) throw new InvalidDataException("Bad block: " + path);
                world.Blocks[name] = Bytes(from, length, path);
            }
        }

        /// <summary>At most so many characters, never half of a pair.</summary>
        private static string Cut(string text, int most)
        {
            if (text == null) return "";
            if (text.Length <= most) return text;
            return text.Substring(0, char.IsHighSurrogate(text[most - 1]) ? most - 1 : most);
        }

        private static string ReadShort(BinaryReader from, int most, string path)
        {
            // No character takes more than three bytes.
            string text = ReadText(from, path, most * 3);
            if (text.Length > most) throw new InvalidDataException("A text is too long: " + path);
            return text;
        }

        private static string ReadText(BinaryReader from, string path, int longest = LongestRecipe)
        {
            int length = from.ReadInt32();
            if (length < 0 || length > longest) throw new InvalidDataException("Bad text length: " + path);
            return Encoding.UTF8.GetString(Bytes(from, length, path));
        }

        /// <summary>Each brush that has paint: its name, its recipe, and only the tiles it touched.</summary>
        private static IEnumerable<bool> WritePainted(BinaryWriter to, WorldData world, int version)
        {
            var painted = new List<PaintLayer>();
            foreach (PaintLayer layer in world.Painted)
                if (layer.Kept)
                    painted.Add(layer);
            to.Write(painted.Count);
            foreach (PaintLayer layer in painted)
            {
                WriteText(to, layer.Id);
                WriteText(to, layer.Text);
                var tiles = new List<int>();
                for (int i = 0; i < layer.Tiles.Length; i++)
                    if (layer.Keeps(i))
                        tiles.Add(i);
                to.Write(tiles.Count);
                foreach (int i in tiles)
                {
                    if (version >= BigVersion) to.Write((ushort)i);
                    else to.Write((byte)i);
                    to.Write(layer.Tiles[i]);
                    yield return true;
                }
            }
        }

        private static void ReadPainted(BinaryReader from, WorldData world, int version, string path)
        {
            int layers = from.ReadInt32();
            if (layers < 0 || layers > WorldData.MostPainted) throw new InvalidDataException("Bad brush count: " + path);
            var read = new HashSet<string>();
            for (int n = 0; n < layers; n++)
            {
                string id = ReadText(from, path), text = ReadText(from, path);
                if (!read.Add(id)) throw new InvalidDataException("A brush is there twice: " + path);
                // A huge world already has its plan's brushes: the file's tiles go over them.
                PaintLayer planned = world.Find(id);
                PaintLayer layer = planned ?? new PaintLayer(id, text, world.Size);
                int tiles = from.ReadInt32();
                if (tiles < 0 || tiles > layer.Tiles.Length) throw new InvalidDataException("Bad tile count: " + path);
                for (int i = 0; i < tiles; i++)
                {
                    int at = version >= BigVersion ? from.ReadUInt16() : from.ReadByte();
                    if (at >= layer.Tiles.Length) throw new InvalidDataException("Bad tile: " + path);
                    layer.Tiles[at] = Bytes(from, PaintLayer.TileCells, path);
                }
                if (planned == null) world.Painted.Add(layer);
            }
        }

        private static void ReadWholeMap(BinaryReader from, WorldData world, BrushRecipe recipe, string path)
        {
            byte[] map = Bytes(from, world.Size * world.Size, path);
            var layer = new PaintLayer(recipe, world.Size);
            for (int z = 0; z < world.Size; z++)
            for (int x = 0; x < world.Size; x++)
                layer.Set(x, z, map[world.Cell(x, z)]);
            if (!layer.Empty) world.Painted.Add(layer);
        }
    }
}
