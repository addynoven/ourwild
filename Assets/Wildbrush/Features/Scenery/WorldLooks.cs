using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>One look a world can have: what is saved, what its card says and shows, and what it switches on.</summary>
    public sealed class WorldLook
    {
        /// <summary>Saved with the world and told to friends; "" is Classic, as in a world that says nothing.</summary>
        public readonly string Id;
        public readonly string Name;
        /// <summary>The picture of its card, in Resources/Looks.</summary>
        public readonly string Card;
        /// <summary>The theme of <see cref="PcLook.Dreaming"/>: its own colours, mist, sky and mood.</summary>
        public readonly bool Dream;

        public WorldLook(string id, string name, string card, bool dream)
        {
            Id = id;
            Name = name;
            Card = card;
            Dream = dream;
        }
    }

    /// <summary>The list of looks. A new one is one more row here, and its picture.</summary>
    public static class WorldLooks
    {
        public static readonly WorldLook Classic = new WorldLook("", "Classic", "classic", false);
        public static readonly WorldLook Dreamy = new WorldLook("dreamy", "Dreamy", "dreamy", true);
        public static readonly WorldLook[] All = { Classic, Dreamy };

        /// <summary>What is preselected for a new world.</summary>
        public static WorldLook New => Dreamy;

        /// <summary>The look of this name; Classic for none, and for one from a later game.</summary>
        public static WorldLook Of(string id)
        {
            foreach (WorldLook look in All)
                if (look.Id == id)
                    return look;
            return Classic;
        }

        /// <summary>Which games can show more than Classic.</summary>
        public static bool Able(RuntimePlatform platform, bool oldLook) =>
            !oldLook
            && (platform == RuntimePlatform.LinuxPlayer || platform == RuntimePlatform.WindowsPlayer
                || platform == RuntimePlatform.LinuxEditor || platform == RuntimePlatform.WindowsEditor);

        /// <summary>
        /// The graphics, the same for every look. <paramref name="can"/>: this game has the PC's graphics (a PC without
        /// -oldlook). <paramref name="light"/>: the player's "Graphics: light": plain models, no living grass, no real
        /// shadows (<c>Simple</c>).
        /// </summary>
        public static (bool Pc, bool Fine, bool Grass, bool Simple) Switches(bool can, bool light) =>
            can ? (true, !light, !light, light) : default;

        /// <summary>Whether a world of this look is shown in Dreamy's theme.</summary>
        public static bool Dreams(WorldLook look, bool can) => can && look.Dream;
    }
}
