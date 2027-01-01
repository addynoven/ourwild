using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The tools on the digits 1 to 5, and the small row that shows them for a moment.</summary>
    public sealed class Tools
    {
        public const string Lantern = "lantern", Rod = "rod";
        /// <summary>Digit 1 is the first.</summary>
        public static readonly string[] Order = { "axe", Rod, Lantern, "pick", "mug" };

        private const float Stays = 2f, Comes = .15f, Goes = .4f;

        private readonly Texture2D[] icons = new Texture2D[Order.Length];
        private float since = float.MaxValue;

        /// <summary>
        /// What is in the hand after this tool's digit: it, nothing if it was there already, and what was held
        /// if one does not have it.
        /// </summary>
        public static string Press(string tool, string held, bool owned) => held == tool ? null : owned ? tool : held;

        /// <summary>How a tool lies in the hand, by its item id.</summary>
        internal static (Carry how, string[] holds, float round) Carried(string id)
        {
            switch (id)
            {
                // Carried in one hand, breathing; the swing brings the other to it.
                case "axe": return (Carry.Haft, new[] { "HoldAxe", "Chop" }, -1f);
                case "pick": return (Carry.Haft, new[] { "HoldPick", "Mine", "Chop" }, -1f);
                case Deed.Can: return (Carry.Upright, new[] { "Water", "HoldMug" }, 0f);
                case "wood": return (Carry.Log, new[] { "Stoke" }, 0f);
                case Rod: return (Carry.Rod, new[] { "HoldRod" }, -1f);
                case Lantern:
                case "basket":
                case "bucket": return (Carry.Hang, new[] { "HoldLantern" }, -1f);
                case "compass": return (Carry.Dial, new[] { "HoldMug" }, 2f);
                case "map": return (Carry.Sheet, new[] { "HoldMap", "ReadMap" }, -1f);
                default:
                    // A meal lies on the hand as it does before one eats it; tea has a handle.
                    if (id != "herb_tea" && Items.Of(id).Kind == ItemKind.Meal) return (Carry.Dish, new[] { "Eat", "HoldMug" }, 0f);
                    // After two seconds that action takes a sip: that is "drink".
                    return (Carry.Upright, new[] { "HoldMug" }, 2f);
            }
        }

        public void Load()
        {
            for (int i = 0; i < icons.Length; i++) icons[i] = Resources.Load<Texture2D>("Models/" + Items.Of(Order[i]).Icon);
        }

        public void Show() => since = since < Stays ? Mathf.Min(since, Comes) : 0f;

        public void Tick(float step)
        {
            if (since < Stays) since += step;
        }

        /// <summary>From OnGUI: the tools one has, the one in the hand ringed.</summary>
        public void Draw(string held, IReadOnlyList<bool> owned)
        {
            // Only pictures and words, nothing to press: the layout pass has no use for them.
            if (since >= Stays || Event.current.type != EventType.Repaint) return;
            float come = Mathf.SmoothStep(0f, 1f, Ui.Come(since, Comes)), go = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Stays - since) / Goes));
            float side = Mathf.Max(34f, Screen.height / 18f), gap = side * .5f, was = Ui.Alpha;
            int count = 0;
            foreach (bool one in owned) count += one ? 1 : 0;
            if (count == 0) return;
            Ui.Alpha = was * come * go;
            float x = (Screen.width - count * side - (count - 1) * gap) / 2f, y = Screen.height * .8f + (1f - come) * side * .2f;
            for (int i = 0; i < Order.Length; i++)
            {
                if (!owned[i]) continue;
                var at = new Rect(x, y, side, side);
                bool chosen = Order[i] == held;
                Ui.Pool(new Rect(at.x - side * .4f, at.y - side * .4f, side * 1.8f, side * 1.8f), chosen ? .5f : .3f);
                var tint = new Color(1f, 1f, 1f, chosen ? 1f : .6f);
                if (icons[i] != null) Ui.Picture(at, icons[i], tint);
                else Ui.Label(at, Items.Of(Order[i]).Name, side * .26f, Ui.Cream);
                if (chosen) Ui.Icon(new Rect(at.x - side * .22f, at.y - side * .22f, side * 1.44f, side * 1.44f), "ring", Ui.Gold);
                Ui.Label(new Rect(at.x, at.yMax + side * .2f, side, side * .4f), (i + 1).ToString(), side * .3f, chosen ? Ui.Gold : Ui.Cream);
                x += side + gap;
            }
            Ui.Alpha = was;
        }
    }
}
