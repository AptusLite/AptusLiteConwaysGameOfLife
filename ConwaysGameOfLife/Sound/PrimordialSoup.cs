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
using System.IO;
using System.Text;

namespace ConwaysGameOfLife.Sound
{
    /// <summary>
    /// Creates the sound of a warm, bubbling primordial soup.
    /// Everything that runs past the end carries on from the start, so it can be looped without a join.
    /// </summary>
    public static class PrimordialSoup
    {
        private const int SampleRate = 44100;
        private const int Seconds = 32;
        private const int Length = SampleRate * Seconds;
        private const int Channels = 2;
        private const int BytesPerSample = 2;
        private const int SmallBubbles = 90;
        private const int LargeBubbles = 16;
        private const int Streams = 7;          //Runs of bubbles, each a little higher than the last.
        private const double Loudest = 0.75;    //1 is the loudest possible.

        public static MemoryStream CreateWave()
        {
            Random random = new Random(1953); //Same soup every time. 1953 was the Miller-Urey experiment.
            double[] left = new double[Length];
            double[] right = new double[Length];

            AddMurmur(random, left);
            AddMurmur(random, right);
            AddHum(left, 0);
            AddHum(right, 0.25);
            for (int i = 0; i < SmallBubbles; i++)
            {
                AddBubble(random, left, right, random.Next(Length), 260 + 700 * Math.Pow(random.NextDouble(), 2), 0.05 + 0.13 * random.NextDouble());
            }
            for (int i = 0; i < LargeBubbles; i++)
            {
                AddBubble(random, left, right, random.Next(Length), 85 + 90 * random.NextDouble(), 0.25 + 0.15 * random.NextDouble());
            }
            for (int i = 0; i < Streams; i++)
            {
                AddStream(random, left, right);
            }
            AddEcho(left, 0.143);
            AddEcho(right, 0.187);
            return WriteWave(left, right);
        }

        /// <summary>
        /// Deep, slowly swelling noise, like liquid turning over.
        /// </summary>
        private static void AddMurmur(Random random, double[] samples)
        {
            double[] noise = new double[Length];
            for (int i = 0; i < Length; i++)
            {
                noise[i] = random.NextDouble() * 2 - 1;
            }

            const double Smoothing = 0.022; //Lower is deeper.
            double first = 0;
            double second = 0;
            for (int i = 0; i < Length * 2; i++) //Twice round, so that the end leads into the start.
            {
                first += (noise[i % Length] - first) * Smoothing;
                second += (first - second) * Smoothing;
                if (i >= Length)
                {
                    int sample = i - Length;
                    samples[sample] += second * 1.1 * (1 + 0.35 * Wave(sample, 3) + 0.25 * Wave(sample, 7));
                }
            }
        }

        private static void AddHum(double[] samples, double turn)
        {
            for (int i = 0; i < Length; i++)
            {
                samples[i] += 0.045 * Wave(i, 55 * Seconds) * (1 + 0.5 * Wave(i, 2, turn))
                    + 0.025 * Wave(i, 82 * Seconds + 1) * (1 + 0.7 * Wave(i, 5, turn))
                    + 0.012 * Wave(i, 110 * Seconds + 3) * (1 + 0.9 * Wave(i, 3, turn));
            }
        }

        /// <summary>
        /// Several bubbles rising one after another.
        /// </summary>
        private static void AddStream(Random random, double[] left, double[] right)
        {
            int start = random.Next(Length);
            double frequency = 240 + 160 * random.NextDouble();
            int bubbles = random.Next(5, 10);
            for (int i = 0; i < bubbles; i++)
            {
                AddBubble(random, left, right, start, frequency, 0.08 + 0.07 * random.NextDouble());
                start += (int)(SampleRate * (0.07 + 0.09 * random.NextDouble()));
                frequency *= 1.04 + 0.08 * random.NextDouble();
            }
        }

        /// <summary>
        /// A bubble is a short note that slides upwards as it fades. Larger bubbles are lower and last longer.
        /// </summary>
        private static void AddBubble(Random random, double[] left, double[] right, int start, double frequency, double volume)
        {
            double duration = 0.05 + 22 / frequency;
            double slide = 0.5 + 0.9 * random.NextDouble();
            double position = 0.15 + 0.7 * random.NextDouble(); //0 is left, 1 is right.
            double leftVolume = volume * Math.Sqrt(1 - position);
            double rightVolume = volume * Math.Sqrt(position);

            int count = (int)(duration * SampleRate);
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                double progress = (double)i / count;
                phase += 2 * Math.PI * frequency * (1 + slide * progress * progress) / SampleRate;
                double fadeIn = Math.Min(1, i / (0.006 * SampleRate));
                double value = Math.Sin(phase) * fadeIn * Math.Exp(-4 * progress) * (1 - progress);
                int sample = (start + i) % Length;
                left[sample] += value * leftVolume;
                right[sample] += value * rightVolume;
            }
        }

        private static void AddEcho(double[] samples, double seconds)
        {
            const double Strength = 0.32;
            int delay = (int)(seconds * SampleRate);
            double[] echo = new double[Length];
            for (int i = 0; i < Length * 2; i++) //Twice round, so that echoes at the end carry on at the start.
            {
                int source = (i - delay + Length) % Length;
                echo[i % Length] = (samples[source] + echo[source]) * Strength;
            }
            for (int i = 0; i < Length; i++)
            {
                samples[i] += echo[i];
            }
        }

        /// <summary>
        /// A smooth wave from -1 to 1. A whole number of cycles always fits the loop.
        /// </summary>
        private static double Wave(int sample, int cycles, double turn = 0)
        {
            return Math.Sin(2 * Math.PI * ((double)sample * cycles / Length + turn));
        }

        private static MemoryStream WriteWave(double[] left, double[] right)
        {
            double peak = 0;
            for (int i = 0; i < Length; i++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
            }
            double scale = Loudest * short.MaxValue / peak;

            const int FrameSize = Channels * BytesPerSample;
            const int DataSize = Length * FrameSize;
            MemoryStream stream = new MemoryStream(44 + DataSize);
            BinaryWriter writer = new BinaryWriter(stream);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + DataSize);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1); //Uncompressed.
            writer.Write((short)Channels);
            writer.Write(SampleRate);
            writer.Write(SampleRate * FrameSize);
            writer.Write((short)FrameSize);
            writer.Write((short)(BytesPerSample * 8));
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(DataSize);
            for (int i = 0; i < Length; i++)
            {
                writer.Write((short)(left[i] * scale));
                writer.Write((short)(right[i] * scale));
            }
            stream.Position = 0;
            return stream;
        }
    }
}
