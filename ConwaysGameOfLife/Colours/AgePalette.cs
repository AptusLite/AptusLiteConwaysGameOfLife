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
using System.Linq;
using System.Windows.Media;

namespace ConwaysGameOfLife.Colours
{
    public enum ColourMode { Normal, Techno, Fire, Ice, Pond, Darkfield, Stained, Vent, DeepVent };

    /// <summary>
    /// Colours a cell by its age: bright when born, darkening as it lives, then an ember that fades away once it dies.
    /// </summary>
    public class AgePalette
    {
        private const int LiveSteps = 11;  //Generations taken to reach the darkest live colour.
        private const int EmberSteps = 6;  //Generations an ember glows for.

        /// <summary>
        /// Cells stop changing colour once they have been alive, or dead, for this many generations.
        /// </summary>
        public static readonly int LastChange = Math.Max(LiveSteps, EmberSteps);

        public static readonly AgePalette Fire = new AgePalette(Color.FromRgb(95, 12, 5),
            Color.FromRgb(255, 240, 90), Color.FromRgb(255, 170, 20), Color.FromRgb(240, 90, 10), Color.FromRgb(195, 40, 10), Color.FromRgb(150, 20, 8));

        public static readonly AgePalette Ice = new AgePalette(Color.FromRgb(12, 28, 90),
            Color.FromRgb(255, 255, 255), Color.FromRgb(170, 225, 255), Color.FromRgb(80, 165, 245), Color.FromRgb(40, 100, 220), Color.FromRgb(28, 60, 165));

        private readonly string[] mLiveColours;
        private readonly string[] mEmberColours;

        /// <param name="ember">Colour of a cell that has just died. Keep it darker than the last live colour.</param>
        /// <param name="live">Colours of a living cell, from newborn to oldest</param>
        private AgePalette(Color ember, params Color[] live)
        {
            mLiveColours = Enumerable.Range(0, LiveSteps)
                .Select(i => Blend(live, (double)i / (LiveSteps - 1)))
                .ToArray();
            mEmberColours = Enumerable.Range(0, EmberSteps)
                .Select(i => Blend(new[] { ember, Colors.Black }, (double)i / EmberSteps))
                .ToArray();
        }

        /// <param name="generations">Generations since the cell was born, or since it died</param>
        /// <param name="deadColour">Colour to use once there is no ember left</param>
        public string GetColour(bool alive, int generations, string deadColour)
        {
            if (alive)
            {
                return mLiveColours[Math.Min(generations, LiveSteps - 1)];
            }
            return generations < EmberSteps ? mEmberColours[generations] : deadColour;
        }

        /// <summary>
        /// Find the colour part way (0 to 1) along a list of colours.
        /// </summary>
        private static string Blend(Color[] colours, double position)
        {
            double scaled = position * (colours.Length - 1);
            int index = Math.Min((int)scaled, colours.Length - 2);
            float amount = (float)(scaled - index);
            byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * amount);
            Color a = colours[index];
            Color b = colours[index + 1];
            return Color.FromRgb(Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B)).ToString();
        }
    }
}
