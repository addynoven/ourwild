using Wildbrush.World;

namespace Wildbrush.Land
{
    // Single beach finds on stage. The beach finds' own file: fill in Show.

    internal sealed class ShellLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Shell;
    }

    internal sealed class DriftwoodLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Driftwood;
    }
}
