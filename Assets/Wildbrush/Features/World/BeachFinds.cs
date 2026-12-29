namespace Wildbrush.World
{
    // The beach finds' own file: what lies on the sand, and placing one by hand.

    internal sealed class ShellRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Shell;
        public override bool Ready => false;
    }

    internal sealed class DriftwoodRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Driftwood;
        public override bool Ready => false;
    }
}
