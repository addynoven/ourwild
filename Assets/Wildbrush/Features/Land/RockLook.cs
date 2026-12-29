using Wildbrush.World;

namespace Wildbrush.Land
{
    // Single rocks on stage. The cliffs and rocks' own file: fill in Show (and Live).

    internal sealed class RockLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Rock;
    }

    internal sealed class BoulderLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Boulder;
    }

    internal sealed class SeaStackLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.SeaStack;
    }
}
