using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>
    /// The friendship with the fox, over days: kept in the numbers of the state, "fox" from 0 to 1. Food, quiet
    /// company and a walk together bring it on, each only so much a day; running at it costs a little trust,
    /// but what was once reached stays.
    /// </summary>
    internal sealed class Friendship
    {
        public const string Key = "fox";
        public const double Seen = .08, Follows = .5, Guest = .8, Friend = .995;
        private static readonly string[] gifts = { "feather", "berry_blue", "flower_blue", "mush_chanterelle", "resin", "crystal" };

        private readonly IDictionary<string, double> numbers;

        public Friendship(IDictionary<string, double> numbers) => this.numbers = numbers;

        private double this[string name]
        {
            get => numbers.TryGetValue(name, out double n) ? n : 0;
            set => numbers[name] = value;
        }

        public double Trust
        {
            get => Math.Max(0, Math.Min(1, this[Key]));
            private set => this[Key] = Math.Max(0, Math.Min(1, value));
        }

        public bool Known => Trust >= Seen;
        public bool WillFollow => Trust >= Follows;
        public bool AtHome => Trust >= Guest;
        public bool Close => Trust >= Friend;

        /// <summary>How near it lets one come, and comes itself, in metres.</summary>
        public float Keeps(bool low)
        {
            double t = Math.Min(1, Trust / Guest);
            return (float)Math.Max(1.5, (25 - 22.5 * t) * (low ? .55 : 1));
        }

        /// <summary>A new day: everything counts again.</summary>
        public void Day(int day)
        {
            if ((int)this["fox.day"] == day) return;
            this["fox.day"] = day;
            foreach (string once in new[] { "fox.meals", "fox.quiet", "fox.scared", "fox.led", "fox.stroked" }) numbers.Remove(once);
        }

        private bool Once(string name)
        {
            if (this[name] > 0) return false;
            this[name] = 1;
            return true;
        }

        /// <summary>The first pair of eyes.</summary>
        public void Saw()
        {
            if (!Known) Trust = Seen;
        }

        /// <summary>It ate what one gave. The first meal of a day counts most, from the third on none does.</summary>
        public void Fed()
        {
            double meals = this["fox.meals"];
            this["fox.meals"] = meals + 1;
            Trust += meals < 1 ? .1 : meals < 2 ? .04 : 0;
        }

        /// <summary>One sat quietly near it for a while.</summary>
        public void Quiet()
        {
            if (Once("fox.quiet")) Trust += .03;
        }

        public bool LedToday => this["fox.led"] > 0;

        public void Led()
        {
            if (Once("fox.led")) Trust += .06;
        }

        public void Stroked()
        {
            if (Once("fox.stroked")) Trust += .03;
        }

        /// <summary>Run at. At most once a day, and never back over a step already reached.</summary>
        public void Scared()
        {
            if (!Known || !Once("fox.scared")) return;
            double floor = Close ? Friend : AtHome ? Guest : WillFollow ? Follows : Seen;
            Trust = Math.Max(floor, Trust - .02);
        }

        /// <summary>Some mornings something lies on the deck; null on the others. Asked twice a day it gives once.</summary>
        public string Gift(int day)
        {
            if (!Close || (int)this["fox.gift"] == day || day % 3 != 1) return null;
            this["fox.gift"] = day;
            return gifts[day / 3 % gifts.Length];
        }
    }
}
