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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ConwaysGameOfLife.Core
{
    /// <summary>
    /// Shows the core sample in its tube, with generation numbers down the side.
    /// Click a layer to choose it, drag to run through them, or turn the mouse wheel to go one at a time.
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

        /// <summary>
        /// The user would like to go back, or forward, to this layer.
        /// </summary>
        public event Action<Layer> LayerChosen;

        private static readonly Brush sMetal = CreateMetal();
        private static readonly Pen sGlassEdge = CreatePen(Color.FromArgb(110, 170, 200, 220));
        private static readonly Pen sMetalEdge = CreatePen(Color.FromArgb(200, 0, 0, 0));
        private static readonly Pen sPointedLine = CreatePen(Colors.White);
        private static readonly Pen sCurrentLine = CreatePen(Color.FromRgb(255, 190, 90));
        private static readonly Brush sLabel = CreatePen(Color.FromRgb(16, 20, 28)).Brush;

        private readonly CorePainter mPainter = new CorePainter();
        private readonly WriteableBitmap mBitmap = new WriteableBitmap(CorePainter.Width, CorePainter.Height, 96, 96, PixelFormats.Pbgra32, null);
        private IReadOnlyList<Layer> mLayers = null;    //In the picture at the moment. Null until the first one.
        private int mCurrent = -1;                      //Which of them is in the dish.
        private Layer mChosen = null;                   //By the mouse, since its button was pressed.
        private Point? mPointer = null;                 //Where the mouse is, unless it is elsewhere.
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

            IReadOnlyList<Layer> layers = Sample.GetLayers(out int current);
            if (mLayers == null || current != mCurrent || !layers.SequenceEqual(mLayers, ReferenceEqualityComparer.Instance))
            {
                mLastPaint = now;
                mLayers = layers;
                mCurrent = current;
                mBitmap.WritePixels(new Int32Rect(0, 0, CorePainter.Width, CorePainter.Height), mPainter.Paint(layers, current), CorePainter.Width * 4, 0);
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
                DrawPointers(drawingContext, tube);
            }
        }

        /// <summary>
        /// Show which layer the mouse is over and, if the user has gone back, which one is in the dish.
        /// </summary>
        private void DrawPointers(DrawingContext drawingContext, Rect tube)
        {
            if (IsBack)
            {
                double y = GetMiddle(tube, mCurrent);
                drawingContext.DrawLine(sCurrentLine, new Point(tube.Left, y), new Point(tube.Right + 5, y));
                DrawLabel(drawingContext, mLayers[mCurrent].Generation.ToString(), new Point(tube.Right + 5, y), sCurrentLine);
            }

            int pointed = mPointer != null && !IsMouseCaptured ? GetLayerAt(mPointer.Value) : -1;
            if (pointed >= 0)
            {
                double y = GetMiddle(tube, pointed);
                drawingContext.DrawLine(sPointedLine, new Point(tube.Left, y), new Point(tube.Right, y));
                double labelY = y - tube.Top > 20 ? y - 10 : y + 10; //Above the line if there is room.
                DrawLabel(drawingContext, "Go to " + mLayers[pointed].Generation, new Point(tube.Left + 4, labelY), sPointedLine);
            }
        }

        /// <param name="left">Middle of the left edge</param>
        private void DrawLabel(DrawingContext drawingContext, string words, Point left, Pen edge)
        {
            FormattedText text = CreateText(words, edge.Brush);
            drawingContext.DrawRoundedRectangle(sLabel, edge, new Rect(left.X, left.Y - 7, text.Width + 6, 14), 3, 3);
            drawingContext.DrawText(text, new Point(left.X + 3, left.Y - text.Height / 2));
        }

        private FormattedText CreateText(string words, Brush brush)
        {
            return new FormattedText(words, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 9, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }

        private static double GetMiddle(Rect tube, int layer)
        {
            return tube.Bottom - (layer + 0.5) * LayerHeight;
        }

        /// <summary>
        /// Has the user gone back, with later layers still above?
        /// </summary>
        private bool IsBack
        {
            get
            {
                return mLayers != null && mCurrent >= 0 && mCurrent < mLayers.Count - 1;
            }
        }

        /// <returns>Which layer is at a position relative to this element, or -1 if none is</returns>
        private int GetLayerAt(Point position)
        {
            int layer = (int)Math.Floor((CapHeight + TubeHeight - position.Y) / LayerHeight);
            bool isInTube = position.X >= CapOverhang && position.X < CapOverhang + TubeWidth;
            return isInTube && mLayers != null && layer >= 0 && layer < mLayers.Count ? layer : -1;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            int layer = GetLayerAt(e.GetPosition(this));
            if (layer >= 0)
            {
                CaptureMouse(); //Keep receiving mouse moves until the button is released.
                mChosen = null;
                Choose(layer);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point position = e.GetPosition(this);
            mPointer = position;
            if (IsMouseCaptured && mLayers.Count > 0)
            {
                int layer = (int)Math.Floor((CapHeight + TubeHeight - position.Y) / LayerHeight);
                Choose(Math.Clamp(layer, 0, mLayers.Count - 1));
            }
            Cursor = IsMouseCaptured || GetLayerAt(position) >= 0 ? Cursors.Hand : null;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            ReleaseMouseCapture();
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            mPointer = null;
            InvalidateVisual();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            int layer = mCurrent + Math.Sign(e.Delta);
            if (mLayers != null && layer >= 0 && layer < mLayers.Count)
            {
                mChosen = null;
                Choose(layer);
            }
            e.Handled = true;
        }

        private void Choose(int layer)
        {
            if (mLayers[layer] != mChosen)
            {
                mChosen = mLayers[layer];
                LayerChosen?.Invoke(mChosen);
            }
        }

        private void DrawMarks(DrawingContext drawingContext, Rect tube)
        {
            Pen pen = new Pen(Foreground, 0.7);
            for (int i = 0; i < mLayers.Count; i++)
            {
                int generation = mLayers[i].Generation;
                double y = GetMiddle(tube, i);
                bool isCovered = IsBack && Math.Abs(y - GetMiddle(tube, mCurrent)) < 14;
                if (generation % GenerationsPerMark == 0 && !isCovered)
                {
                    drawingContext.DrawLine(pen, new Point(tube.Right + 2, y), new Point(tube.Right + 5, y));
                    FormattedText text = CreateText(generation.ToString(), Foreground);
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
