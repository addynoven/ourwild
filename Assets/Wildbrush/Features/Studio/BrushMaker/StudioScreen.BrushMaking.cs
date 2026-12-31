using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>What the brush maker asks of the screen.</summary>
    public sealed partial class StudioScreen
    {
        /// <summary>A brush's own note, as it sounds while painting.</summary>
        internal void HearBrush(BrushRecipe recipe) => sounds?.Painted(Tool.Grow(recipe), true);

        /// <summary>
        /// For scripted pictures: the brush maker with this brush on it, or in its list, the player's brushes
        /// read from <paramref name="folder"/>.
        /// </summary>
        public bool PictureBrushMaker(BrushRecipe recipe, bool list, string folder)
        {
            ShutPage();
            BrushMakerPage.Folder = folder;
            if (!OpenBrushMaker()) return false;
            ((BrushMakerPage)page).Show(recipe, list);
            return true;
        }

        public void ClosePages() => ShutPage();

        /// <summary>Open the brush maker without its key (a brush that came by a link). False if now is not the time.</summary>
        internal bool OpenBrushMaker()
        {
            if (page != null || Visiting || Walker != null || Moving || Quiet || StudioPages.BrushMaker == null) return false;
            OpenPage(StudioPages.BrushMaker, UnityEngine.InputSystem.Key.B);
            return page != null;
        }
    }
}
