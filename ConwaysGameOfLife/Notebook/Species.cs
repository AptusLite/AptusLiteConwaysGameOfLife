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
using System.Text;

namespace ConwaysGameOfLife.Notebook
{
    /// <summary>
    /// A shape that the lab notebook can recognise, whichever way round it is and whatever stage of its movement it is at.
    /// </summary>
    public class Species
    {
        private const int MostStages = 60;

        public string Name { get; }
        public string Plural { get; }
        public IReadOnlyList<(int X, int Y)> Cells { get; }

        /// <summary>
        /// Width or height in cells, whichever is larger.
        /// </summary>
        public int Size { get; }

        public Species(string name, string plural, params string[] rows)
        {
            Name = name;
            Plural = plural;
            Cells = rows.SelectMany((row, y) => row.Select((c, x) => (Cell: c, X: x, Y: y)))
                .Where(c => c.Cell == 'O')
                .Select(c => (c.X, c.Y))
                .ToList();
            Size = Cells.Max(c => Math.Max(c.X, c.Y)) + 1;
        }

        /// <summary>
        /// The key of every shape it can have: each stage of its movement, turned and flipped every way.
        /// </summary>
        public ISet<string> GetKeys()
        {
            HashSet<string> keys = new HashSet<string>();
            IReadOnlyList<(int X, int Y)> stage = Cells;
            for (int i = 0; i < MostStages && !keys.Contains(GetKey(stage)); i++)
            {
                IReadOnlyList<(int X, int Y)> turned = stage;
                for (int turn = 0; turn < 4; turn++)
                {
                    turned = turned.Select(c => (-c.Y, c.X)).ToList();
                    keys.Add(GetKey(turned));
                    keys.Add(GetKey(turned.Select(c => (-c.X, c.Y)).ToList()));
                }
                stage = GetNextStage(stage);
            }
            return keys;
        }

        /// <summary>
        /// Text that is the same for the same shape, wherever it is.
        /// </summary>
        public static string GetKey(IReadOnlyList<(int X, int Y)> cells)
        {
            int left = cells.Min(c => c.X);
            int top = cells.Min(c => c.Y);
            StringBuilder key = new StringBuilder();
            foreach (var (x, y) in cells.OrderBy(c => c.Y).ThenBy(c => c.X))
            {
                key.Append(x - left).Append(',').Append(y - top).Append(' ');
            }
            return key.ToString();
        }

        private static IReadOnlyList<(int X, int Y)> GetNextStage(IReadOnlyList<(int X, int Y)> cells)
        {
            HashSet<(int, int)> alive = cells.ToHashSet();
            Dictionary<(int X, int Y), int> neighbours = new Dictionary<(int X, int Y), int>();
            foreach (var (x, y) in cells)
            {
                for (int i = 0; i < 9; i++)
                {
                    var place = (x + i % 3 - 1, y + i / 3 - 1);
                    neighbours[place] = neighbours.GetValueOrDefault(place) + (place == (x, y) ? 0 : 1);
                }
            }
            return neighbours.Where(n => n.Value == 3 || (n.Value == 2 && alive.Contains(n.Key))).Select(n => n.Key).ToList();
        }
    }
}
