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

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Turns amounts of light (0 is none, 1 is bright) into pixels, as a camera would.
    /// </summary>
    public static class Camera
    {
        private const float Exposure = 1.18f;   //Raise for a brighter picture.
        private const int Steps = 1024;         //For each unit of light
        private const int BrightestLight = 4;
        private static readonly byte[] sShown = CreateTable();

        /// <summary>
        /// How bright each amount of light looks in a photo. Very bright light fades to white instead of being cut off.
        /// </summary>
        private static byte[] CreateTable()
        {
            byte[] shown = new byte[BrightestLight * Steps];
            for (int i = 0; i < shown.Length; i++)
            {
                double light = Exposure * i / Steps;
                double curve = light * (2.51 * light + 0.03) / (light * (2.43 * light + 0.59) + 0.14); //Widely used for films and games.
                shown[i] = (byte)(255 * Math.Pow(Math.Clamp(curve, 0, 1), 1 / 1.9));
            }
            return shown;
        }

        /// <summary>
        /// A slight speckle all over, as in a photo taken in the dark.
        /// </summary>
        public static float GetGrain(int x, int y)
        {
            return (Noise.GetRandom(x, y, 77) - 0.5f) * 4;
        }

        /// <returns>A pixel in Pbgra32 format</returns>
        public static int ToPixel(Vector3 light, float grain, float opacity = 1)
        {
            int red = ToByte(light.X, grain, opacity);
            int green = ToByte(light.Y, grain, opacity);
            int blue = ToByte(light.Z, grain, opacity);
            return ((int)(255 * opacity) << 24) | (red << 16) | (green << 8) | blue;
        }

        private static int ToByte(float light, float grain, float opacity)
        {
            int entry = Math.Clamp((int)(light * Steps), 0, BrightestLight * Steps - 1);
            return (int)(Math.Clamp(sShown[entry] + grain, 0, 255) * opacity);
        }
    }
}
