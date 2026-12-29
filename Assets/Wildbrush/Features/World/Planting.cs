namespace Wildbrush.World
{
    // Placing a single tree, bush or plant (round 2).

    internal sealed class TreeRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Tree;
        public override bool Ready => false;
    }

    internal sealed class BushRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Bush;
        public override bool Ready => false;
    }

    internal sealed class PlantRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Plant;
        public override bool Ready => false;
    }
}
