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

namespace ConwaysGameOfLife.Patterns
{
    /// <summary>
    /// A named starting pattern, drawn as text: 'O' is a live cell, anything else is a dead cell.
    /// </summary>
    public class Pattern
    {
        public string Name { get; }
        public string Category { get; }
        public string Description { get; }
        public int Width { get; }
        public int Height { get; }

        /// <summary>
        /// Positions of the live cells, measured from the pattern's top left corner.
        /// </summary>
        public IReadOnlyList<(int X, int Y)> LiveCells { get; }

        public Pattern(string name, string category, string description, string drawing)
        {
            Name = name;
            Category = category;
            Description = description;

            string[] rows = drawing.Split('\n');
            LiveCells = rows
                .SelectMany((row, y) => row.Select((symbol, x) => (symbol, x, y)))
                .Where(c => c.symbol == 'O')
                .Select(c => (c.x, c.y))
                .ToList();
            Width = LiveCells.Max(c => c.X) + 1;
            Height = LiveCells.Max(c => c.Y) + 1;
        }
    }

    /// <summary>
    /// The starting patterns offered in the drop-down list, in display order.
    /// To add one, draw it below. Patterns of the same category must be kept together.
    /// </summary>
    public static class PatternLibrary
    {
        private const string RunsForever = "Runs forever";
        private const string Travellers = "Travellers";
        private const string ChaoticGrowth = "Chaotic growth";

        public static IReadOnlyList<Pattern> All { get; } = new List<Pattern>
        {
            new Pattern("Blinker", RunsForever, "Repeats every 2 generations.", """
                OOO
                """),
            new Pattern("Toad", RunsForever, "Repeats every 2 generations.", """
                .OOO
                OOO
                """),
            new Pattern("Beacon", RunsForever, "Repeats every 2 generations.", """
                OO
                OO
                ..OO
                ..OO
                """),
            new Pattern("Pulsar", RunsForever, "Repeats every 3 generations.", """
                ..OOO...OOO

                O....O.O....O
                O....O.O....O
                O....O.O....O
                ..OOO...OOO

                ..OOO...OOO
                O....O.O....O
                O....O.O....O
                O....O.O....O

                ..OOO...OOO
                """),
            new Pattern("Pentadecathlon", RunsForever, "Repeats every 15 generations.", """
                ..O....O
                OO.OOOO.OO
                ..O....O
                """),
            new Pattern("Figure Eight", RunsForever, "Repeats every 8 generations.", """
                OOO
                OOO
                OOO
                ...OOO
                ...OOO
                ...OOO
                """),
            new Pattern("Kok's Galaxy", RunsForever, "Repeats every 8 generations.", """
                OOOOOO.OO
                OOOOOO.OO
                .......OO
                OO.....OO
                OO.....OO
                OO.....OO
                OO
                OO.OOOOOO
                OO.OOOOOO
                """),
            new Pattern("Queen Bee Shuttle", RunsForever, "Repeats every 30 generations.", """
                .........O
                .......O.O
                ......O.O
                OO...O..O...........OO
                OO....O.O...........OO
                .......O.O
                .........O
                """),
            new Pattern("Twin Bees Shuttle", RunsForever, "Repeats every 46 generations.", """
                .................OO
                OO...............O.O.......OO
                OO.................O.......OO
                .................OOO



                .................OOO
                OO.................O
                OO...............O.O
                .................OO
                """),
            new Pattern("Gosper Glider Gun", RunsForever, "Fires a glider every 30 generations. The small shape at the bottom right absorbs them.", """
                ........................O
                ......................O.O
                ............OO......OO............OO
                ...........O...O....OO............OO
                OO........O.....O...OO
                OO........O...O.OO....O.O
                ..........O.....O.......O
                ...........O...O
                ............OO













                ....................................OO
                ....................................O.O
                ......................................O
                ......................................OO
                """),
            new Pattern("Glider", Travellers, "Moves diagonally until it reaches the edge of the grid.", """
                .O
                ..O
                OOO
                """),
            new Pattern("Lightweight Spaceship", Travellers, "Moves sideways until it reaches the edge of the grid.", """
                .O..O
                O
                O...O
                OOOO
                """),
            new Pattern("R-pentomino", ChaoticGrowth, "Five cells that grow chaotically before settling down.", """
                .OO
                OO
                .O
                """),
            new Pattern("Acorn", ChaoticGrowth, "Seven cells that grow chaotically before settling down.", """
                .O
                ...O
                OO..OOO
                """),
            new Pattern("Diehard", ChaoticGrowth, "Dies out completely after 130 generations.", """
                ......O
                OO
                .O...OOO
                """),
        };
    }
}
