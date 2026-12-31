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
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace ConwaysGameOfLife.Views
{
    /// <summary>
    /// Lets a window ask Windows to draw its title bar in a different colour, with white text.
    /// It is still the real title bar, so moving, snapping and closing the window all work as usual.
    /// This needs Windows 11. Earlier versions ignore it, and keep their normal colour.
    /// </summary>
    public static class TitleBar
    {
        private const int DarkMode = 20;                //Attributes of a window. Dark mode makes the buttons light.
        private const int CaptionColour = 35;
        private const int TextColour = 36;
        private const int NormalColour = -1;            //Let Windows choose.
        private const int White = 0xFFFFFF;

        public static readonly DependencyProperty ColourProperty =
            DependencyProperty.RegisterAttached("Colour", typeof(Color?), typeof(TitleBar), new PropertyMetadata(null, OnColourChanged));

        /// <returns>Null for the normal colour</returns>
        public static Color? GetColour(Window window)
        {
            return (Color?)window.GetValue(ColourProperty);
        }

        public static void SetColour(Window window, Color? colour)
        {
            window.SetValue(ColourProperty, colour);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private static void OnColourChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is Window window)
            {
                window.SourceInitialized -= OnSourceInitialized;
                if (new WindowInteropHelper(window).Handle == IntPtr.Zero)
                {
                    window.SourceInitialized += OnSourceInitialized; //Too early, as Windows has not made the window yet.
                }
                else
                {
                    Update(window);
                }
            }
        }

        private static void OnSourceInitialized(object sender, EventArgs e)
        {
            Update((Window)sender);
        }

        private static void Update(Window window)
        {
            Color? colour = GetColour(window);
            Set(window, DarkMode, colour.HasValue ? 1 : 0);
            Set(window, CaptionColour, colour.HasValue ? colour.Value.R | (colour.Value.G << 8) | (colour.Value.B << 16) : NormalColour);
            Set(window, TextColour, colour.HasValue ? White : NormalColour);
        }

        /// <summary>
        /// The result is ignored, as a title bar in the normal colour does no harm.
        /// </summary>
        private static void Set(Window window, int attribute, int value)
        {
            DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, attribute, ref value, sizeof(int));
        }
    }
}
