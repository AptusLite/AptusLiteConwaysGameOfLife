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
    /// Random looking patterns that change smoothly from place to place, used for anything rough, cloudy or grainy.
    /// They are always the same for the same place.
    /// </summary>
    public static class Noise
    {
        /// <summary>
        /// A random looking number from 0 to 1.
        /// </summary>
        public static float GetRandom(int a, int b, int c = 0)
        {
            unchecked
            {
                uint hash = (uint)(a * 374761393 + b * 668265263 + c * 1440662683);
                hash = (hash ^ (hash >> 13)) * 1274126177;
                return ((hash ^ (hash >> 16)) & 0xffff) / 65535f;
            }
        }

        /// <summary>
        /// Smooth hills and valleys, about one unit across, from 0 to 1.
        /// </summary>
        public static float GetSmooth(float x, float y, float z)
        {
            int cellX = (int)MathF.Floor(x);
            int cellY = (int)MathF.Floor(y);
            int cellZ = (int)MathF.Floor(z);
            float acrossX = Smooth(x - cellX);
            float acrossY = Smooth(y - cellY);
            float acrossZ = Smooth(z - cellZ);
            return Mix(GetLayer(cellX, cellY, cellZ, acrossX, acrossY), GetLayer(cellX, cellY, cellZ + 1, acrossX, acrossY), acrossZ);
        }

        private static float GetLayer(int x, int y, int z, float acrossX, float acrossY)
        {
            return Mix(
                Mix(GetRandom(x, y, z), GetRandom(x + 1, y, z), acrossX),
                Mix(GetRandom(x, y + 1, z), GetRandom(x + 1, y + 1, z), acrossX),
                acrossY);
        }

        /// <summary>
        /// Smooth hills with smaller and smaller ones added on top, like clouds or rock. From 0 to nearly 1.
        /// </summary>
        /// <param name="layers">More gives finer detail</param>
        public static float GetCloudy(float x, float y, float z, int layers)
        {
            float total = 0;
            float strength = 0.5f;
            Vector3 place = new Vector3(x, y, z);
            for (int i = 0; i < layers; i++)
            {
                total += strength * GetSmooth(place.X, place.Y, place.Z);
                place = place * 2.03f + new Vector3(17.1f, 3.7f, 9.2f);
                strength /= 2;
            }
            return total;
        }

        /// <summary>
        /// The same as GetCloudy, but repeating exactly in the Y direction.
        /// </summary>
        /// <param name="repeat">Units before it repeats</param>
        public static float GetRepeatingCloudy(float x, float y, float z, int layers, int repeat)
        {
            float total = 0;
            float strength = 0.5f;
            for (int i = 0; i < layers; i++)
            {
                float start = MathF.Floor(y / repeat) * repeat;
                float within = y - start;
                float across = Smooth(within - MathF.Floor(within));
                int row = (int)MathF.Floor(within) % repeat;
                total += strength * Mix(GetSmooth(x, row, z), GetSmooth(x, (row + 1) % repeat, z), across);
                x = x * 2 + 17.1f; //Exactly double, so that each layer repeats too.
                y *= 2;
                z += 9.2f;
                repeat *= 2;
                strength /= 2;
            }
            return total;
        }

        public static float Mix(float from, float to, float amount)
        {
            return from + (to - from) * amount;
        }

        /// <summary>
        /// 0 up to the start, 1 from the end, and a gentle slope between them. The start can be higher than the end.
        /// </summary>
        public static float Step(float start, float end, float value)
        {
            return Smooth(Math.Clamp((value - start) / (end - start), 0, 1));
        }

        private static float Smooth(float value)
        {
            return value * value * (3 - 2 * value);
        }
    }
}
