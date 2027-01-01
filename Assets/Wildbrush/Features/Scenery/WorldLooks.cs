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
        /// <summary>The PC light (<see cref="PcLook"/>): shadows, fog, its own colours and sky.</summary>
        public readonly bool PcLight;
        public readonly bool FineModels;
        public readonly bool LivingGrass;

        public WorldLook(string id, string name, string card, bool pcLight, bool fineModels, bool livingGrass)
        {
            Id = id;
            Name = name;
            Card = card;
            PcLight = pcLight;
            FineModels = fineModels;
            LivingGrass = livingGrass;
        }
    }

    /// <summary>The list of looks. A new one is one more row here, and its picture.</summary>
    public static class WorldLooks
    {
        public static readonly WorldLook Classic = new WorldLook("", "Classic", "classic", false, false, false);
        public static readonly WorldLook Dreamy = new WorldLook("dreamy", "Dreamy", "dreamy", true, true, true);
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
        /// What is switched on for a world of this look. <paramref name="can"/>: this game can show more than Classic
        /// (a PC without -oldlook). <paramref name="light"/>: the player's "Graphics: light", which keeps the
        /// colours, sky and mist and drops what costs (<c>Simple</c>).
        /// </summary>
        public static (bool Pc, bool Fine, bool Grass, bool Simple) Switches(WorldLook look, bool can, bool light) =>
            can ? (look.PcLight, look.FineModels && !light, look.LivingGrass, look.PcLight && light) : default;
    }
}
