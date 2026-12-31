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

namespace ConwaysGameOfLife.Core
{
    /// <summary>
    /// What one generation left behind: the whole board, squashed flat. Never changes once made.
    /// </summary>
    /// <param name="Columns">How much life there was in each column of the board, from 0 for none to nearly 1</param>
    /// <param name="IsSpark">Did lightning strike in this generation?</param>
    public record Layer(int Generation, float[] Columns, bool IsSpark);

    /// <summary>
    /// The history of the dish, as layers of sediment with the oldest first.
    /// Written by the game loop and read by the window, so everything is locked.
    /// </summary>
    public class CoreSample
    {
        public const int MostLayers = 312;      //As many as fit in the tube. After that, the oldest are lost.

        private readonly List<Layer> mLayers = new List<Layer>(); //Also the lock.
        private bool mIsSparkWaiting = false;   //Struck, but not in a layer yet.

        /// <summary>
        /// Throw away the core, ready for a new dish.
        /// </summary>
        public void Clear()
        {
            lock (mLayers)
            {
                mLayers.Clear();
                mIsSparkWaiting = false;
            }
        }

        public void AddSpark()
        {
            lock (mLayers)
            {
                mIsSparkWaiting = true;
            }
        }

        /// <summary>
        /// Let a generation settle. If it is the latest one again, such as after some drawing, its layer is replaced.
        /// </summary>
        /// <param name="cells">Which cells are alive, row by row</param>
        /// <param name="size">Cells along each side of the board</param>
        public void Observe(bool[] cells, int size, int generation)
        {
            float[] columns = GetColumns(cells, size);
            lock (mLayers)
            {
                Layer last = mLayers.LastOrDefault();
                if (last != null && generation < last.Generation)
                {
                    mLayers.Clear(); //The game has gone back to the start.
                    last = null;
                }

                bool isSame = last != null && generation == last.Generation;
                if (isSame && !mIsSparkWaiting && columns.SequenceEqual(last.Columns))
                {
                    return;
                }
                if (isSame)
                {
                    mLayers.RemoveAt(mLayers.Count - 1);
                }
                if (generation > 0 || columns.Any(c => c > 0)) //An empty dish has no history.
                {
                    mLayers.Add(new Layer(generation, columns, mIsSparkWaiting || (isSame && last.IsSpark)));
                }
                if (mLayers.Count > MostLayers)
                {
                    mLayers.RemoveAt(0);
                }
                mIsSparkWaiting = false;
            }
        }

        public IReadOnlyList<Layer> GetLayers()
        {
            lock (mLayers)
            {
                return mLayers.ToArray();
            }
        }

        private static float[] GetColumns(bool[] cells, int size)
        {
            int[] counts = new int[size];
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i])
                {
                    counts[i % size]++;
                }
            }
            return counts.Select(c => 1 - MathF.Exp(-0.3f * c)).ToArray();
        }
    }
}
