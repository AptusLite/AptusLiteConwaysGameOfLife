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
    /// What one generation left behind: the whole board, squashed flat, and all that is needed to go back to it. Never changes once made.
    /// </summary>
    /// <param name="Columns">How much life there was in each column of the board, from 0 for none to nearly 1</param>
    /// <param name="IsSpark">Did lightning strike in this generation?</param>
    /// <param name="Cells">Which cells were alive, row by row</param>
    /// <param name="Ages">Generations since each cell was born, or since it died</param>
    /// <param name="Food">Helpings left for each cell</param>
    public record Layer(int Generation, float[] Columns, bool IsSpark, bool[] Cells, int[] Ages, int[] Food);

    /// <summary>
    /// The history of the dish, as layers of sediment with the oldest first.
    /// After going back, the later layers are kept until the dish turns out differently.
    /// Written by the game loop and read by the window, so everything is locked.
    /// </summary>
    public class CoreSample
    {
        public const int MostLayers = 312;      //As many as fit in the tube. After that, the oldest are lost.

        private readonly List<Layer> mLayers = new List<Layer>(); //Also the lock.
        private int mCurrent = -1;              //The layer that is in the dish now, which is the last unless the user has gone back.
        private bool mIsSparkWaiting = false;   //Struck, but not in a layer yet.

        /// <summary>
        /// Throw away the core, ready for a new dish.
        /// </summary>
        public void Clear()
        {
            lock (mLayers)
            {
                mLayers.Clear();
                mCurrent = -1;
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
        /// Let a generation settle. If it is the same one again, such as after some drawing, its layer is replaced.
        /// </summary>
        /// <param name="cells">Which cells are alive, row by row</param>
        /// <param name="ages">Generations since each cell was born, or since it died</param>
        /// <param name="food">Helpings left for each cell</param>
        /// <param name="size">Cells along each side of the board</param>
        /// <returns>True if the user had gone back, and what came after is now lost because the dish turned out differently</returns>
        public bool Observe(bool[] cells, int[] ages, int[] food, int size, int generation)
        {
            lock (mLayers)
            {
                if (mCurrent >= 0 && generation < mLayers[mCurrent].Generation)
                {
                    mLayers.Clear(); //The game has gone back to the start.
                    mCurrent = -1;
                }

                bool isSame = mCurrent >= 0 && generation == mLayers[mCurrent].Generation;
                int index = isSame ? mCurrent : mCurrent + 1;
                Layer known = index < mLayers.Count ? mLayers[index] : null;
                if (known != null && !mIsSparkWaiting && known.Generation == generation
                    && cells.AsSpan().SequenceEqual(known.Cells) && food.AsSpan().SequenceEqual(known.Food))
                {
                    mCurrent = index;
                    return false;
                }

                bool isNewHistory = mCurrent < mLayers.Count - 1;
                bool isSpark = mIsSparkWaiting || (isSame && known.IsSpark);
                mIsSparkWaiting = false;
                mLayers.RemoveRange(index, mLayers.Count - index);
                if (generation > 0 || cells.Contains(true)) //An empty dish has no history.
                {
                    mLayers.Add(new Layer(generation, GetColumns(cells, size), isSpark, cells, ages, food));
                }
                if (mLayers.Count > MostLayers)
                {
                    mLayers.RemoveAt(0);
                }
                mCurrent = mLayers.Count - 1;
                return isNewHistory;
            }
        }

        /// <summary>
        /// Make this the current layer.
        /// </summary>
        /// <returns>False if it is no longer in the tube</returns>
        public bool GoTo(Layer layer)
        {
            lock (mLayers)
            {
                int index = mLayers.FindIndex(l => ReferenceEquals(l, layer));
                if (index < 0)
                {
                    return false;
                }
                mCurrent = index;
                return true;
            }
        }

        /// <param name="current">Which of them is in the dish now, or -1 if there are none</param>
        public IReadOnlyList<Layer> GetLayers(out int current)
        {
            lock (mLayers)
            {
                current = mCurrent;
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
