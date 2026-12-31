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
using System.Windows.Threading;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Sunlit water with drifting plankton, shown behind the microscope.
    /// </summary>
    public class UnderwaterBackground : FrameworkElement
    {
        private const int MaxPlankton = 14;
        private const int SpeckLayers = 3;
        private const int SpecksPerLayer = 45;
        private const double Drift = 5; //Furthest that plankton move from where they started, in each direction.

        public static readonly DependencyProperty LensProperty =
            DependencyProperty.Register("Lens", typeof(FrameworkElement), typeof(UnderwaterBackground));

        /// <summary>
        /// The microscope. Plankton are placed in the corners around it, where there are no buttons or labels.
        /// </summary>
        public FrameworkElement Lens
        {
            get { return (FrameworkElement)GetValue(LensProperty); }
            set { SetValue(LensProperty, value); }
        }

        private readonly VisualCollection mVisuals;
        private readonly List<(Animatable Target, DependencyProperty Property)> mAnimations = new List<(Animatable, DependencyProperty)>();
        private readonly List<(Point Centre, double Reach)> mPlankton = new List<(Point, double)>();

        public UnderwaterBackground()
        {
            mVisuals = new VisualCollection(this);
            ClipToBounds = true;
            IsHitTestVisible = false;
            IsVisibleChanged += (sender, e) =>
            {
                Clear();
                if (IsVisible)
                {
                    Dispatcher.BeginInvoke(new Action(Populate), DispatcherPriority.Loaded); //Wait until the lens has been positioned.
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
            drawingContext.DrawRectangle(new LinearGradientBrush(Color.FromRgb(38, 132, 150), Color.FromRgb(6, 36, 66), 90), null, area);

            LinearGradientBrush light = new LinearGradientBrush(Color.FromArgb(34, 200, 255, 240), Color.FromArgb(0, 200, 255, 240), 90);
            for (int i = 0; i < 5; i++)
            {
                double x = area.Width * (0.08 + 0.23 * i);
                StreamGeometry ray = new StreamGeometry();
                using (StreamGeometryContext context = ray.Open())
                {
                    context.BeginFigure(new Point(x, 0), true, true);
                    context.LineTo(new Point(x + 34, 0), true, false);
                    context.LineTo(new Point(x + 28, area.Height), true, false);
                    context.LineTo(new Point(x - 90, area.Height), true, false);
                }
                drawingContext.DrawGeometry(light, null, ray);
            }
        }

        private void Clear()
        {
            foreach (var (target, property) in mAnimations)
            {
                target.BeginAnimation(property, null);
            }
            mAnimations.Clear();
            mPlankton.Clear();
            mVisuals.Clear();
        }

        private void Populate()
        {
            if (!IsVisible || mVisuals.Count > 0 || Lens == null)
            {
                return;
            }

            Random random = new Random();
            for (int i = 0; i < SpeckLayers; i++)
            {
                AddSpecks(random);
            }

            Rect lens = Lens.TransformToVisual(this).TransformBounds(new Rect(Lens.RenderSize));
            for (int attempt = 0; attempt < 600 && mPlankton.Count < MaxPlankton; attempt++)
            {
                double size = 5 + random.NextDouble() * 6;
                double reach = size * 1.9 + Drift;
                Point centre = new Point(
                    lens.Left + random.NextDouble() * (ActualWidth - lens.Left),
                    lens.Top + random.NextDouble() * (ActualHeight - lens.Top));
                if (IsFree(centre, reach, lens))
                {
                    mPlankton.Add((centre, reach));
                    AddPlankton(random, mPlankton.Count, centre, size);
                }
            }
        }

        private bool IsFree(Point centre, double reach, Rect lens)
        {
            Rect allowed = new Rect(lens.TopLeft, new Point(ActualWidth, ActualHeight));
            Point lensCentre = new Point(lens.Left + lens.Width / 2, lens.Top + lens.Height / 2);
            return allowed.Contains(new Rect(centre.X - reach, centre.Y - reach, reach * 2, reach * 2))
                && (centre - lensCentre).Length > lens.Width / 2 + reach
                && mPlankton.TrueForAll(other => (other.Centre - centre).Length > other.Reach + reach);
        }

        private void AddSpecks(Random random)
        {
            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext context = visual.RenderOpen())
            {
                for (int i = 0; i < SpecksPerLayer; i++)
                {
                    double radius = 0.5 + random.NextDouble() * 1.2;
                    Point centre = new Point(random.NextDouble() * ActualWidth, random.NextDouble() * ActualHeight);
                    context.DrawEllipse(CreateBrush((byte)random.Next(35, 100), 190, 245, 225), null, centre, radius, radius);
                }
            }
            AddDrifting(visual, random, new Point(0, 0), 14, 0);
        }

        private void AddPlankton(Random random, int number, Point centre, double size)
        {
            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext context = visual.RenderOpen())
            {
                Pen pen = new Pen(CreateBrush(135, 190, 250, 220), 0.9);
                pen.Freeze();
                switch (number % 4)
                {
                    case 0:
                        DrawRoundDiatom(context, pen, size);
                        break;
                    case 1:
                        DrawLongDiatom(context, pen, size);
                        break;
                    case 2:
                        DrawSpiky(context, pen, size);
                        break;
                    default:
                        DrawChain(context, pen, size);
                        break;
                }
            }
            AddDrifting(visual, random, centre, Drift, 25);
        }

        private static void DrawRoundDiatom(DrawingContext context, Pen pen, double size)
        {
            context.DrawEllipse(CreateBrush(50, 170, 240, 190), pen, new Point(), size, size);
            context.DrawEllipse(null, pen, new Point(), size * 0.55, size * 0.55);
            DrawSpokes(context, pen, 12, size * 0.55, size);
        }

        private static void DrawLongDiatom(DrawingContext context, Pen pen, double size)
        {
            context.DrawEllipse(CreateBrush(60, 200, 235, 140), pen, new Point(), size * 1.6, size * 0.5);
            for (int i = -3; i <= 3; i++)
            {
                double x = i * size * 0.38;
                context.DrawLine(pen, new Point(x, -size * 0.33), new Point(x, size * 0.33));
            }
        }

        private static void DrawSpiky(DrawingContext context, Pen pen, double size)
        {
            DrawSpokes(context, pen, 9, 0, size * 1.4);
            context.DrawEllipse(CreateBrush(130, 255, 190, 150), pen, new Point(), size * 0.45, size * 0.45);
        }

        private static void DrawChain(DrawingContext context, Pen pen, double size)
        {
            for (int i = -2; i <= 2; i++)
            {
                context.DrawEllipse(CreateBrush(60, 150, 235, 180), pen, new Point(i * size * 0.7, Math.Sin(i) * size * 0.25), size * 0.38, size * 0.38);
            }
        }

        private static void DrawSpokes(DrawingContext context, Pen pen, int count, double from, double to)
        {
            for (int i = 0; i < count; i++)
            {
                double angle = i * 2 * Math.PI / count;
                Vector direction = new Vector(Math.Cos(angle), Math.Sin(angle));
                context.DrawLine(pen, new Point() + direction * from, new Point() + direction * to);
            }
        }

        /// <summary>
        /// Add something to the water, moving slowly back and forth around a point.
        /// </summary>
        private void AddDrifting(DrawingVisual visual, Random random, Point centre, double distance, double turn)
        {
            TranslateTransform move = new TranslateTransform(centre.X, centre.Y);
            RotateTransform rotate = new RotateTransform(turn > 0 ? random.Next(360) : 0);
            TransformGroup transform = new TransformGroup();
            transform.Children.Add(rotate);
            transform.Children.Add(move);
            visual.Transform = transform;
            mVisuals.Add(visual);

            if (SystemParameters.ClientAreaAnimation) //False if the user has turned animations off in Windows.
            {
                Animate(move, TranslateTransform.XProperty, random, centre.X, distance);
                Animate(move, TranslateTransform.YProperty, random, centre.Y, distance);
                if (turn > 0)
                {
                    Animate(rotate, RotateTransform.AngleProperty, random, rotate.Angle, turn);
                }
            }
        }

        private void Animate(Animatable target, DependencyProperty property, Random random, double middle, double distance)
        {
            TimeSpan duration = TimeSpan.FromSeconds(6 + random.NextDouble() * 8);
            DoubleAnimation animation = new DoubleAnimation(middle - distance, middle + distance, duration)
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                BeginTime = -duration * random.NextDouble() //Start part way through, so they do not all move together.
            };
            target.BeginAnimation(property, animation);
            mAnimations.Add((target, property));
        }

        private static Brush CreateBrush(byte opacity, byte red, byte green, byte blue)
        {
            Brush brush = new SolidColorBrush(Color.FromArgb(opacity, red, green, blue));
            brush.Freeze();
            return brush;
        }
    }
}
