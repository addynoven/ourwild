using Wildbrush.World;

namespace Wildbrush.Land
{
    // Single trees, bushes and plants on stage (round 2).

    internal sealed class TreeLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Tree;
    }

    internal sealed class BushLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Bush;
    }

    internal sealed class PlantLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Plant;
    }
}
