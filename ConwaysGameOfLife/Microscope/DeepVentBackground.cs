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
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// A realistic hydrothermal vent, shown behind the microscope.
    /// The scenery is painted on other threads the first time this is shown, and fades in when it is ready.
    /// </summary>
    public class DeepVentBackground : FrameworkElement
    {
        private const int SpeckCount = 60;
        private const double FadeTime = 0.8;    //Seconds

        public static readonly DependencyProperty LensProperty =
            DependencyProperty.Register("Lens", typeof(FrameworkElement), typeof(DeepVentBackground));

        /// <summary>
        /// The microscope. Everything is placed in the corners around it, where there are no buttons or labels.
        /// </summary>
        public FrameworkElement Lens
        {
            get { return (FrameworkElement)GetValue(LensProperty); }
            set { SetValue(LensProperty, value); }
        }

        /// <summary>
        /// Something small drifting in the water, sinking slowly. Real ones are called marine snow.
        /// </summary>
        private record Speck(double X, double Y, double Radius, double Speed, double Sway, Brush Brush);

        private static readonly Brush sWater = CreateWater();

        private readonly DrawingVisual mScenery = new DrawingVisual(); //Drawn once.
        private readonly DrawingVisual mMoving = new DrawingVisual();  //Drawn again for every frame.
        private readonly VisualCollection mVisuals;
        private readonly List<Speck> mSpecks = CreateSpecks();
        private IReadOnlyList<VentScenery.Chimney> mChimneys = null;    //Null until the scenery is ready.
        private BitmapSource[] mSmoke = null;
        private bool mIsPainting = false;
        private double mFade = 0;               //0 is only water, 1 is everything.
        private TimeSpan mLastUpdate;

        public DeepVentBackground()
        {
            mVisuals = new VisualCollection(this) { mScenery, mMoving };
            mScenery.Opacity = 0;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            ClipToBounds = true;
            IsHitTestVisible = false;
            LayoutUpdated += StartPainting;
            IsVisibleChanged += (sender, e) =>
            {
                CompositionTarget.Rendering -= Update;
                if (IsVisible)
                {
                    mLastUpdate = TimeSpan.Zero;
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
            drawingContext.DrawRectangle(sWater, null, new Rect(RenderSize));
        }

        /// <summary>
        /// Paint everything once, as soon as the size is known. The window cannot be resized, so it never needs painting again.
        /// </summary>
        private async void StartPainting(object sender, EventArgs e)
        {
            if (mIsPainting || !IsVisible || Lens == null || Lens.ActualWidth == 0 || ActualWidth == 0)
            {
                return;
            }
            mIsPainting = true;
            LayoutUpdated -= StartPainting;

            Rect lens = Lens.TransformToVisual(this).TransformBounds(new Rect(Lens.RenderSize));
            Size size = RenderSize;
            VentScenery scenery = new VentScenery(size.Width, size.Height, lens.Left + lens.Width / 2, lens.Top + lens.Height / 2, lens.Width / 2);
            BitmapSource picture = await Task.Run(() => CreateBitmap(scenery.Paint(out int width, out int height), width, height));
            mSmoke = await Task.Run(() => VentSmoke.CreateFilm().Select(f => CreateBitmap(f, VentSmoke.Width, VentSmoke.Height)).ToArray());

            using (DrawingContext context = mScenery.RenderOpen())
            {
                context.DrawImage(picture, new Rect(size));
            }
            mChimneys = scenery.Chimneys.Where(c => c.IsSmoking).ToList();
            mLastUpdate = TimeSpan.Zero;
        }

        /// <summary>
        /// Called every time the screen is about to be drawn, while this element is visible.
        /// </summary>
        private void Update(object sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            bool isNew = mLastUpdate == TimeSpan.Zero;
            double elapsed = isNew ? 0 : (now - mLastUpdate).TotalSeconds;
            mLastUpdate = now;
            bool isAnimated = SystemParameters.ClientAreaAnimation; //False if the user has turned animations off in Windows.
            if (!isAnimated && !isNew)
            {
                return;
            }

            if (mChimneys != null && mFade < 1)
            {
                mFade = isAnimated ? Math.Min(1, mFade + elapsed / FadeTime) : 1;
                mScenery.Opacity = mFade;
            }
            DrawMoving(isAnimated ? now.TotalSeconds : 0);
        }

        private void DrawMoving(double time)
        {
            using (DrawingContext context = mMoving.RenderOpen())
            {
                foreach (Speck speck in mSpecks)
                {
                    double y = (speck.Y + speck.Speed * time) % 1 * (ActualHeight + 20) - 10;
                    double x = speck.X * ActualWidth + speck.Sway * Math.Sin(time * 0.3 + speck.Y * 20);
                    context.DrawEllipse(speck.Brush, null, new Point(x, y), speck.Radius, speck.Radius);
                }
                if (mChimneys == null)
                {
                    return;
                }

                context.PushOpacity(mFade);
                for (int i = 0; i < mChimneys.Count; i++)
                {
                    DrawSmoke(context, mChimneys[i], i, time);
                }
                context.Pop();
            }
        }

        private void DrawSmoke(DrawingContext context, VentScenery.Chimney chimney, int number, double time)
        {
            int start = number * 37; //So that no two chimneys look the same at the same moment.
            BitmapSource frame = mSmoke[((int)(time * VentSmoke.FramesPerSecond) + start) % mSmoke.Length];
            double scale = 0.7 + 0.15 * chimney.Height;
            Point mouth = new Point(chimney.MouthX * VentScenery.UnitSize, ActualHeight - (chimney.Height - 0.05) * VentScenery.UnitSize);
            context.PushTransform(new MatrixTransform(number % 2 == 0 ? scale : -scale, 0, 0, scale, mouth.X, mouth.Y));
            context.DrawImage(frame, new Rect(-VentSmoke.Width / 2.0, -VentSmoke.Height, VentSmoke.Width, VentSmoke.Height));
            context.Pop();
        }

        private static List<Speck> CreateSpecks()
        {
            Random random = new Random();
            List<Speck> specks = new List<Speck>();
            for (int i = 0; i < SpeckCount; i++)
            {
                bool isBlurred = i % 6 == 0; //Close to us, and out of focus.
                Color colour = Color.FromArgb((byte)(isBlurred ? 16 : random.Next(40, 120)), 176, 200, 222);
                Brush brush = new SolidColorBrush(colour);
                brush.Freeze();
                double radius = isBlurred ? 3 + 3 * random.NextDouble() : 0.4 + 0.5 * random.NextDouble();
                specks.Add(new Speck(random.NextDouble(), random.NextDouble(), radius, 0.004 + 0.008 * random.NextDouble(), 2 + 5 * random.NextDouble(), brush));
            }
            return specks;
        }

        private static BitmapSource CreateBitmap(int[] pixels, int width, int height)
        {
            BitmapSource bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
            bitmap.Freeze(); //So that it can be made on another thread.
            return bitmap;
        }

        private static Brush CreateWater()
        {
            Brush water = new LinearGradientBrush(Color.FromRgb(5, 12, 20), Color.FromRgb(38, 16, 10), 90);
            water.Freeze();
            return water;
        }
    }
}
