using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The changing part of a valley (docs/adventure-valley.md, "Saving"): the world's blocks, the hour and what was
    /// written on the map. The land never changes. No Unity.
    /// </summary>
    public sealed class ValleySave
    {
        /// <summary>The block of the valley itself: wishes taken, what was given back, the bags by slot.</summary>
        public const string Own = "part.together";
        private const int Magic = 0x564c4c59, Format = 1, Largest = 32 << 20;

        public int Turn, Version;
        public float Hour;
        /// <summary>Names and places on the map, as the game writes them.</summary>
        public byte[] Map = new byte[0];
        public readonly SortedDictionary<string, byte[]> Blocks = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);

        /// <summary>The adventure's state, or null when there is none or it is broken.</summary>
        public AdventureState State()
        {
            if (!Blocks.TryGetValue(AdventureState.Block, out byte[] block)) return null;
            try { return AdventureState.Read(block); }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException) { return null; }
        }

        public byte[] Write()
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                to.Write(Magic);
                to.Write(Format);
                to.Write(Turn);
                to.Write(Version);
                to.Write(Hour);
                to.Write(Map.Length);
                to.Write(Map);
                to.Write(Blocks.Count);
                foreach (KeyValuePair<string, byte[]> block in Blocks)
                {
                    to.Write(block.Key);
                    to.Write(block.Value.Length);
                    to.Write(block.Value);
                }
            }
            return bytes.ToArray();
        }

        public static byte[] Zip(byte[] raw)
        {
            var bytes = new MemoryStream();
            using (var zip = new GZipStream(bytes, CompressionLevel.Fastest)) zip.Write(raw, 0, raw.Length);
            return bytes.ToArray();
        }

        /// <summary>Gzipped, beside the game. A browser has no threads: there it is done here.</summary>
        public static Task<byte[]> Zipped(byte[] raw, bool aside)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            aside = false;
#endif
            return aside ? Task.Run(() => Zip(raw)) : Task.FromResult(Zip(raw));
        }

        /// <summary>False for anything that is not a whole save.</summary>
        public static bool TryUnpack(byte[] zipped, out ValleySave save)
        {
            save = null;
            if (zipped == null) return false;
            try
            {
                var raw = new MemoryStream();
                using (var zip = new GZipStream(new MemoryStream(zipped), CompressionMode.Decompress))
                {
                    var piece = new byte[16 * 1024];
                    for (int got; (got = zip.Read(piece, 0, piece.Length)) > 0;)
                    {
                        raw.Write(piece, 0, got);
                        if (raw.Length > Largest) return false;
                    }
                }
                raw.Position = 0;
                var from = new BinaryReader(raw);
                if (from.ReadInt32() != Magic || from.ReadInt32() != Format) return false;
                var read = new ValleySave { Turn = from.ReadInt32(), Version = from.ReadInt32(), Hour = from.ReadSingle() };
                read.Map = Bytes(from);
                for (int i = from.ReadInt32(); i > 0; i--) read.Blocks[from.ReadString()] = Bytes(from);
                if (raw.Position != raw.Length) return false;
                save = read;
                return true;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }

        private static byte[] Bytes(BinaryReader from)
        {
            int length = from.ReadInt32();
            if (length < 0 || length > from.BaseStream.Length - from.BaseStream.Position) throw new InvalidDataException("cut");
            return from.ReadBytes(length);
        }
    }

    /// <summary>
    /// The valleys on this computer: land, one's own copy of the changing part, and the list. Every file is written
    /// beside and renamed, so a crash leaves the old one or the new one. Never the player's own adventure.
    /// </summary>
    public sealed class ValleyFiles
    {
        private readonly string root;
        private readonly object writing = new object();

        public ValleyFiles(string root) => this.root = root;

        public string Folder(string code) => Path.Combine(root, code);
        public string LandPath(string code) => Path.Combine(Folder(code), "land.wild");
        private string CopyPath(string code) => Path.Combine(Folder(code), "state.bin");

        public byte[] Land(string code) => Bytes(LandPath(code));
        public void PutLand(string code, byte[] land) => Put(LandPath(code), land);

        /// <summary>One's own copy, or null. A broken file is as none; the one written beside it is tried then.</summary>
        public ValleySave Copy(string code)
        {
            string path = CopyPath(code);
            if (ValleySave.TryUnpack(Bytes(path), out ValleySave save)) return save;
            return ValleySave.TryUnpack(Bytes(path + ".new"), out save) ? save : null;
        }

        public void PutCopy(string code, byte[] zipped) => Put(CopyPath(code), zipped);

        /// <summary>What was done without a line and is not yet safe with the others.</summary>
        private string OfflinePath(string code) => Path.Combine(Folder(code), "offline.bin");
        public byte[] Offline(string code) => Bytes(OfflinePath(code));
        public void PutOffline(string code, byte[] bytes) => Put(OfflinePath(code), bytes);

        public void DropOffline(string code)
        {
            foreach (string path in new[] { OfflinePath(code), OfflinePath(code) + ".new" })
                try { File.Delete(path); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        private static byte[] Bytes(string path)
        {
            try { return File.Exists(path) ? File.ReadAllBytes(path) : null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        /// <summary>False when the disk would not; the file as it was stays.</summary>
        public bool Put(string path, byte[] bytes)
        {
            lock (writing)
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string fresh = path + ".new";
                    using (var file = File.Create(fresh))
                    {
                        file.Write(bytes, 0, bytes.Length);
#if UNITY_WEBGL && !UNITY_EDITOR
                    }
                    // The browser's file system has neither a flush to the disk nor File.Replace.
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(fresh, path);
#else
                        file.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(fresh, path, null);
                    else File.Move(fresh, path);
#endif
                    return true;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    return false;
                }
        }

        private string ListPath => Path.Combine(root, "list.bin");

        /// <summary>Last played first.</summary>
        public List<Known> All()
        {
            var all = new List<Known>();
            byte[] bytes = Bytes(ListPath);
            if (bytes == null) return all;
            try
            {
                var from = new BinaryReader(new MemoryStream(bytes));
                for (int i = from.ReadInt32(); i > 0; i--)
                {
                    var one = new Known { Code = from.ReadString(), Title = from.ReadString(), Played = from.ReadInt64() };
                    one.Names = new string[from.ReadByte()];
                    for (int n = 0; n < one.Names.Length; n++) one.Names[n] = from.ReadString();
                    all.Add(one);
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                // What could be read stays.
            }
            all.Sort((a, b) => b.Played.CompareTo(a.Played));
            return all;
        }

        public void Keep(Known one)
        {
            List<Known> all = All();
            Known had = all.Find(k => k.Code == one.Code);
            if (string.IsNullOrEmpty(one.Title)) one.Title = had?.Title ?? "";
            all.Remove(had);
            all.Add(one);
            Write(all);
        }

        public void Forget(string code)
        {
            List<Known> all = All();
            if (all.RemoveAll(k => k.Code == code) > 0) Write(all);
        }

        private void Write(List<Known> all)
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                to.Write(all.Count);
                foreach (Known one in all)
                {
                    to.Write(one.Code);
                    to.Write(one.Title ?? "");
                    to.Write(one.Played);
                    to.Write((byte)(one.Names?.Length ?? 0));
                    foreach (string name in one.Names ?? new string[0]) to.Write(name ?? "");
                }
            }
            Put(ListPath, bytes.ToArray());
        }
    }
}
