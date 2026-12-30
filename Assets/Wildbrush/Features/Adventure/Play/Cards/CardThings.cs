using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One thing a card can bring: its model, and how one meets it on foot.</summary>
    public sealed class CardThing
    {
        /// <summary>Saved: never change one.</summary>
        public string Key, Words, Model;
        public float Scale = 1f;
        /// <summary>Some models are drawn away from their origin: bring them back by this, up and ahead.</summary>
        public float ShiftY, ShiftZ;
        /// <summary>Stays on top of water.</summary>
        public bool Floats;
        /// <summary>Half the sides of the ground it takes, so that one walks round it. 0: walk through.</summary>
        public float Across, Along;
        /// <summary>One walks over it: a deck of this half width and length, this high.</summary>
        public float DeckAcross, DeckAlong, DeckHigh;
        /// <summary>A light of its own: how far it reaches, how high it hangs; a flame flickers.</summary>
        public float Shine, ShineAt;
        public bool Flame;
    }

    /// <summary>The short list makers choose from.</summary>
    public static class CardThings
    {
        public static readonly IReadOnlyList<CardThing> All = new[]
        {
            new CardThing { Key = "campfire", Words = "Campfire", Model = "Campfire", Across = .45f, Along = .45f, Shine = 7f, ShineAt = .6f, Flame = true },
            new CardThing { Key = "tent", Words = "Tent", Model = "Tent", Across = .9f, Along = 1.1f },
            new CardThing { Key = "hut", Words = "Hut", Model = "CabinShell", Scale = .5f, Across = 2f, Along = 1.5f },
            new CardThing { Key = "bridge", Words = "Bridge", Model = "BridgeSmall", DeckAcross = .8f, DeckAlong = 2.9f, DeckHigh = .42f },
            new CardThing { Key = "boat", Words = "Boat", Model = "Rowboat", Floats = true, Across = .7f, Along = 1.6f },
            new CardThing { Key = "pier", Words = "Pier step", Model = "Pier1", ShiftY = -.16f, ShiftZ = -10.4f, DeckAcross = 1f, DeckAlong = 3.6f, DeckHigh = .4f },
            new CardThing { Key = "arch", Words = "Ruin arch", Model = "RuinArch" },
            new CardThing { Key = "lamp", Words = "Lamp", Model = "Lantern", Scale = 2.5f, Across = .25f, Along = .25f, Shine = 14f, ShineAt = .8f },
            new CardThing { Key = "crate", Words = "Crate", Model = "Crate", Across = .4f, Along = .4f },
            new CardThing { Key = "well", Words = "Well", Model = "Well", Across = .8f, Along = .8f },
            new CardThing { Key = "signpost", Words = "Signpost", Model = "Signpost", Across = .15f, Along = .15f },
        };

        /// <summary>Null for a thing this game does not know: it is left out, the card still works.</summary>
        public static CardThing Of(string key)
        {
            foreach (CardThing thing in All)
                if (string.Equals(thing.Key, key, StringComparison.Ordinal))
                    return thing;
            return null;
        }
    }

    public enum CardExample { Bridge, Camp, Lamp }

    /// <summary>Ready cards with what they need lying round: put down with one click, then changed at will.</summary>
    public static class CardExamples
    {
        public static string Words(CardExample one) => one == CardExample.Bridge ? "A bridge" : one == CardExample.Camp ? "A growing camp" : "A lighthouse lamp";

        /// <summary>Around this spot, turned by <paramref name="yaw"/>. False when the world has no room for it.</summary>
        public static bool Put(CardBook book, CardExample one, float x, float z, float yaw)
        {
            int finds = one == CardExample.Bridge ? 5 : one == CardExample.Camp ? 8 : 3;
            if (book.Cards.Count >= CardBook.MostCards || book.Finds.Count + finds > CardBook.MostFinds) return false;
            double turn = yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(turn), cos = (float)Math.Cos(turn);
            (float x, float z) At(float right, float ahead) => (x + right * cos + ahead * sin, z + ahead * cos - right * sin);
            void Find(string item, int count, int days, float right, float ahead)
            {
                (float fx, float fz) = At(right, ahead);
                book.Drop(item, count, days, fx, fz);
            }
            CardStep Step(MakerCard card, int n, string thing, float right, float ahead, params Need[] needs)
            {
                while (card.Steps.Count <= n) card.Steps.Add(new CardStep());
                CardStep step = card.Steps[n];
                step.Thing = thing;
                (step.X, step.Z) = At(right, ahead);
                step.Yaw = yaw;
                step.Needs.Clear();
                step.Needs.AddRange(needs);
                return step;
            }
            MakerCard Post(string name, float right, float ahead)
            {
                (float px, float pz) = At(right, ahead);
                return book.Add(name, px, pz);
            }

            if (one == CardExample.Bridge)
            {
                MakerCard card = Post("The little bridge", 1.6f, -4.2f);
                Step(card, 0, "bridge", 0f, 0f, new Need("wood", 6), new Need("rope", 2));
                Find("wood", 2, 1, -3f, -5f);
                Find("wood", 2, 1, 4f, -7f);
                Find("wood", 2, 1, -5f, -9f);
                Find("rope", 1, 1, 2.5f, -9f);
                Find("rope", 1, 1, -2f, -12f);
            }
            else if (one == CardExample.Camp)
            {
                MakerCard card = Post("Camp", 1.8f, -2f);
                Step(card, 0, "campfire", 0f, 0f, new Need("stick", 4), new Need("stone", 3));
                Step(card, 1, "tent", -3f, 1.5f, new Need("wood", 4), new Need("cloth", 2));
                // The hut stands where the tent stood: the camp grew.
                Step(card, 2, "hut", -3f, 1.5f, new Need("plank", 6), new Need("nail", 4));
                Find("stick", 4, 1, 4f, -5f);
                Find("stone", 3, 1, -4f, -6f);
                Find("wood", 2, 1, 7f, 0f);
                Find("wood", 2, 1, -8f, -2f);
                Find("cloth", 2, 2, 3f, 6f);
                Find("plank", 3, 1, -7f, 5f);
                Find("plank", 3, 1, 8f, 5f);
                Find("nail", 4, 1, 0f, 8f);
            }
            else
            {
                MakerCard card = Post("The lamp", 1.4f, -1.5f);
                Step(card, 0, "lamp", 0f, 0f, new Need("glass", 3));
                Find("glass", 1, 0, -7f, -4f);
                Find("glass", 1, 0, 9f, 2f);
                Find("glass", 1, 0, -2f, 11f);
            }
            return true;
        }
    }
}
