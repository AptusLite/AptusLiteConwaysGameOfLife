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
using System.Collections.Generic;

namespace ConwaysGameOfLife.Notebook
{
    /// <summary>
    /// Everything the lab notebook can recognise. To add one, draw it here with O for each live cell, at any stage of its movement.
    /// It must come back to the same shape within 60 generations, and have no gaps wider than one cell.
    /// </summary>
    public static class SpeciesCatalogue
    {
        public static IReadOnlyList<Species> All { get; } = new List<Species>
        {
            //Travelling
            new Species("Glider", "Gliders",
                ".O.",
                "..O",
                "OOO"),
            new Species("Light spaceship", "Light spaceships",
                "O..O.",
                "....O",
                "O...O",
                ".OOOO"),
            new Species("Middle spaceship", "Middle spaceships",
                "..O...",
                "O...O.",
                ".....O",
                "O....O",
                ".OOOOO"),
            new Species("Heavy spaceship", "Heavy spaceships",
                "..OO...",
                "O....O.",
                "......O",
                "O.....O",
                ".OOOOOO"),

            //Pulsing
            new Species("Blinker", "Blinkers",
                "OOO"),
            new Species("Toad", "Toads",
                ".OOO",
                "OOO."),
            new Species("Beacon", "Beacons",
                "OO..",
                "OO..",
                "..OO",
                "..OO"),
            new Species("Pulsar", "Pulsars",
                "..OOO...OOO..",
                ".............",
                "O....O.O....O",
                "O....O.O....O",
                "O....O.O....O",
                "..OOO...OOO..",
                ".............",
                "..OOO...OOO..",
                "O....O.O....O",
                "O....O.O....O",
                "O....O.O....O",
                ".............",
                "..OOO...OOO.."),

            //Still
            new Species("Block", "Blocks",
                "OO",
                "OO"),
            new Species("Beehive", "Beehives",
                ".OO.",
                "O..O",
                ".OO."),
            new Species("Loaf", "Loaves",
                ".OO.",
                "O..O",
                ".O.O",
                "..O."),
            new Species("Boat", "Boats",
                "OO.",
                "O.O",
                ".O."),
            new Species("Tub", "Tubs",
                ".O.",
                "O.O",
                ".O."),
            new Species("Ship", "Ships",
                "OO.",
                "O.O",
                ".OO"),
            new Species("Pond", "Ponds",
                ".OO.",
                "O..O",
                "O..O",
                ".OO."),
            new Species("Eater", "Eaters",
                "OO..",
                "O.O.",
                "..O.",
                "..OO")
        };
    }
}
