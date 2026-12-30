using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What stands on a letter or a plan. The story part wrote the letters; a plan keeps its own name.</summary>
    public static class LetterWords
    {
        public static (string title, string words) Of(string id)
        {
            Blueprint plan = Blueprints.Of(id);
            foreach (Letter letter in Letters.All)
                if (string.Equals(letter.Id, id, StringComparison.Ordinal))
                    return (plan?.Name ?? letter.Title, letter.Text);
            return (plan?.Name ?? "A letter", plan?.Words ?? Letters.Of(id).Text);
        }
    }
}
