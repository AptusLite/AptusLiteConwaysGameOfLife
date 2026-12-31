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
using System.Numerics;
using System.Threading.Tasks;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Dark smoke billowing up from the mouth of a chimney. It is worked out in advance as a short film that repeats without a join,
    /// so that showing it takes hardly any work.
    /// </summary>
    public static class VentSmoke
    {
        public const int Width = 136;               //In WPF's units, and in pixels, as smoke is soft enough not to need more.
        public const int Height = 170;
        public const int FramesPerSecond = 24;
        public const int FrameCount = 5 * FramesPerSecond;
        private const int Repeat = 8;               //Billows that rise past during the film. A whole number, so that the end meets the start.

        /// <returns>Pixels in Pbgra32 format for each frame. The mouth is in the middle of the bottom edge</returns>
        public static int[][] CreateFilm()
        {
            int[][] film = new int[FrameCount][];
            ParallelOptions options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }; //Leave room for the game.
            Parallel.For(0, FrameCount, options, i => film[i] = CreateFrame(i / (float)FrameCount));
            return film;
        }

        /// <param name="time">0 is the start of the film, 1 is the end</param>
        private static int[] CreateFrame(float time)
        {
            int[] pixels = new int[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                float up = (Height - y) / VentScenery.UnitSize;
                float widest = 0.07f + 0.20f * up;
                float sway = 0.35f * (Noise.GetCloudy(4, up * 1.1f, 0, 3) - 0.45f) * up + 0.05f * up * MathF.Sin(2 * MathF.PI * time + up * 1.6f);
                for (int x = 0; x < Width; x++)
                {
                    float across = (x + 0.5f - Width / 2f) / VentScenery.UnitSize - sway;
                    float edge = 1 - Math.Clamp(Math.Abs(across) / (widest * 1.45f), 0, 1);
                    if (edge > 0)
                    {
                        pixels[y * Width + x] = GetPixel(across / widest * 0.9f, up, edge, time);
                    }
                }
            }
            return pixels;
        }

        private static int GetPixel(float across, float up, float edge, float time)
        {
            float rising = 4.5f * MathF.Log(1 + up * 2.9f) - Repeat * time; //Billows grow as they rise.
            float swirlX = Noise.GetRepeatingCloudy(across * 1.25f + 1, rising * 1.25f, 5, 3, Repeat * 5 / 4) * 2.4f;
            float swirlY = Noise.GetRepeatingCloudy(across * 1.25f + 7, rising * 1.25f, 9, 3, Repeat * 5 / 4) * 2.4f;
            float smoke = Noise.GetRepeatingCloudy(across * 1.5f + swirlX, rising * 1.5f + swirlY, 3, 5, Repeat * 3 / 2);
            float towardsLight = Noise.GetRepeatingCloudy(across * 1.5f + swirlX - 0.35f, rising * 1.5f + swirlY + 0.45f, 3, 4, Repeat * 3 / 2);

            float opacity = Noise.Step(0.26f, 0.50f, smoke * (0.5f + 0.9f * edge) + 0.06f) * Noise.Step(0, 0.35f, edge)
                * MathF.Exp(-up * 0.42f) * Noise.Step(0, 0.10f, up) * Noise.Step(Height / VentScenery.UnitSize, 1.6f, up) * 0.93f;
            float lit = Math.Clamp(0.5f + 2.6f * (smoke - towardsLight), 0, 1); //Brighter where there is less smoke in the way of the light.
            Vector3 light = Vector3.Lerp(new Vector3(0.006f, 0.006f, 0.008f), new Vector3(0.085f, 0.082f, 0.088f), lit * lit);
            light += new Vector3(0.22f, 0.079f, 0.018f) * MathF.Exp(-up * 9); //The heat of the mouth.
            return Camera.ToPixel(light, 0, opacity);
        }
    }
}
