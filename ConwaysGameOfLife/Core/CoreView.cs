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
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ConwaysGameOfLife.Core
{
    /// <summary>
    /// Shows the core sample in its tube, with generation numbers down the side.
    /// </summary>
    public class CoreView : FrameworkElement
    {
        private const double PixelsEach = 2;            //For each of WPF's units, to keep it sharp on a high resolution screen.
        private const double TubeWidth = CorePainter.Width / PixelsEach;
        private const double TubeHeight = CorePainter.Height / PixelsEach;
        private const double LayerHeight = CorePainter.LayerHeight / PixelsEach;
        private const double CapHeight = 11;
        private const double CapOverhang = 3;           //On each side of the tube.
        private const int GenerationsPerMark = 50;
        private static readonly TimeSpan TimeBetweenPaints = TimeSpan.FromSeconds(0.04);

        public static readonly DependencyProperty SampleProperty =
            DependencyProperty.Register("Sample", typeof(CoreSample), typeof(CoreView));

        public CoreSample Sample
        {
            get { return (CoreSample)GetValue(SampleProperty); }
            set { SetValue(SampleProperty, value); }
        }

        public static readonly DependencyProperty ForegroundProperty =
            TextElement.ForegroundProperty.AddOwner(typeof(CoreView),
                new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

        /// <summary>
        /// Colour of the generation numbers.
        /// </summary>
        public Brush Foreground
        {
            get { return (Brush)GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
        }

        private static readonly Brush sMetal = CreateMetal();
        private static readonly Pen sGlassEdge = CreatePen(Color.FromArgb(110, 170, 200, 220));
        private static readonly Pen sMetalEdge = CreatePen(Color.FromArgb(200, 0, 0, 0));

        private readonly CorePainter mPainter = new CorePainter();
        private readonly WriteableBitmap mBitmap = new WriteableBitmap(CorePainter.Width, CorePainter.Height, 96, 96, PixelFormats.Pbgra32, null);
        private IReadOnlyList<Layer> mLayers = null;    //In the picture at the moment. Null until the first one.
        private TimeSpan mLastPaint;

        public CoreView()
        {
            Width = CapOverhang * 2 + TubeWidth + 24;   //With room for the numbers.
            Height = CapHeight * 2 + TubeHeight;
            IsVisibleChanged += (sender, e) =>
            {
                CompositionTarget.Rendering -= Update;
                if (IsVisible)
                {
                    mLastPaint = TimeSpan.Zero;
                    CompositionTarget.Rendering += Update;
                }
            };
        }

        /// <summary>
        /// Called every time the screen is about to be drawn, while this element is visible.
        /// </summary>
        private void Update(object sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (Sample == null || now - mLastPaint < TimeBetweenPaints)
            {
                return;
            }

            IReadOnlyList<Layer> layers = Sample.GetLayers();
            if (mLayers == null || !layers.SequenceEqual(mLayers, ReferenceEqualityComparer.Instance))
            {
                mLastPaint = now;
                mLayers = layers;
                mBitmap.WritePixels(new Int32Rect(0, 0, CorePainter.Width, CorePainter.Height), mPainter.Paint(layers), CorePainter.Width * 4, 0);
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            Rect tube = new Rect(CapOverhang, CapHeight, TubeWidth, TubeHeight);
            drawingContext.DrawImage(mBitmap, tube);
            drawingContext.DrawRectangle(null, sGlassEdge, tube);
            foreach (double top in new[] { 0, CapHeight + TubeHeight })
            {
                drawingContext.DrawRoundedRectangle(sMetal, sMetalEdge, new Rect(0, top, TubeWidth + CapOverhang * 2, CapHeight), 2.5, 2.5);
            }

            if (mLayers != null && mLayers.Count > 0)
            {
                DrawMarks(drawingContext, tube);
            }
        }

        private void DrawMarks(DrawingContext drawingContext, Rect tube)
        {
            Pen pen = new Pen(Foreground, 0.7);
            for (int i = 0; i < mLayers.Count; i++)
            {
                int generation = mLayers[i].Generation;
                if (generation % GenerationsPerMark == 0)
                {
                    double y = tube.Bottom - (i + 0.5) * LayerHeight;
                    drawingContext.DrawLine(pen, new Point(tube.Right + 2, y), new Point(tube.Right + 5, y));
                    FormattedText text = new FormattedText(generation.ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        new Typeface("Segoe UI"), 9, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    drawingContext.DrawText(text, new Point(tube.Right + 7, y - text.Height / 2));
                }
            }
        }

        private static Brush CreateMetal()
        {
            GradientStopCollection stops = new GradientStopCollection
            {
                new GradientStop(Color.FromRgb(20, 26, 34), 0),
                new GradientStop(Color.FromRgb(169, 188, 203), 0.2),
                new GradientStop(Color.FromRgb(92, 107, 120), 0.35),
                new GradientStop(Color.FromRgb(42, 50, 60), 0.75),
                new GradientStop(Color.FromRgb(138, 90, 56), 1)
            };
            Brush metal = new LinearGradientBrush(stops, 0);
            metal.Freeze();
            return metal;
        }

        private static Pen CreatePen(Color colour)
        {
            Pen pen = new Pen(new SolidColorBrush(colour), 0.7);
            pen.Freeze();
            return pen;
        }
    }
}
