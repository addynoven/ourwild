namespace Wildbrush.World
{
    // The land brushes' own file. Each does nothing yet and is on no toolbar. Fill in Cell (and Prepare
    // or Begin where needed; see Brush and Dab), then set Ready to true.

    internal sealed class RaiseBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Raise;
        public override bool Ready => false;
    }

    internal sealed class LowerBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Lower;
        public override bool Ready => false;
    }

    internal sealed class PushBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Push;
        public override bool Ready => false;
    }

    internal sealed class SmoothBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Smooth;
        public override bool Ready => false;
    }

    internal sealed class FlattenBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Flatten;
        public override bool Ready => false;
    }

    internal sealed class RoughenBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Roughen;
        public override bool Ready => false;
    }

    internal sealed class SandBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Sand;
        public override bool Ready => false;
    }

    internal sealed class GrassBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Grass;
        public override bool Ready => false;
    }

    internal sealed class BareRockBrush : Brush
    {
        public override ToolKind Kind => ToolKind.BareRock;
        public override bool Ready => false;
    }
}
