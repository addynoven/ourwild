using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>What a guest wishes of the host's animals.</summary>
    internal enum AnimalWish : byte { Noise, Food, Stroke, Crouch }

    /// <summary>One thing heard or seen among the host's animals, and whose walker it was about.</summary>
    internal struct SharedNews
    {
        public string What;
        public int Id, With;
        public Species Species;
        public Vector3 At;
    }

    /// <summary>
    /// The host's animals on the wire (kinds 33 and 34, docs/adventure-together.md). Written by the host from its
    /// <see cref="Wilds"/>, read by a guest into its own, which does no thinking and only glides.
    /// </summary>
    internal sealed class SharedAnimals
    {
        /// <summary>Only those this near to some player are told.</summary>
        public const float Within = 120f;
        private const int Most = 1000;
        private static readonly string[] poses = { null, "LieDown", "Sit" };

        private struct To
        {
            public Vector3 At;
            public float Yaw;
        }

        private readonly Dictionary<int, Beast> beasts = new Dictionary<int, Beast>();
        private readonly Dictionary<int, To> targets = new Dictionary<int, To>();
        private readonly HashSet<int> seen = new HashSet<int>();
        private readonly List<int> gone = new List<int>();
        private readonly List<Beast> near = new List<Beast>();

        /// <summary>Where the players are, the host first.</summary>
        public byte[] Write(Wilds wilds, IReadOnlyList<Vector3> players, IReadOnlyList<SharedNews> news)
        {
            near.Clear();
            foreach (Beast b in wilds.Beasts)
                foreach (Vector3 at in players)
                {
                    float x = b.At.x - at.x, z = b.At.z - at.z;
                    if (x * x + z * z > Within * Within) continue;
                    near.Add(b);
                    break;
                }
            var bytes = new MemoryStream();
            var to = new BinaryWriter(bytes);
            to.Write(SharedKind.Animals);
            to.Write((ushort)Math.Min(Most, near.Count));
            for (int i = 0; i < near.Count && i < Most; i++)
            {
                Beast b = near[i];
                to.Write((ushort)b.Id);
                to.Write((byte)((int)b.Species | (b.Stag ? 128 : 0)));
                to.Write((byte)b.Mood);
                to.Write((byte)Math.Max(0, Array.IndexOf(poses, b.Pose)));
                to.Write(Byte(b.Down * 255f));
                to.Write(Short(b.At.x * 40f));
                to.Write(Short(b.At.y * 40f));
                to.Write(Short(b.At.z * 40f));
                to.Write((ushort)(Mathf.Repeat(b.Yaw, 360f) * 182f));
                to.Write(Byte(b.Speed * 20f));
            }
            int foods = 0;
            foreach (Food food in wilds.Foods)
                if (food.Given && food.Left > 0f) foods++;
            to.Write((byte)Math.Min(255, foods));
            foreach (Food food in wilds.Foods)
                if (food.Given && food.Left > 0f && foods-- > 0)
                {
                    to.Write(food.Item);
                    Write(to, food.At);
                    to.Write(Byte(food.Left * 255f));
                }
            Write(to, news);
            to.Flush();
            return bytes.ToArray();
        }

        /// <summary>
        /// What happened, by itself. Where the animals are may get lost on a straight line (docs/adventure-direct.md),
        /// this may not: it goes over the server.
        /// </summary>
        public static byte[] News(IReadOnlyList<SharedNews> news)
        {
            var bytes = new MemoryStream();
            var to = new BinaryWriter(bytes);
            to.Write(SharedKind.AnimalNews);
            Write(to, news);
            to.Flush();
            return bytes.ToArray();
        }

        private static void Write(BinaryWriter to, IReadOnlyList<SharedNews> news)
        {
            to.Write((byte)Math.Min(255, news.Count));
            for (int i = 0; i < news.Count && i < 255; i++)
            {
                SharedNews one = news[i];
                to.Write(one.What);
                to.Write((ushort)one.Id);
                to.Write((byte)one.With);
                to.Write((byte)one.Species);
                Write(to, one.At);
            }
        }

        public static bool ReadNews(byte[] payload, List<SharedNews> news)
        {
            if (payload.Length < 2 || payload[0] != SharedKind.AnimalNews) return false;
            try
            {
                Read(new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1)), news);
                return true;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }

        private static void Read(BinaryReader from, List<SharedNews> news)
        {
            for (int i = from.ReadByte(); i > 0; i--)
                news.Add(new SharedNews
                {
                    What = from.ReadString(), Id = from.ReadUInt16(), With = from.ReadByte(),
                    Species = (Species)Math.Min((int)from.ReadByte(), (int)Species.Songbird), At = Vector(from),
                });
        }

        /// <summary>A guest: the host's word into its own animals. <paramref name="news"/> gets what happened.</summary>
        public bool Read(byte[] payload, Wilds wilds, List<SharedNews> news)
        {
            if (payload.Length < 3 || payload[0] != SharedKind.Animals) return false;
            try
            {
                var from = new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1));
                seen.Clear();
                for (int i = from.ReadUInt16(); i > 0; i--)
                {
                    int id = from.ReadUInt16(), kind = from.ReadByte(), mood = from.ReadByte(), pose = from.ReadByte();
                    float down = from.ReadByte() / 255f;
                    var to = new To { At = new Vector3(from.ReadInt16() / 40f, from.ReadInt16() / 40f, from.ReadInt16() / 40f) };
                    to.Yaw = from.ReadUInt16() / 182f;
                    float speed = from.ReadByte() / 20f;
                    if ((kind & 127) > (int)Species.Songbird || mood > (int)Mood.Lead || pose >= poses.Length) return false;
                    var species = (Species)(kind & 127);
                    if (!beasts.TryGetValue(id, out Beast b) || b.Species != species)
                    {
                        if (b != null) wilds.Beasts.Remove(b);
                        beasts[id] = b = new Beast
                        {
                            Id = id, Species = species, Nature = Nature.Of(species), Stag = (kind & 128) != 0,
                            At = to.At, Yaw = to.Yaw, Seed = id * .137f % 1f,
                        };
                        wilds.Beasts.Add(b);
                    }
                    targets[id] = to;
                    seen.Add(id);
                    b.Turn((Mood)mood, 1f);
                    b.Pose = poses[pose];
                    b.Down = down;
                    b.Speed = speed;
                    // A bird on the wing is told as flying: neither taking off late nor landing.
                    b.Air = 1f;
                    b.AirLeft = 5f;
                }
                gone.Clear();
                foreach (int id in beasts.Keys)
                    if (!seen.Contains(id))
                        gone.Add(id);
                foreach (int id in gone)
                {
                    wilds.Beasts.Remove(beasts[id]);
                    beasts.Remove(id);
                    targets.Remove(id);
                }
                Foods(from, wilds);
                Read(from, news);
                return true;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }

        /// <summary>Food left there: the same one stays the same object, for its plate.</summary>
        private static void Foods(BinaryReader from, Wilds wilds)
        {
            var there = new List<Food>();
            for (int i = from.ReadByte(); i > 0; i--)
            {
                string item = from.ReadString();
                Vector3 at = Vector(from);
                float left = from.ReadByte() / 255f;
                Food had = null;
                foreach (Food food in wilds.Foods)
                    if (food.Item == item && (food.At - at).sqrMagnitude < .01f)
                        had = food;
                if (had == null) wilds.Foods.Add(had = new Food { Item = item, At = at });
                had.Left = left;
                there.Add(had);
            }
            // Those no longer told are eaten up: the part takes their plates and drops them.
            foreach (Food food in wilds.Foods)
                if (!there.Contains(food))
                    food.Left = 0f;
        }

        /// <summary>A guest, each frame: glide towards where the host has them.</summary>
        public void Glide(Wilds wilds, Vector3 me, float step)
        {
            float share = 1f - Mathf.Exp(-step * 8f);
            foreach (KeyValuePair<int, Beast> pair in beasts)
            {
                Beast b = pair.Value;
                To to = targets[pair.Key];
                float t = (to.At - b.At).sqrMagnitude > 25f ? 1f : share;
                b.At = Vector3.Lerp(b.At, to.At, t);
                float turn = TogetherMessages.Wrap(to.Yaw - b.Yaw) * t;
                b.Yaw = Mathf.Repeat(b.Yaw + turn, 360f);
                b.Turning = step > 0f ? turn / step : 0f;
                b.For += step;
                float x = b.At.x - me.x, z = b.At.z - me.z;
                b.Far = Mathf.Sqrt(x * x + z * z);
                if (b.Species != Species.Duck && b.Mood != Mood.Fly && b.Speed > 0f) b.Up = wilds.Footing.Slope(b.At.x, b.At.z, b.Nature.Girth + .25f);
            }
        }

        public Beast Of(int id) => beasts.TryGetValue(id, out Beast b) ? b : null;

        public static byte[] Wish(AnimalWish wish, string item = "", Vector3 at = default, float amount = 0f)
        {
            var bytes = new MemoryStream();
            var to = new BinaryWriter(bytes);
            to.Write(SharedKind.AnimalWish);
            to.Write((byte)wish);
            to.Write(item ?? "");
            Write(to, at);
            to.Write(amount);
            to.Flush();
            return bytes.ToArray();
        }

        public static bool TryWish(byte[] payload, out AnimalWish wish, out string item, out Vector3 at, out float amount)
        {
            wish = default;
            item = "";
            at = default;
            amount = 0f;
            if (payload.Length < 2 || payload[0] != SharedKind.AnimalWish) return false;
            try
            {
                var from = new BinaryReader(new MemoryStream(payload, 1, payload.Length - 1));
                wish = (AnimalWish)from.ReadByte();
                item = from.ReadString();
                at = Vector(from);
                amount = from.ReadSingle();
                return !float.IsNaN(at.x + at.y + at.z + amount) && !float.IsInfinity(at.x + at.y + at.z + amount);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }

        private static void Write(BinaryWriter to, Vector3 at)
        {
            to.Write(at.x);
            to.Write(at.y);
            to.Write(at.z);
        }

        private static Vector3 Vector(BinaryReader from) => new Vector3(from.ReadSingle(), from.ReadSingle(), from.ReadSingle());
        private static byte Byte(float value) => (byte)Math.Max(0, Math.Min(255, (int)(value + .5f)));
        private static short Short(float value) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(value)));
    }
}
