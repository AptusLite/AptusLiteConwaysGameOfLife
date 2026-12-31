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
    /// <summary>
    /// Creates the sound of a spark: a sharp crackle, then a low roll of thunder.
    /// </summary>
    public static class Thunder
    {
        private const double Seconds = 4.5;
        private const double Loudest = 0.6; //1 is the loudest possible.

        /// <returns>Samples for the left and right speakers in turn</returns>
        public static short[] CreateSamples()
        {
            Random random = new Random();
            int length = (int)(Seconds * SoundEffect.SampleRate);
            double[] left = new double[length];
            double[] right = new double[length];
            AddCrackle(random, left, right);
            AddRumble(random, left);
            AddRumble(random, right);
            return Mix(left, right);
        }

        private static void AddCrackle(Random random, double[] left, double[] right)
        {
            const int Snaps = 38;
            for (int i = 0; i < Snaps; i++)
            {
                double time = 0.4 * Math.Pow(random.NextDouble(), 2); //Most come at the start.
                double volume = (0.25 + 0.75 * random.NextDouble()) * (1 - time * 2);
                double position = random.NextDouble();                //0 is left, 1 is right.
                int start = (int)(time * SoundEffect.SampleRate);
                int count = (int)((0.002 + 0.012 * random.NextDouble()) * SoundEffect.SampleRate);
                double last = 0;
                for (int j = 0; j < count; j++)
                {
                    double noise = random.NextDouble() * 2 - 1;
                    double value = (noise - last * 0.6) * volume * 0.5 * Math.Exp(-5.0 * j / count);
                    last = noise;
                    left[start + j] += value * (1 - position);
                    right[start + j] += value * position;
                }
            }
        }

        private static void AddRumble(Random random, double[] samples)
        {
            double phase = random.NextDouble() * 2 * Math.PI;
            double first = 0;
            double second = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double time = (double)i / SoundEffect.SampleRate;
                double smoothing = 0.018 + 0.044 * Math.Exp(-3 * time); //Gets deeper as it rolls away.
                first += (random.NextDouble() * 2 - 1 - first) * smoothing;
                second += (first - second) * smoothing;
                double swell = Math.Min(1, time / 0.08) * Math.Exp(-0.45 * time) * (1 - time / Seconds);
                double roll = 1 + 0.45 * Math.Sin(2 * Math.PI * 2.3 * time + phase);
                samples[i] += second * 9 * swell * roll;
            }
        }

        private static short[] Mix(double[] left, double[] right)
        {
            double peak = 0;
            for (int i = 0; i < left.Length; i++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
            }

            double scale = Loudest * short.MaxValue / peak;
            short[] samples = new short[left.Length * SoundEffect.Channels];
            for (int i = 0; i < left.Length; i++)
            {
                samples[i * 2] = (short)(left[i] * scale);
                samples[i * 2 + 1] = (short)(right[i] * scale);
            }
            return samples;
        }
    }
}
