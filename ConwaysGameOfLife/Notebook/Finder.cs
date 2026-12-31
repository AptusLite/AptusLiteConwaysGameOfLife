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
using System.Windows;
using System.Windows.Media;
using ConwaysGameOfLife.Microscope;
using ConwaysGameOfLife.ViewModels;

namespace ConwaysGameOfLife.Notebook
{
    /// <summary>
    /// Rings every one of a species in the dish, and follows them as they move.
    /// </summary>
    public class Finder : FrameworkElement
    {
        private const double Space = 1.1;           //Cells between a species and the ring around it.
        private const double LensRadius = 0.968;    //Compared to half the width of this element. The rest is the metal rim.

        private static readonly Pen Outline = CreatePen(Color.FromArgb(150, 0, 0, 0), 4.5); //So that the ring shows up on pale looks.
        private static readonly Pen Ring = CreatePen(Color.FromRgb(255, 236, 90), 2);

        public static readonly DependencyProperty SpeciesProperty = DependencyProperty.Register(
            "Species", typeof(Species), typeof(Finder), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSpeciesChanged));

        /// <summary>
        /// What to look for, or null for nothing.
        /// </summary>
        public Species Species
        {
            get { return (Species)GetValue(SpeciesProperty); }
            set { SetValue(SpeciesProperty, value); }
        }

        /// <summary>
        /// Used to work out where things appear when the board is seen through the lens.
        /// </summary>
        public MicroscopeView Microscope { get; set; }

        public Finder()
        {
            IsHitTestVisible = false; //So that the mouse can still draw underneath.
        }

        private static void OnSpeciesChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            Finder finder = (Finder)sender;
            CompositionTarget.Rendering -= finder.Update;
            if (e.NewValue != null)
            {
                CompositionTarget.Rendering += finder.Update;
            }
        }

        /// <summary>
        /// Called every time the screen is about to be drawn, while there is something to look for.
        /// </summary>
        private void Update(object sender, EventArgs e)
        {
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (Species == null || !(DataContext is ViewModelCells viewModel))
            {
                return;
            }

            foreach (Point place in viewModel.FindSpecies(Species))
            {
                DrawRing(drawingContext, viewModel, place);
            }
        }

        /// <param name="place">On the board</param>
        private void DrawRing(DrawingContext drawingContext, ViewModelCells viewModel, Point place)
        {
            double radius = (Species.Size / 2.0 + Space) * ViewModelCells.RatioOfCellToCanvas;
            if (!viewModel.IsMicroscope)
            {
                DrawCircle(drawingContext, place, radius);
                return;
            }

            Point centre = Microscope.FromBoardPosition(place, viewModel.CellByCell);
            radius = Microscope.FromBoardPosition(place + new Vector(radius, 0), viewModel.CellByCell).X - centre.X;
            Point middle = new Point(ActualWidth / 2, ActualHeight / 2);
            double lens = ActualWidth / 2 * LensRadius;
            Vector fromMiddle = centre - middle;
            if (fromMiddle.Length > lens)
            {
                fromMiddle.Normalize();
                DrawArrow(drawingContext, middle + fromMiddle * (lens - 5), fromMiddle); //Hidden by the corner of the lens.
                return;
            }

            drawingContext.PushClip(new EllipseGeometry(middle, lens, lens));
            DrawCircle(drawingContext, centre, radius);
            drawingContext.Pop();
        }

        private static void DrawCircle(DrawingContext drawingContext, Point centre, double radius)
        {
            drawingContext.DrawEllipse(null, Outline, centre, radius, radius);
            drawingContext.DrawEllipse(null, Ring, centre, radius, radius);
        }

        private static void DrawArrow(DrawingContext drawingContext, Point tip, Vector direction)
        {
            Vector across = new Vector(-direction.Y, direction.X) * 7;
            Point back = tip - direction * 12;
            StreamGeometry arrow = new StreamGeometry();
            using (StreamGeometryContext shape = arrow.Open())
            {
                shape.BeginFigure(tip, true, true);
                shape.LineTo(back + across, true, true);
                shape.LineTo(back - across, true, true);
            }
            drawingContext.DrawGeometry(null, Outline, arrow);
            drawingContext.DrawGeometry(Ring.Brush, null, arrow);
        }

        private static Pen CreatePen(Color colour, double thickness)
        {
            Pen pen = new Pen(new SolidColorBrush(colour), thickness);
            pen.Freeze();
            return pen;
        }
    }
}
