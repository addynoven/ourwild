using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>What can be made here, and of what. No Unity.</summary>
    internal static class Workshop
    {
        /// <summary>It only teaches, and that is known already.</summary>
        public static bool Spent(AdventureState state, Recipe recipe) => recipe.Gives == null && recipe.Learns != null && state.Known.Contains(recipe.Learns);

        /// <summary>The store counts only at home.</summary>
        public static int Have(AdventureState state, Player player, string item, bool home) =>
            home ? state.Have(player, item) : player.Bag.Count(item);

        public static bool Can(AdventureState state, Player player, Recipe recipe, bool home) =>
            !Spent(state, recipe) && Short(state, player, recipe, home) == 0;

        /// <summary>How many kinds of things are still missing.</summary>
        public static int Short(AdventureState state, Player player, Recipe recipe, bool home)
        {
            int missing = 0;
            foreach (Need need in recipe.Needs)
                if (Have(state, player, need.Item, home) < need.Count)
                    missing++;
            return missing;
        }

        /// <summary>What is known and works here: first what can be made now, then what lacks least; what belongs
        /// to this place comes before what goes anywhere.</summary>
        public static List<Recipe> List(AdventureState state, Player player, Station here, bool home)
        {
            var sorted = new List<(int missing, int away, int at, Recipe recipe)>();
            for (int i = 0; i < Book.Recipes.Count; i++)
            {
                Recipe recipe = Book.Recipes[i];
                if (Book.Works(recipe, here) && state.Learned(recipe.Behind) && !Spent(state, recipe))
                    sorted.Add((Short(state, player, recipe, home), recipe.At == here ? 0 : recipe.At == Station.Hands ? 2 : 1, i, recipe));
            }
            sorted.Sort((a, b) => (a.missing, a.away, a.at).CompareTo((b.missing, b.away, b.at)));
            return sorted.ConvertAll(one => one.recipe);
        }

        /// <summary>All of it or nothing. Away from home the store is not touched.</summary>
        public static bool Pay(AdventureState state, Player player, Recipe recipe, bool home)
        {
            if (home) return state.Pay(player, recipe.Needs, false);
            if (!Can(state, player, recipe, false)) return false;
            foreach (Need need in recipe.Needs) player.Bag.Take(need.Item, need.Count);
            return true;
        }
    }

    /// <summary>
    /// The one thing now being made. The Craft part is asked first; when nothing was paid within a second,
    /// nobody heard, and it is made here: exactly one of the two ever pays. No Unity.
    /// </summary>
    internal sealed class Making
    {
        public const float Patience = 1f, GiveUp = 20f;

        public enum Hand { Nobody, Asked, Ours, Theirs }

        private readonly AdventureState state;
        private readonly Player player;
        private readonly List<int> before = new List<int>();
        private float waited, whole;

        public Making(AdventureState state, Player player)
        {
            this.state = state;
            this.player = player;
        }

        public Hand By { get; private set; }
        public Recipe Recipe { get; private set; }
        public bool Home { get; private set; }
        /// <summary>Seconds still to go.</summary>
        public float Left { get; private set; }
        /// <summary>Ready pieces that found no place yet.</summary>
        public int Waiting { get; private set; }
        public bool Busy => By != Hand.Nobody;
        public bool Ready => By == Hand.Ours && Left < 0f;
        public float Share => Recipe == null || By == Hand.Asked ? 0f : whole <= 0f ? 1f : Math.Max(0f, Math.Min(1f, 1f - Left / whole));

        /// <param name="ask">Another part may hear of it now. False: it is made here at once.</param>
        /// <param name="faster">The share a good meal takes off the time.</param>
        public bool Begin(Recipe recipe, bool home, bool ask, float faster = 0f)
        {
            if (Busy || recipe == null || !Workshop.Can(state, player, recipe, home)) return false;
            Recipe = recipe;
            Home = home;
            Left = whole = recipe.Seconds * (1f - Math.Max(0f, Math.Min(.9f, faster)));
            waited = 0f;
            By = Hand.Asked;
            before.Clear();
            foreach (Need need in recipe.Needs) before.Add(state.Have(player, need.Item));
            return ask || Take();
        }

        private bool Take()
        {
            if (!Workshop.Pay(state, player, Recipe, Home))
            {
                Stop();
                return false;
            }
            By = Hand.Ours;
            Waiting = Recipe.Gives == null ? 0 : Recipe.Count;
            return true;
        }

        private bool TheyPaid()
        {
            if (before.Count == 0) return false;
            for (int i = 0; i < before.Count; i++)
                if (state.Have(player, Recipe.Needs[i].Item) >= before[i])
                    return false;
            return true;
        }

        /// <summary>True once, when what we make here is ready.</summary>
        public bool Tick(float step)
        {
            switch (By)
            {
                case Hand.Asked:
                    if (TheyPaid()) By = Hand.Theirs;
                    else if ((waited += step) >= Patience) Take();
                    return false;
                case Hand.Theirs:
                    Left -= step;
                    // They forgot to say that it is done.
                    if (Left < -GiveUp) Stop();
                    return false;
                case Hand.Ours when Left >= 0f:
                    Left -= step;
                    if (Left > 0f) return false;
                    // Below nothing, so that this is said once.
                    Left = -1f;
                    return true;
                default: return false;
            }
        }

        /// <summary>Whoever was asked said no: nothing is paid, and it is not made here either. False when nobody was asked.</summary>
        public bool Refused()
        {
            if (By != Hand.Asked) return false;
            Stop();
            return true;
        }

        /// <summary>Somebody else told that this is done.</summary>
        public void Done(string recipe)
        {
            if (By == Hand.Theirs && Recipe.Id == recipe) Stop();
        }

        /// <summary>So many of the ready pieces found a place; with the last one it is over.</summary>
        public void Placed(int count)
        {
            Waiting -= count;
            if (Ready && Waiting <= 0) Stop();
        }

        private void Stop()
        {
            By = Hand.Nobody;
            Recipe = null;
            Waiting = 0;
        }

        /// <summary>Back out of a save: what was paid for is not lost.</summary>
        public void Resume(string recipe, float left, int waiting)
        {
            Recipe known = Book.Recipe(recipe);
            if (known == null) return;
            Recipe = known;
            By = Hand.Ours;
            whole = known.Seconds;
            Left = Math.Min(left, whole);
            Waiting = Math.Max(0, Math.Min(waiting, known.Count));
        }
    }
}
