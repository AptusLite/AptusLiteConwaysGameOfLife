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

namespace ConwaysGameOfLife.Sound
{
    public static class Bubble
    {
        /// <summary>
        /// A bubble is a short note that slides as it fades. Larger bubbles are lower and last longer.
        /// </summary>
        /// <param name="frequency">Pitch at the start, in cycles per second</param>
        /// <param name="slide">How far the pitch slides. 1 ends twice as high, and less than 0 slides down</param>
        public static double[] Create(double frequency, double slide)
        {
            double duration = 0.05 + 22 / frequency;
            double[] samples = new double[(int)(duration * SoundEffect.SampleRate)];
            double phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double progress = (double)i / samples.Length;
                phase += 2 * Math.PI * frequency * (1 + slide * progress * progress) / SoundEffect.SampleRate;
                double fadeIn = Math.Min(1, i / (0.006 * SoundEffect.SampleRate));
                samples[i] = Math.Sin(phase) * fadeIn * Math.Exp(-4 * progress) * (1 - progress);
            }
            return samples;
        }
    }
}
