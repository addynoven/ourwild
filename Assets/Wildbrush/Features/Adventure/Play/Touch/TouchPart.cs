using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Tells the overlay what only the adventure knows: the tools one has, what is in the hand, whether a line
    /// is out. It draws nothing and, without fingers, does nothing.
    /// </summary>
    public sealed class TouchPart : Part
    {
        private const float AsksEvery = .2f;
        private readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        private float asked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("touch", 95, () => new TouchPart());

        public override void Tick(float step)
        {
            if (!StudioScreen.Touching || (asked -= step) > 0f) return;
            asked = AsksEvery;
            string held = Play.Me.Held;
            AdventureThumbs.Tools.Clear();
            for (int i = 0; i < Tools.Order.Length; i++)
            {
                string id = Tools.Order[i];
                if (Play.Me.Bag.Count(id) == 0 && Play.State.Store.Count(id) == 0) continue;
                AdventureThumbs.Tools.Add(((Key)((int)Key.Digit1 + i), Icon(id), Items.Of(id).Name, id == held));
            }
            AdventureThumbs.Held = held != null ? Icon(held) : null;
            AdventureThumbs.Line = Play.Get<ILine>()?.Holds ?? false;
            AdventureThumbs.Rod = held == Tools.Rod;
            AdventureThumbs.Car = Play.Get<IWheel>()?.Aboard ?? false;
            AdventureThumbs.Boat = Play.Get<ILine>()?.BoatDeed;
        }

        private Texture2D Icon(string id)
        {
            if (!icons.TryGetValue(id, out Texture2D icon)) icons[id] = icon = Resources.Load<Texture2D>("Models/" + Items.Of(id).Icon);
            return icon;
        }

        public override void End() => AdventureThumbs.Clear();
    }
}
