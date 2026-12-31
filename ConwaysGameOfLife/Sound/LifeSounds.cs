//   AptusLite - Conway's Game of Life Implementation
//   Copyright(C) 2021 - Brendan Price 
//
//   This program is free software: you can redistribute it and/or modify
//   it under the terms of the GNU General Public License as published by
//   the Free Software Foundation, either version 3 of the License, or
//   (at your option) any later version.
//
//   This program is distributed in the hope that it will be useful,
//   but WITHOUT ANY WARRANTY; without even the implied warranty of
//   MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//   GNU General Public License for more details.
//
//   You should have received a copy of the GNU General Public License
//   along with this program. If not, see<https://www.gnu.org/licenses/>.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ConwaysGameOfLife.Sound
{
    /// <summary>
    /// The sound of each generation: small rising bubbles for births, and soft low plops for deaths.
    /// </summary>
    public static class LifeSounds
    {
        private const int Variations = 24;              //Different bubbles to choose from, so they do not sound repetitive.
        private const double Amount = 0.8;              //Raise for more sounds, or lower for fewer.
        private const double BusiestSpeed = 5;          //Generations per second. Above this, each has fewer sounds, to avoid a roar.
        private const double LongestSpread = 0.4;       //Seconds that the sounds of one generation are spread over.
        private const double BirthVolume = 0.15;
        private const double DeathVolume = 0.2;

        private static readonly Random s_random = new Random();
        private static readonly double[][] s_births = CreateBubbles(432, 1170, 0.9);
        private static readonly double[][] s_deaths = CreateBubbles(135, 270, -0.4);

        /// <param name="births">Where each cell was born, from 0 on the left to 1 on the right</param>
        /// <param name="deaths">Where each cell died</param>
        /// <param name="speed">Generations per second</param>
        public static void Play(IReadOnlyList<double> births, IReadOnlyList<double> deaths, int speed)
        {
            Play(s_births, births, BirthVolume, speed);
            Play(s_deaths, deaths, DeathVolume, speed);
        }

        private static void Play(double[][] bubbles, IReadOnlyList<double> places, double volume, int speed)
        {
            int count = GetSoundCount(places.Count, speed);
            for (int i = 0; i < count; i++)
            {
                double[] bubble = bubbles[s_random.Next(bubbles.Length)];
                double position = 0.1 + 0.8 * places[s_random.Next(places.Count)];
                double delay = s_random.NextDouble() * Math.Min(LongestSpread, 1.0 / speed);
                SoundEffect.Play(bubble, volume * (0.5 + 0.5 * s_random.NextDouble()), position, delay);
            }
        }

        /// <summary>
        /// More cells make more sounds, but not one each: 100 cells make about 8.
        /// </summary>
        private static int GetSoundCount(int cells, int speed)
        {
            double wanted = Amount * Math.Sqrt(cells) * Math.Min(1, BusiestSpeed / speed);
            return (int)(wanted + s_random.NextDouble()); //Round up or down at random, so that small amounts are still heard sometimes.
        }

        private static double[][] CreateBubbles(double lowest, double highest, double slide)
        {
            return Enumerable.Range(0, Variations)
                .Select(i => Bubble.Create(lowest * Math.Pow(highest / lowest, i / (Variations - 1.0)), slide * (0.6 + 0.4 * s_random.NextDouble())))
                .ToArray();
        }
    }
}
