namespace Wildbrush.World
{
    // The cliffs and rocks' own file.

    // Placing a single rock: fill in Fits (and Ring, Reach, Clears), then set Ready to true.

    internal sealed class RockRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Rock;
        public override bool Ready => false;
    }

    internal sealed class BoulderRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Boulder;
        public override bool Ready => false;
    }

    internal sealed class SeaStackRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.SeaStack;
        public override bool Ready => false;
        public override string Name => "sea stack";
    }
}
