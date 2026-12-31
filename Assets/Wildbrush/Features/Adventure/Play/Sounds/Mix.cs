using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Loops of the hour and the place. The order is the order of <see cref="Mix.BedClips"/>.</summary>
    public enum Loop { Dawn, Noon, Evening, Night, Shore, Deep, Clearing }

    /// <summary>Loops of one spot. The order is the order of <see cref="Mix.SpotClips"/>.</summary>
    public enum Spot { Fire, Stove, Clock, Rain, Greenhouse, Pier, Cave }

    /// <summary>Where the walker is and when, as far as sound cares. Distances in metres.</summary>
    public struct Surroundings
    {
        public float Hour;
        /// <summary>0 dry to 1 pouring.</summary>
        public float Rain;
        /// <summary>To the nearest water.</summary>
        public float Water;
        /// <summary>0 open land to 1 deep forest.</summary>
        public float Woods;
        public bool Clearing, Winter, Indoors;
        /// <summary>0 outside a cave to 1 far in.</summary>
        public float Cave;
        /// <summary>To a burning campfire, a lit stove, the clock, the greenhouse's middle, the pier's boards.</summary>
        public float Fire, Stove, Clock, Greenhouse, Pier;

        /// <summary>Open land at this hour with nothing near.</summary>
        public static Surroundings Open(float hour) => new Surroundings
        {
            Hour = hour, Water = 100f, Fire = 100f, Stove = 100f, Clock = 100f, Greenhouse = 100f, Pier = 100f
        };
    }

    /// <summary>Decides how loud every loop is, from hour, place, depth and weather. No scene, no sound.</summary>
    public static class Mix
    {
        public const int Beds = 7, Spots = 7;
        /// <summary>Loops of each kind heard at once; with the one-shot voices never more than 16.</summary>
        public const int MostLayers = 5, Shots = 6;

        public static readonly string[] BedClips =
            { "bed_dawn", "bed_noon", "bed_evening", "bed_night", "bed_shore", "bed_deep", "bed_clearing" };
        public static readonly string[] SpotClips =
            { "at_fire", "at_stove", "at_clock", "at_rain", "at_greenhouse", "at_pier", "at_cave" };

        private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        private static float Near(float far, float reach) => Clamp(1f - far / reach);

        /// <summary>1 between from and to, fading over <paramref name="ramp"/> hours at both ends; may wrap midnight.</summary>
        public static float Window(float hour, float from, float to, float ramp = 1f)
        {
            float length = (to - from + 24f) % 24f, into = (hour - from + 24f) % 24f;
            if (into > length + (24f - length) / 2f) into -= 24f;
            return Clamp(Math.Min(into + ramp / 2f, length - into + ramp / 2f) / ramp);
        }

        /// <summary>How much of the world outside comes through: gone deep in a cave, small behind walls.</summary>
        public static float Outside(in Surroundings a)
        {
            float open = 1f - Clamp(a.Cave);
            return open * open * (a.Indoors ? .25f : 1f);
        }

        /// <summary>The low-pass for everything that comes from outside, in Hz.</summary>
        public static float Cutoff(in Surroundings a)
        {
            float walls = a.Indoors ? 750f : 22000f;
            float rock = 22000f * (float)Math.Pow(150.0 / 22000.0, Clamp(a.Cave));
            return Math.Min(walls, rock);
        }

        public static void BedLevels(in Surroundings a, float[] into)
        {
            float outside = Outside(a), day = Window(a.Hour, 6f, 20f);
            float open = a.Clearing ? 1f : 1f - Clamp(a.Woods);
            float insects = a.Winter ? 0f : 1f;
            into[(int)Loop.Dawn] = .5f * Window(a.Hour, 5f, 8.5f) * (a.Winter ? .3f : 1f);
            into[(int)Loop.Noon] = .35f * Window(a.Hour, 10.5f, 16f, 1.5f) * insects;
            into[(int)Loop.Evening] = .4f * Window(a.Hour, 17f, 20.5f) * (a.Winter ? .3f : 1f);
            // Crickets and frogs belong to the lake; away from it they are only a murmur.
            into[(int)Loop.Night] = Window(a.Hour, 20.5f, 5f) * (.16f + .34f * Near(a.Water - 8f, 40f)) * insects;
            into[(int)Loop.Shore] = .55f * Near(a.Water - 2f, 28f);
            into[(int)Loop.Deep] = .45f * Clamp(a.Woods * 1.4f - .3f) * (a.Clearing ? .25f : 1f) * (.6f + .4f * day);
            into[(int)Loop.Clearing] = .35f * Clamp(open * 1.5f - .5f) * day * (a.Winter ? .5f : 1f);
            for (int i = 0; i < Beds; i++) into[i] *= outside;
            Keep(into, MostLayers);
        }

        public static void SpotLevels(in Surroundings a, float[] into)
        {
            float above = 1f - Clamp(a.Cave);
            float fire = Near(a.Fire, 16f), stove = Near(a.Stove, 9f);
            into[(int)Spot.Fire] = .8f * fire * fire * (a.Indoors ? .25f : 1f) * above;
            into[(int)Spot.Stove] = .6f * stove * stove * (a.Indoors ? 1f : .15f) * above;
            into[(int)Spot.Clock] = a.Indoors ? .3f * Clamp((5f - a.Clock) / 2f) : 0f;
            // On the roof it is loud, under the sky it is around one.
            into[(int)Spot.Rain] = Clamp(a.Rain) * (a.Indoors ? .7f : .35f) * above;
            into[(int)Spot.Greenhouse] = .45f * Clamp((3.5f - a.Greenhouse) / 1.5f);
            into[(int)Spot.Pier] = .55f * Clamp((5f - a.Pier) / 4f) * above;
            into[(int)Spot.Cave] = .75f * Clamp(a.Cave * 1.5f);
            Keep(into, MostLayers);
        }

        /// <summary>Only the loudest so many stay.</summary>
        private static void Keep(float[] levels, int most)
        {
            while (true)
            {
                int heard = 0, weakest = -1;
                for (int i = 0; i < levels.Length; i++)
                {
                    if (levels[i] <= .005f)
                    {
                        levels[i] = 0f;
                        continue;
                    }
                    heard++;
                    if (weakest < 0 || levels[i] < levels[weakest]) weakest = i;
                }
                if (heard <= most) return;
                levels[weakest] = 0f;
            }
        }
    }
}
