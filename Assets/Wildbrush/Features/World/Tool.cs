using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    public enum ToolKind
    {
        Hills,
        Water,
        Grow,
        Cabin,
        Erase
    }

    /// <summary>What is in the painter's hand: a fixed tool, or a brush that grows things by its recipe.</summary>
    public readonly struct Tool : IEquatable<Tool>
    {
        public readonly ToolKind Kind;
        /// <summary>Set for a growing brush only.</summary>
        public readonly BrushRecipe Recipe;

        private Tool(ToolKind kind, BrushRecipe recipe = null)
        {
            Kind = kind;
            Recipe = recipe;
        }

        public static readonly Tool Hills = new Tool(ToolKind.Hills);
        public static readonly Tool Water = new Tool(ToolKind.Water);
        public static readonly Tool Cabin = new Tool(ToolKind.Cabin);
        public static readonly Tool Erase = new Tool(ToolKind.Erase);

        public static Tool Grow(BrushRecipe recipe) => new Tool(ToolKind.Grow, recipe);

        public static Tool Forest => Grow(BrushRecipe.Forest);
        public static Tool Meadow => Grow(BrushRecipe.Meadow);
        public static Tool Rocks => Grow(BrushRecipe.Rocks);

        /// <summary>The toolbar from left to right: hills, water, the shelf of brushes, cabin, erase.</summary>
        public static IReadOnlyList<Tool> Bar { get; } = MakeBar();

        private static Tool[] MakeBar()
        {
            var bar = new List<Tool> { Hills, Water };
            foreach (BrushRecipe recipe in BrushRecipe.Shelf) bar.Add(Grow(recipe));
            bar.Add(Cabin);
            bar.Add(Erase);
            return bar.ToArray();
        }

        public bool Equals(Tool other) => Kind == other.Kind && Recipe?.Id == other.Recipe?.Id;
        public override bool Equals(object other) => other is Tool tool && Equals(tool);
        public override int GetHashCode() => (int)Kind * 397 ^ (Recipe?.Id.GetHashCode() ?? 0);
        public static bool operator ==(Tool a, Tool b) => a.Equals(b);
        public static bool operator !=(Tool a, Tool b) => !a.Equals(b);
        public override string ToString() => Kind == ToolKind.Grow ? Recipe.Name : Kind.ToString();
    }
}
