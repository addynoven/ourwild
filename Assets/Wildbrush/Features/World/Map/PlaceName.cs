using System;

// The shapes agreed for save version 7. They live here until the world's own files hold them; the
// builder may move them next to WorldData as they are.
namespace Wildbrush.World
{
    /// <summary>Saved as these numbers: add new kinds at the end only.</summary>
    public enum PlaceKind
    {
        World,
        Lake,
        Pond,
        River,
        Wood,
        Hilltop,
        Meadow,
        Bay,
        Island,
        Cape,
        Sea
    }

    /// <summary>A named place. Own is a name the player typed: it is never changed or taken away.</summary>
    public struct PlaceName
    {
        public PlaceKind Kind;
        public float X, Z;
        public string Text;
        public bool Own;
    }
}
