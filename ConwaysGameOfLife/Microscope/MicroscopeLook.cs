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
using System.Windows.Media;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// The colours of one way of viewing a sample under the microscope.
    /// </summary>
    public class MicroscopeLook
    {
        public Color Centre { get; private set; }       //Background in the middle of the lens
        public Color Edge { get; private set; }         //Background at the rim of the lens
        public Color FromBelow { get; private set; }    //Light added at the bottom of the lens. Black is none
        public Color Body { get; private set; }
        public Color Membrane { get; private set; }
        public Color Nucleus { get; private set; }
        public float BodyOpacity { get; private set; }  //0 is invisible, 1 is solid
        public float Shine { get; private set; }        //Strength of the light reflected by the membrane
        public float GridLines { get; private set; }    //Added to the background, so negative is darker
        public bool Glows { get; private set; }

        public static readonly MicroscopeLook Pond = new MicroscopeLook
        {
            Centre = Color.FromRgb(236, 244, 214),
            Edge = Color.FromRgb(168, 196, 150),
            Body = Color.FromRgb(104, 176, 92),
            Membrane = Color.FromRgb(38, 92, 48),
            Nucleus = Color.FromRgb(44, 84, 60),
            BodyOpacity = 0.62f,
            Shine = 0.55f,
            GridLines = -13
        };

        public static readonly MicroscopeLook Darkfield = new MicroscopeLook
        {
            Centre = Color.FromRgb(10, 26, 44),
            Edge = Color.FromRgb(2, 7, 16),
            Body = Color.FromRgb(40, 170, 190),
            Membrane = Color.FromRgb(170, 255, 240),
            Nucleus = Color.FromRgb(255, 214, 120),
            BodyOpacity = 0.42f,
            Shine = 0.3f,
            GridLines = 14,
            Glows = true
        };

        public static readonly MicroscopeLook Stained = new MicroscopeLook
        {
            Centre = Color.FromRgb(252, 240, 246),
            Edge = Color.FromRgb(226, 196, 216),
            Body = Color.FromRgb(226, 128, 176),
            Membrane = Color.FromRgb(140, 44, 110),
            Nucleus = Color.FromRgb(84, 30, 120),
            BodyOpacity = 0.6f,
            Shine = 0.55f,
            GridLines = -13
        };

        public static readonly MicroscopeLook Vent = new MicroscopeLook
        {
            Centre = Color.FromRgb(34, 16, 20),
            Edge = Color.FromRgb(10, 5, 10),
            FromBelow = Color.FromRgb(122, 42, 6),
            Body = Color.FromRgb(236, 84, 58),
            Membrane = Color.FromRgb(255, 212, 150),
            Nucleus = Color.FromRgb(255, 246, 205),
            BodyOpacity = 0.5f,
            Shine = 0.35f,
            GridLines = 12,
            Glows = true
        };
    }
}
