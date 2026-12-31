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
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Draws a single strike of lightning over the lens, which then fades away.
    /// </summary>
    public class Lightning : FrameworkElement
    {
        private const double FadeSeconds = 0.8;
        private const double Jaggedness = 0.16; //Furthest the lightning strays from a straight line, compared to its length.

        private static readonly Color Violet = Color.FromRgb(116, 92, 255); //Shows up against both light and dark looks.
        private readonly Random mRandom = new Random();
        private IReadOnlyList<Point> mStrikes = new Point[0];

        public Lightning()
        {
            IsHitTestVisible = false; //So that the mouse can still draw underneath.
            Opacity = 0;
        }

        /// <param name="strikes">Where it hits, relative to this element. It forks from the first to the others</param>
        public void Strike(IReadOnlyList<Point> strikes)
        {
            if (!SystemParameters.ClientAreaAnimation) //False if the user has turned animations off in Windows.
            {
                return;
            }

            mStrikes = strikes;
            InvalidateVisual();
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromSeconds(FadeSeconds))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } //One flash that fades, with no flicker.
            });
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (mStrikes.Count == 0)
            {
                return;
            }

            Point centre = new Point(ActualWidth / 2, ActualHeight / 2);
            double radius = ActualWidth / 2 * 0.968; //The rest is the metal rim.
            drawingContext.PushClip(new EllipseGeometry(centre, radius, radius));
            drawingContext.DrawEllipse(new SolidColorBrush(Color.FromArgb(38, 200, 205, 255)), null, centre, radius, radius);

            Point top = new Point(mStrikes[0].X + (mRandom.NextDouble() - 0.5) * radius * 0.5, 0);
            List<Point> trunk = CreateBolt(top, mStrikes[0]);
            DrawBolt(drawingContext, trunk, 1);
            DrawGlow(drawingContext, mStrikes[0], radius * 0.34);
            for (int i = 1; i < mStrikes.Count; i++)
            {
                Point fork = trunk[trunk.Count * (4 + i) / 9]; //Part way down.
                DrawBolt(drawingContext, CreateBolt(fork, mStrikes[i]), 0.6);
                DrawGlow(drawingContext, mStrikes[i], radius * 0.2);
            }
            drawingContext.Pop();
        }

        private static void DrawGlow(DrawingContext drawingContext, Point centre, double radius)
        {
            RadialGradientBrush brush = new RadialGradientBrush();
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(200, 235, 235, 255), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(90, Violet.R, Violet.G, Violet.B), 0.35));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, Violet.R, Violet.G, Violet.B), 1));
            drawingContext.DrawEllipse(brush, null, centre, radius, radius);
        }

        private static void DrawBolt(DrawingContext drawingContext, List<Point> points, double thickness)
        {
            StreamGeometry bolt = new StreamGeometry();
            using (StreamGeometryContext context = bolt.Open())
            {
                context.BeginFigure(points[0], false, false);
                context.PolyLineTo(points, true, true);
            }
            DrawLine(drawingContext, bolt, Color.FromArgb(60, Violet.R, Violet.G, Violet.B), 13 * thickness);
            DrawLine(drawingContext, bolt, Color.FromArgb(150, Violet.R, Violet.G, Violet.B), 6 * thickness);
            DrawLine(drawingContext, bolt, Colors.White, 2.2 * thickness);
        }

        private static void DrawLine(DrawingContext drawingContext, Geometry line, Color colour, double thickness)
        {
            Pen pen = new Pen(new SolidColorBrush(colour), thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            drawingContext.DrawGeometry(null, pen, line);
        }

        /// <summary>
        /// Start with a straight line, then keep moving the middle of each piece sideways to make it jagged.
        /// </summary>
        private List<Point> CreateBolt(Point from, Point to)
        {
            List<Point> points = new List<Point> { from, to };
            for (int round = 0; round < 5; round++)
            {
                List<Point> finer = new List<Point> { points[0] };
                for (int i = 1; i < points.Count; i++)
                {
                    Vector piece = points[i] - points[i - 1];
                    Vector sideways = new Vector(-piece.Y, piece.X) * (mRandom.NextDouble() * 2 - 1) * Jaggedness;
                    finer.Add(points[i - 1] + piece / 2 + sideways);
                    finer.Add(points[i]);
                }
                points = finer;
            }
            return points;
        }
    }
}
