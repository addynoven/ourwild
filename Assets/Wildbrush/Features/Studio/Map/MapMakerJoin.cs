// The join between the map page and the world maker. When addynoven/wm-maker is merged, copy this to
// Assets/Wildbrush/Features/Studio/Map/MapMakerJoin.cs. Nothing else is needed: the page then shows "New world".
using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    internal sealed class MapMakerJoin : IMapMaker
    {
        private static readonly (WorldKind kind, string words)[] cards =
        {
            (WorldKind.Valley, "Valley"), (WorldKind.Island, "Island"), (WorldKind.Lakes, "Lakes"),
            (WorldKind.Mountains, "Mountains"), (WorldKind.Coast, "Coast"), (WorldKind.DeepWoods, "Deep woods")
        };

        private readonly System.Random random = new System.Random();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Fill() => MapPage.Maker = new MapMakerJoin();

        public IReadOnlyList<(string key, string words)> Kinds { get; } =
            Array.ConvertAll(cards, c => (c.kind.ToString(), c.words));

        private string Of(WorldKind kind) => WorldCode.Of(kind, random.Next(WorldCode.Seeds)).ToString();

        public string OfKind(string key) => Of((WorldKind)Enum.Parse(typeof(WorldKind), key));

        public string Surprise() => Of(WorldKind.Surprise);

        public string FromWords(string words, out string understood)
        {
            understood = null;
            if (WorldCode.TryParse(words, out WorldCode typed)) return typed.ToString();
            var reading = WorldWords.Read(words);
            if (reading.Understood.Count == 0) return null;
            understood = "understood: " + string.Join(", ", reading.Understood);
            return reading.Code.ToString();
        }

        public IEnumerable<float> Steps(string code, Action<WorldData, float, float> done)
        {
            WorldCode.TryParse(code, out WorldCode parsed);
            var made = new Made();
            foreach (float share in WorldMaker.Steps(parsed, made)) yield return share;
            done(made.World, made.StartX, made.StartZ);
        }
    }
}
