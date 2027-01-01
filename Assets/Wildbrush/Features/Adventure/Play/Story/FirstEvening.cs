using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What the first evening's hints look at.</summary>
    public struct EveningFacts
    {
        public int Day;
        public float Hour, Walked, Minutes;
        public bool NearCabin, NoteRead, LanternHeld, FireLit, Rod, Fish, Meal, PlanKnown, Kitchen;
        public int Sticks, Berries;

        public bool Dark => Hour >= 19.5f || Hour < 5.5f;
        public bool Night => Hour >= 20.5f || Hour < 5.5f;
    }

    /// <summary>
    /// Which small line is due in the first half hour. Each is said once at most; a step that is done is never
    /// said, and none waits for another: what is skipped or done early just falls away.
    /// </summary>
    public static class FirstEvening
    {
        private sealed class Step
        {
            /// <summary><see cref="Finger"/>: the same under fingers, where the words name keys.</summary>
            public string Id, Words, Finger;
            public Func<EveningFacts, bool> When, Done;
        }

        private static readonly List<Step> steps = new List<Step>();

        static FirstEvening()
        {
            Add("walk", "W A S D to walk. There is no hurry here.", f => f.Day == 1, f => f.Walked > 8f || f.NoteRead,
                "Your left thumb walks. There is no hurry here.");
            Add("lantern", "It is getting dark. The number keys take a tool in hand, the lantern too.", f => f.Dark, f => f.LanternHeld,
                "It is getting dark. Tap to see the buttons: Tools puts the lantern in your hand.");
            Add("cabin", "A window glows over there. It looks like somebody left a light for you.",
                f => f.Day == 1 && (f.Walked > 8f || f.Minutes > 1f), f => f.NearCabin || f.NoteRead);
            Add("e", "E opens, takes and reads, when something is close.", f => f.NearCabin, f => f.NoteRead || f.Sticks > 0 || f.Berries > 0,
                "When something is close, a round button opens, takes or reads it.");
            Add("note", "There is a note on the table inside.", f => f.NearCabin, f => f.NoteRead);
            Add("sticks", "A few dry sticks would wake the fire.", f => f.NoteRead || f.Minutes > 4f, f => f.FireLit || f.Sticks >= 3);
            Add("fire", "That is enough wood for a fire.", f => f.Sticks >= 3, f => f.FireLit);
            Add("berries", "The bushes nearby are heavy with berries.", f => f.FireLit || f.Minutes > 7f, f => f.Berries > 0);
            Add("rod", "A fishing rod is leaning at the deck.", f => f.Berries > 0 || f.Minutes > 9f, f => f.Rod);
            Add("fish", "The water makes small rings. Something is hungry.", f => f.Rod, f => f.Fish);
            Add("cook", "Fresh fish and a warm fire go well together.", f => f.Fish && f.FireLit, f => f.Meal);
            Add("stars", "Look up. There are more stars than you expected.", f => f.Day == 1 && f.Night, f => false);
            Add("bed", "The bed is made. Morning can wait, or come now.", f => f.Day == 1 && f.Night && (f.Meal || f.Minutes > 12f), f => f.Day > 1);
            Add("plan", "Something small catches the light, out on the deck.", f => f.Day > 1, f => f.PlanKnown || f.Kitchen);
            Add("kitchen", "Wood, stone and a little clay, and the kitchen can begin. U shows the plan.", f => f.PlanKnown, f => f.Kitchen,
                "Wood, stone and a little clay, and the kitchen can begin. Plans, under the more button, shows it.");
        }

        private static void Add(string id, string words, Func<EveningFacts, bool> when, Func<EveningFacts, bool> done, string finger = null) =>
            steps.Add(new Step { Id = id, Words = words, When = when, Done = done, Finger = finger });

        /// <summary>Over after the kitchen, or after a few days whatever was done.</summary>
        public static bool Over(in EveningFacts facts) => facts.Kitchen || facts.Day > 4;

        /// <summary>The id of the line due now, or null. <paramref name="said"/>: was it said before?</summary>
        public static string Due(in EveningFacts facts, Func<string, bool> said)
        {
            if (Over(facts)) return null;
            foreach (Step step in steps)
                if (!said(step.Id) && !step.Done(facts) && step.When(facts))
                    return step.Id;
            return null;
        }

        /// <param name="fingers">The player touches the screen: no key is named.</param>
        public static string Words(string id, bool fingers = false)
        {
            Step step = steps.Find(s => s.Id == id);
            return fingers ? step?.Finger ?? step?.Words : step?.Words;
        }
    }
}
