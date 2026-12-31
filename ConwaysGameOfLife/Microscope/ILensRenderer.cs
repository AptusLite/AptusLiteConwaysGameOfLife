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
namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Draws the board as seen through the round lens. The picture is always MicroscopeRenderer.Size pixels wide and high.
    /// </summary>
    public interface ILensRenderer
    {
        /// <param name="bodySizes">Size of each cell's body, row by row. 0 is not there, 1 is full size</param>
        /// <param name="ghostSizes">Size of the ghost left by each cell</param>
        /// <param name="generations">Generations since each cell was born, or since it died</param>
        /// <returns>Pixels in Pbgra32 format, reused by the next call</returns>
        int[] Draw(float[] bodySizes, float[] ghostSizes, int[] generations);
    }
}
