using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>What the brush maker asks of the screen.</summary>
    public sealed partial class StudioScreen
    {
        /// <summary>A brush's own note, as it sounds while painting.</summary>
        internal void HearBrush(BrushRecipe recipe) => sounds?.Painted(Tool.Grow(recipe), true);

        /// <summary>Open the brush maker without its key (a brush that came by a link). False if now is not the time.</summary>
        internal bool OpenBrushMaker()
        {
            if (page != null || Visiting || Walker != null || Moving || Quiet || StudioPages.BrushMaker == null) return false;
            OpenPage(StudioPages.BrushMaker);
            return page != null;
        }
    }
}
