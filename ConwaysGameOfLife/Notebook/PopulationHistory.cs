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

namespace ConwaysGameOfLife.Notebook
{
    /// <summary>
    /// Something the user did, to be marked on the graph.
    /// </summary>
    public enum Mark { Fed, Spark };

    /// <summary>
    /// The population over the whole life of the dish.
    /// </summary>
    /// <param name="Populations">The highest in each stretch of generations, starting from generation 0</param>
    /// <param name="GenerationsEach">Generations covered by each population</param>
    public record Graph(IReadOnlyList<int> Populations, int GenerationsEach, int LastGeneration, IReadOnlyList<(int Generation, Mark Mark)> Marks);

    /// <summary>
    /// Remembers the population, in less detail as the dish gets older so that a long game never fills the memory.
    /// </summary>
    public class PopulationHistory
    {
        private const int MostPoints = 200; //About one for each dot across the page.
        private const int MostMarks = 40;

        private readonly List<int> mPopulations = new List<int>();
        private readonly List<(int Generation, Mark Mark)> mMarks = new List<(int, Mark)>();
        private int mGenerationsEach = 1;
        private int mLastGeneration = 0;

        public void Clear()
        {
            mPopulations.Clear();
            mMarks.Clear();
            mGenerationsEach = 1;
            mLastGeneration = 0;
        }

        /// <summary>
        /// Can be called again for the same generation, if the user has changed the dish.
        /// </summary>
        public void Add(int generation, int population)
        {
            mLastGeneration = generation;
            while (generation / mGenerationsEach >= MostPoints)
            {
                HalveDetail();
            }

            int point = generation / mGenerationsEach;
            while (mPopulations.Count <= point)
            {
                mPopulations.Add(mPopulations.Count == point ? population : mPopulations.LastOrDefault());
            }
            mPopulations[point] = mGenerationsEach == 1 ? population : Math.Max(mPopulations[point], population);
        }

        /// <summary>
        /// Forget everything after a generation.
        /// </summary>
        /// <param name="keepMarks">If so, later marks are just hidden until that generation comes round again</param>
        public void GoBackTo(int generation, bool keepMarks)
        {
            int points = generation / mGenerationsEach + 1;
            if (mPopulations.Count > points)
            {
                mPopulations.RemoveRange(points, mPopulations.Count - points);
            }
            if (!keepMarks)
            {
                mMarks.RemoveAll(m => m.Generation > generation);
            }
            mLastGeneration = generation;
        }

        /// <summary>
        /// Join the points in pairs, keeping the higher so that no peak is lost.
        /// </summary>
        private void HalveDetail()
        {
            List<int> joined = mPopulations.Chunk(2).Select(pair => pair.Max()).ToList();
            mPopulations.Clear();
            mPopulations.AddRange(joined);
            mGenerationsEach *= 2;
        }

        public void AddMark(int generation, Mark mark)
        {
            mMarks.Add((generation, mark));
            if (mMarks.Count > MostMarks)
            {
                mMarks.RemoveAt(0);
            }
        }

        public Graph GetGraph()
        {
            return new Graph(mPopulations.ToList(), mGenerationsEach, mLastGeneration, mMarks.Where(m => m.Generation <= mLastGeneration).ToList());
        }
    }
}
