using System;
using System.Reflection;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// What a letter says. The story part has them (<c>Letters.Of(id)</c>); it is looked up by name, so that
    /// the sketchbook works with and without it.
    /// </summary>
    public static class LetterWords
    {
        public const string Faded = "The ink has run. Only a few words are left: come by the lake in the evening.";

        public static (string title, string words) Of(string id)
        {
            Blueprint plan = Blueprints.Of(id);
            string title = plan?.Name ?? "A letter";
            object told = Ask(id);
            string words = told as string;
            if (told != null && words == null)
            {
                words = Read(told, "Words") ?? Read(told, "Text") ?? Read(told, "Body");
                title = Read(told, "Title") ?? Read(told, "Name") ?? title;
            }
            if (string.IsNullOrEmpty(words)) words = plan?.Words ?? Faded;
            return (title, words);
        }

        private static object Ask(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (Assembly assembly in new[] { typeof(AdventureState).Assembly, typeof(LetterWords).Assembly })
                foreach (Type type in assembly.GetTypes())
                {
                    if (type.Name != "Letters") continue;
                    MethodInfo of = type.GetMethod("Of", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                        new[] { typeof(string) }, null);
                    if (of != null) return of.Invoke(null, new object[] { id });
                }
            return null;
        }

        private static string Read(object from, string name)
        {
            Type type = from.GetType();
            return (type.GetProperty(name)?.GetValue(from) ?? type.GetField(name)?.GetValue(from)) as string;
        }
    }
}
