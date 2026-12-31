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
    /// Something recognised on the board.
    /// </summary>
    /// <param name="X">Middle of its cells</param>
    /// <param name="IsAlone">False if other cells are close enough to affect it, so it may be about to change</param>
    public record Sighting(Species Species, double X, double Y, bool IsAlone);

    /// <summary>
    /// Finds the clumps of live cells on the board, and looks each one up in the catalogue.
    /// </summary>
    public static class Recogniser
    {
        private const int Touching = 1;
        private const int Affecting = 2; //Cells this close share a neighbour, so they can affect each other. Any further and they cannot.

        private static readonly Dictionary<string, Species> s_species = CreateIndex();
        private static readonly int s_largest = s_species.Keys.Max(key => key.Count(c => c == ' '));

        /// <param name="alive">Every cell, row by row</param>
        /// <param name="wrap">True if opposite edges are joined</param>
        /// <returns>What was recognised, and how many clumps were not</returns>
        public static (List<Sighting> Sightings, int Unknown) Look(bool[] alive, int cellByCell, bool wrap)
        {
            List<Sighting> sightings = new List<Sighting>();
            int unknown = 0;
            foreach (List<(int X, int Y)> clump in GetClumps(GetLiveCells(alive, cellByCell), Affecting, cellByCell, wrap))
            {
                Species species = Identify(clump);
                if (species != null)
                {
                    sightings.Add(CreateSighting(species, clump, true));
                    continue;
                }

                //Two things can sit side by side, so see if any of the separate pieces are known.
                bool isAllKnown = true;
                foreach (List<(int X, int Y)> piece in GetClumps(clump, Touching, cellByCell, wrap))
                {
                    species = Identify(piece);
                    if (species != null)
                    {
                        sightings.Add(CreateSighting(species, piece, false));
                    }
                    isAllKnown &= species != null;
                }
                unknown += isAllKnown ? 0 : 1;
            }
            return (sightings, unknown);
        }

        private static Dictionary<string, Species> CreateIndex()
        {
            Dictionary<string, Species> index = new Dictionary<string, Species>();
            foreach (Species species in SpeciesCatalogue.All)
            {
                foreach (string key in species.GetKeys())
                {
                    index.Add(key, species);
                }
            }
            return index;
        }

        private static Species Identify(List<(int X, int Y)> cells)
        {
            return cells.Count <= s_largest ? s_species.GetValueOrDefault(Species.GetKey(cells)) : null;
        }

        private static Sighting CreateSighting(Species species, List<(int X, int Y)> cells, bool isAlone)
        {
            return new Sighting(species, cells.Average(c => c.X), cells.Average(c => c.Y), isAlone);
        }

        private static List<(int X, int Y)> GetLiveCells(bool[] alive, int cellByCell)
        {
            return Enumerable.Range(0, alive.Length).Where(i => alive[i]).Select(i => (i % cellByCell, i / cellByCell)).ToList();
        }

        /// <summary>
        /// Group together cells that are within a distance of each other, directly or through other cells.
        /// A clump that crosses a joined edge carries on past it, so that its shape stays in one piece.
        /// </summary>
        private static IEnumerable<List<(int X, int Y)>> GetClumps(List<(int X, int Y)> cells, int distance, int cellByCell, bool wrap)
        {
            (int, int) ToBoard((int X, int Y) place) => wrap ? (Wrap(place.X, cellByCell), Wrap(place.Y, cellByCell)) : place;

            HashSet<(int, int)> left = cells.Select(ToBoard).ToHashSet();
            foreach (var start in cells)
            {
                if (!left.Remove(ToBoard(start)))
                {
                    continue; //Already in a clump.
                }

                List<(int X, int Y)> clump = new List<(int X, int Y)> { start };
                for (int i = 0; i < clump.Count; i++)
                {
                    for (int y = -distance; y <= distance; y++)
                    {
                        for (int x = -distance; x <= distance; x++)
                        {
                            var place = (clump[i].X + x, clump[i].Y + y);
                            if (left.Remove(ToBoard(place)))
                            {
                                clump.Add(place);
                            }
                        }
                    }
                }
                yield return clump;
            }
        }

        private static int Wrap(int position, int cellByCell)
        {
            return (position % cellByCell + cellByCell) % cellByCell;
        }
    }
}
