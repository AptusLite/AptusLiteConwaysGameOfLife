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
using System.Windows;

namespace ConwaysGameOfLife.Feeding
{
    /// <summary>
    /// The food in the dish. A new cell normally needs three live neighbours, but only two where there is food.
    /// Each new cell eats one helping, and once the food has gone the normal rules return.
    /// Used by the game loop and by the user interface, so everything is locked.
    /// </summary>
    public class Food
    {
        private const double DropRadius = 5;            //Cells. Larger drops grow more.
        private const double SmallGridRadius = 0.2;     //Compared to the width of the grid, so a drop never fills a small one.
        private const int Helpings = 2;                 //For each cell in the middle of a drop, fading to none at its edge.
        private const int MostHelpings = 6;             //For each cell, however many drops land on it.

        private static readonly Random ran = new Random();
        private readonly object mLock = new object();
        private int[] mHelpings = new int[0];           //For each cell, row by row.
        private int mCellByCell = 0;
        private int mTotal = 0;

        /// <summary>
        /// Food has been dropped into the dish, or put back as it was.
        /// </summary>
        public event Action Dropped;

        /// <summary>
        /// Helpings left in the whole dish.
        /// </summary>
        public int Total
        {
            get
            {
                lock (mLock)
                {
                    return mTotal;
                }
            }
        }

        public void Clear(int cellByCell)
        {
            lock (mLock)
            {
                mCellByCell = cellByCell;
                mHelpings = new int[cellByCell * cellByCell];
                mTotal = 0;
            }
        }

        /// <summary>
        /// Put back the food that was here before.
        /// </summary>
        /// <param name="helpings">From GetHelpings, for a board of the same size</param>
        public void Restore(int[] helpings)
        {
            lock (mLock)
            {
                mHelpings = (int[])helpings.Clone();
                mTotal = helpings.Sum();
            }
            Dropped?.Invoke();
        }

        /// <summary>
        /// Scatter food around a place, most of it in the middle.
        /// </summary>
        /// <param name="place">In cells, from the top left of the board</param>
        /// <param name="wrap">Are opposite edges of the board joined?</param>
        public void Drop(Point place, bool wrap)
        {
            lock (mLock)
            {
                double radius = Math.Min(DropRadius, mCellByCell * SmallGridRadius);
                for (int i = 0; i < mHelpings.Length; i++)
                {
                    double x = GetDistance(i % mCellByCell + 0.5, place.X, wrap) / radius;
                    double y = GetDistance(i / mCellByCell + 0.5, place.Y, wrap) / radius;
                    double fromMiddle = x * x + y * y; //0 in the middle, 1 at the edge.
                    if (fromMiddle < 1)
                    {
                        int before = mHelpings[i];
                        mHelpings[i] = Math.Min(MostHelpings, before + (int)(Helpings * (1 - fromMiddle) + ran.NextDouble()));
                        mTotal += mHelpings[i] - before;
                    }
                }
            }
            Dropped?.Invoke();
        }

        private double GetDistance(double from, double to, bool wrap)
        {
            double distance = Math.Abs(from - to);
            return wrap ? Math.Min(distance, mCellByCell - distance) : distance;
        }

        /// <summary>
        /// Eat one helping, if there is any.
        /// </summary>
        /// <returns>True if there was food here</returns>
        public bool Eat(int cell)
        {
            lock (mLock)
            {
                if (cell >= mHelpings.Length || mHelpings[cell] == 0)
                {
                    return false;
                }
                mHelpings[cell]--;
                mTotal--;
                return true;
            }
        }

        /// <returns>A copy of the helpings left for each cell, row by row</returns>
        public int[] GetHelpings()
        {
            lock (mLock)
            {
                return (int[])mHelpings.Clone();
            }
        }
    }
}
