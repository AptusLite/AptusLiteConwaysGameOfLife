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

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// The deep sea floor around a hydrothermal vent, shown behind the microscope.
    /// Smoking chimneys and tube worms stand in the corners below the lens, lit by a glow from beneath.
    /// </summary>
    public class VentBackground : FrameworkElement
    {
        private const int BubbleCount = 44;
        private const int SmokeCount = 9;       //Puffs from each chimney.
        private const int SpeckCount = 90;
        private const double StillTime = 100;   //Moment shown if animations are turned off. Any will do.

        public static readonly DependencyProperty LensProperty =
            DependencyProperty.Register("Lens", typeof(FrameworkElement), typeof(VentBackground));

        /// <summary>
        /// The microscope. Everything is placed in the corners around it, where there are no buttons or labels.
        /// </summary>
        public FrameworkElement Lens
        {
            get { return (FrameworkElement)GetValue(LensProperty); }
            set { SetValue(LensProperty, value); }
        }

        /// <summary>
        /// Something that rises from the vent, again and again.
        /// </summary>
        private class Riser
        {
            public Point Start;
            public double Height;
            public double Seconds;  //Time taken to rise.
            public double Offset;   //How far through its first rise it starts, from 0 to 1.
            public double Radius;
            public double Sway;
        }

        private static readonly Brush GlowBrush = CreateSoftBrush(Color.FromArgb(200, 255, 112, 28));
        private static readonly Brush SmokeBrush = CreateSoftBrush(Color.FromArgb(210, 150, 122, 112));
        private static readonly Brush BubbleBrush = CreateBrush(Color.FromArgb(46, 255, 214, 170));
        private static readonly Pen BubblePen = CreatePen(Color.FromArgb(190, 255, 214, 170), 0.8);
        private static readonly Brush ShineBrush = CreateBrush(Color.FromArgb(200, 255, 245, 230));
        private static readonly Brush MouthBrush = CreateSoftBrush(Color.FromArgb(235, 255, 176, 70));

        private readonly DrawingVisual mScenery = new DrawingVisual(); //Drawn once.
        private readonly DrawingVisual mMoving = new DrawingVisual();  //Drawn again for every frame.
        private readonly VisualCollection mVisuals;
        private readonly List<Riser> mBubbles = new List<Riser>();
        private readonly List<Riser> mSmoke = new List<Riser>();
        private readonly List<Point> mMouths = new List<Point>(); //Tops of the chimneys.
        private Size mDrawnSize;

        public VentBackground()
        {
            mVisuals = new VisualCollection(this) { mMoving, mScenery };
            ClipToBounds = true;
            IsHitTestVisible = false;
            IsVisibleChanged += (sender, e) =>
            {
                CompositionTarget.Rendering -= Update;
                mDrawnSize = new Size();
                if (IsVisible)
                {
                    CompositionTarget.Rendering += Update;
                }
            };
        }

        protected override int VisualChildrenCount
        {
            get { return mVisuals.Count; }
        }

        protected override Visual GetVisualChild(int index)
        {
            return mVisuals[index];
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            Rect area = new Rect(RenderSize);
            LinearGradientBrush water = new LinearGradientBrush(Color.FromRgb(8, 12, 24), Color.FromRgb(44, 16, 12), 90);
            water.GradientStops.Insert(1, new GradientStop(Color.FromRgb(16, 12, 20), 0.55));
            drawingContext.DrawRectangle(water, null, area);
        }

        /// <summary>
        /// Called every time the screen is about to be drawn, while this element is visible.
        /// </summary>
        private void Update(object sender, EventArgs e)
        {
            if (Lens == null || Lens.ActualWidth == 0 || ActualWidth == 0)
            {
                return;
            }

            bool isNew = mDrawnSize != RenderSize;
            if (isNew)
            {
                mDrawnSize = RenderSize;
                CreateScenery();
            }
            if (SystemParameters.ClientAreaAnimation) //False if the user has turned animations off in Windows.
            {
                DrawMoving(((RenderingEventArgs)e).RenderingTime.TotalSeconds);
            }
            else if (isNew)
            {
                DrawMoving(StillTime);
            }
        }

        private void CreateScenery()
        {
            Random random = new Random();
            Rect lens = Lens.TransformToVisual(this).TransformBounds(new Rect(Lens.RenderSize));
            double floor = ActualHeight;
            double left = lens.Left;
            double right = ActualWidth;
            mBubbles.Clear();
            mSmoke.Clear();
            mMouths.Clear();

            using (DrawingContext context = mScenery.RenderOpen())
            {
                DrawSpecks(context, random);
                DrawWorms(context, random, left + 48, floor, 5, 34);
                DrawWorms(context, random, right - 84, floor, 5, 34);
                DrawChimney(context, random, left + 24, floor, 88, 15);
                DrawChimney(context, random, right - 26, floor, 118, 17);
                DrawChimney(context, random, right - 54, floor, 62, 12);
            }

            foreach (Point mouth in mMouths)
            {
                for (int i = 0; i < SmokeCount; i++)
                {
                    mSmoke.Add(new Riser
                    {
                        Start = mouth,
                        Height = 90 + 50 * random.NextDouble(),
                        Seconds = 7,
                        Offset = (i + random.NextDouble() * 0.5) / SmokeCount,
                        Radius = 11 + 5 * random.NextDouble(),
                        Sway = 5 * (random.NextDouble() - 0.5)
                    });
                }
            }

            for (int i = 0; i < BubbleCount; i++)
            {
                double radius = 1.4 + 3.4 * Math.Pow(random.NextDouble(), 2);
                double margin = radius + 7;
                double fromSide = margin + 85 * Math.Pow(random.NextDouble(), 1.5); //Most are near the sides, as the lens hides the middle.
                mBubbles.Add(new Riser
                {
                    Start = new Point(i % 2 == 0 ? left + fromSide : right - fromSide, floor),
                    Height = floor - lens.Top - margin,
                    Seconds = 7 + 7 * random.NextDouble(),
                    Offset = random.NextDouble(),
                    Radius = radius,
                    Sway = 2 + 4 * random.NextDouble()
                });
            }
        }

        private void DrawSpecks(DrawingContext context, Random random)
        {
            for (int i = 0; i < SpeckCount; i++)
            {
                double radius = 0.4 + 0.7 * random.NextDouble();
                Point centre = new Point(random.NextDouble() * ActualWidth, random.NextDouble() * ActualHeight);
                context.DrawEllipse(CreateBrush(Color.FromArgb((byte)random.Next(30, 90), 200, 205, 220)), null, centre, radius, radius);
            }
        }

        /// <summary>
        /// A crooked stack of rock, narrower at the top, with a glowing edge.
        /// </summary>
        private void DrawChimney(DrawingContext context, Random random, double x, double floor, double height, double halfWidth)
        {
            const int Steps = 7;
            List<Point> outline = new List<Point>();
            for (int i = 0; i <= Steps; i++)
            {
                double up = (double)i / Steps;
                outline.Add(new Point(x - halfWidth * (1 - 0.6 * up) - 3 * random.NextDouble(), floor - height * up));
            }
            for (int i = Steps; i >= 0; i--)
            {
                double up = (double)i / Steps;
                outline.Add(new Point(x + halfWidth * (1 - 0.6 * up) + 3 * random.NextDouble(), floor - height * up));
            }

            StreamGeometry rock = new StreamGeometry();
            using (StreamGeometryContext shape = rock.Open())
            {
                shape.BeginFigure(outline[0], true, true);
                shape.PolyLineTo(outline, true, true);
            }
            Brush fill = new LinearGradientBrush(Color.FromRgb(96, 52, 38), Color.FromRgb(26, 15, 18), 90);
            Pen edge = CreatePen(Color.FromArgb(150, 236, 120, 60), 1);
            context.DrawGeometry(fill, edge, rock);
            for (int i = 0; i < 6; i++) //Cracks, showing the heat inside.
            {
                double up = 0.1 + 0.8 * random.NextDouble();
                double across = halfWidth * (1 - 0.6 * up) * (random.NextDouble() - 0.5);
                Point crack = new Point(x + across, floor - height * up);
                context.DrawLine(CreatePen(Color.FromArgb(170, 255, 140, 50), 1), crack, crack + new Vector(3 * random.NextDouble() - 1.5, 4 + 4 * random.NextDouble()));
            }
            mMouths.Add(new Point(x, floor - height));
        }

        /// <summary>
        /// Giant tube worms, which live around real vents: pale tubes with red plumes.
        /// </summary>
        private static void DrawWorms(DrawingContext context, Random random, double x, double floor, int count, double height)
        {
            Pen shade = CreatePen(Color.FromRgb(112, 88, 78), 4.6);
            Pen tube = CreatePen(Color.FromRgb(214, 200, 180), 3);
            for (int i = 0; i < count; i++)
            {
                Point foot = new Point(x + i * 5 + 2 * random.NextDouble(), floor + 2);
                Vector lean = new Vector((i - (count - 1) / 2.0) * 3 + 6 * (random.NextDouble() - 0.5), -height * (0.35 + 0.65 * random.NextDouble()));
                Point top = foot + lean;
                Point bend = foot + new Vector(-lean.X * 0.5, lean.Y * 0.6);
                Geometry curve = CreateCurve(foot, bend, top);
                context.DrawGeometry(null, shade, curve);
                context.DrawGeometry(null, tube, curve);
                DrawPlume(context, random, top, top - bend);
            }
        }

        /// <summary>
        /// A feathery red plume, fanning out from the top of a tube.
        /// </summary>
        private static void DrawPlume(DrawingContext context, Random random, Point top, Vector direction)
        {
            const int Feathers = 9;
            direction.Normalize();
            Vector across = new Vector(-direction.Y, direction.X);
            for (int i = 0; i < Feathers; i++)
            {
                double side = 2.0 * i / (Feathers - 1) - 1; //-1 on one side, 1 on the other.
                double length = 11 * (1 - 0.35 * side * side) * (0.85 + 0.3 * random.NextDouble());
                Point tip = top + direction * length + across * side * 6.5;
                Point bend = top + direction * length * 0.45 + across * side * 6;
                byte shade = (byte)(i * 97 % 60);
                context.DrawGeometry(null, CreatePen(Color.FromRgb((byte)(180 + shade), (byte)(28 + shade), (byte)(36 + shade / 2)), 1.5), CreateCurve(top, bend, tip));
            }
        }

        private static Geometry CreateCurve(Point from, Point bend, Point to)
        {
            StreamGeometry curve = new StreamGeometry();
            using (StreamGeometryContext shape = curve.Open())
            {
                shape.BeginFigure(from, false, false);
                shape.QuadraticBezierTo(bend, to, true, true);
            }
            curve.Freeze();
            return curve;
        }

        private void DrawMoving(double time)
        {
            using (DrawingContext context = mMoving.RenderOpen())
            {
                double pulse = 0.86 + 0.09 * Math.Sin(time * 0.9) + 0.05 * Math.Sin(time * 2.3); //Slow and slight, so never a flicker.
                context.PushOpacity(pulse);
                context.DrawEllipse(GlowBrush, null, new Point(ActualWidth * 0.6, ActualHeight + 30), ActualWidth * 0.62, ActualHeight * 0.42);
                foreach (Point mouth in mMouths)
                {
                    context.DrawEllipse(MouthBrush, null, mouth, 15, 11);
                }
                context.Pop();

                foreach (Riser puff in mSmoke)
                {
                    double progress = GetProgress(puff, time);
                    double radius = puff.Radius * (0.35 + 0.65 * progress);
                    context.PushOpacity(Math.Min(1, progress * 6) * (1 - progress));
                    context.DrawEllipse(SmokeBrush, null, GetPosition(puff, progress), radius, radius);
                    context.Pop();
                }
                foreach (Riser bubble in mBubbles)
                {
                    double progress = GetProgress(bubble, time);
                    Point centre = GetPosition(bubble, progress);
                    context.PushOpacity(Math.Min(1, Math.Min(progress * 12, (1 - progress) * 5)));
                    context.DrawEllipse(BubbleBrush, BubblePen, centre, bubble.Radius, bubble.Radius);
                    context.DrawEllipse(ShineBrush, null, centre - new Vector(bubble.Radius, bubble.Radius) * 0.35, bubble.Radius * 0.22, bubble.Radius * 0.22);
                    context.Pop();
                }
            }
        }

        private static double GetProgress(Riser riser, double time)
        {
            double rises = time / riser.Seconds + riser.Offset;
            return rises - Math.Floor(rises);
        }

        private static Point GetPosition(Riser riser, double progress)
        {
            double sway = riser.Sway * Math.Sin(progress * 14 + riser.Offset * 20) * Math.Min(1, progress * 3);
            return new Point(riser.Start.X + sway, riser.Start.Y - riser.Height * progress);
        }

        /// <summary>
        /// Strongest in the middle, fading to nothing at the edge.
        /// </summary>
        private static Brush CreateSoftBrush(Color colour)
        {
            RadialGradientBrush brush = new RadialGradientBrush();
            brush.GradientStops.Add(new GradientStop(colour, 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(colour.A * 0.4), colour.R, colour.G, colour.B), 0.45));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, colour.R, colour.G, colour.B), 1));
            brush.Freeze();
            return brush;
        }

        private static Brush CreateBrush(Color colour)
        {
            Brush brush = new SolidColorBrush(colour);
            brush.Freeze();
            return brush;
        }

        private static Pen CreatePen(Color colour, double thickness)
        {
            Pen pen = new Pen(CreateBrush(colour), thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        }
    }
}
