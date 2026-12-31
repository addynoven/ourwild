using UnityEngine;

namespace Wildbrush.Studio
{
    public sealed partial class StudioScreen
    {
        /// <summary>The thumb stick as it lies now, for what is steered and not walked (the old car). Zero without fingers.</summary>
        internal Vector2 Stick => finger.Stick;
    }
}
