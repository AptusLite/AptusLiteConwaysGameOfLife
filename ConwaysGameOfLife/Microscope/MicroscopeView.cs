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
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ConwaysGameOfLife.Colours;
using ConwaysGameOfLife.ViewModels;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Shows the board through a microscope. Cells swell when they are born and shrink away when they die.
    /// It is only redrawn while something is changing.
    /// </summary>
    public class MicroscopeView : FrameworkElement
    {
        private const double LongestChange = 0.45;  //Seconds taken to swell or shrink, when the game is running slowly.
        private const double LongestFrame = 0.1;    //Seconds. After a longer delay, carry on from where it was instead of jumping.

        private readonly WriteableBitmap mBitmap = new WriteableBitmap(
            MicroscopeRenderer.Size, MicroscopeRenderer.Size, 96, 96, PixelFormats.Pbgra32, null);

        private ILensRenderer mRenderer = null;
        private ColourMode mColourMode = ColourMode.Normal;
        private int mRendererCellByCell = 0;
        private TimeSpan mLastUpdate;

        //For each cell, how far it has grown from 0 to 1, and the size this gives it once movement is eased in and out.
        private float[] mBodyGrowth = new float[0];
        private float[] mGhostGrowth = new float[0];
        private float[] mBodySizes = new float[0];
        private float[] mGhostSizes = new float[0];
        private int[] mGenerations = new int[0];

        public MicroscopeView()
        {
            Task.Run(DeepVentRenderer.Prepare);
            IsVisibleChanged += (sender, e) =>
            {
                CompositionTarget.Rendering -= Update;
                if (IsVisible)
                {
                    mGenerations = new int[0]; //Start with everything at full size.
                    CompositionTarget.Rendering += Update;
                }
            };
        }

        /// <summary>
        /// Is this position, relative to this element, inside the lens?
        /// </summary>
        public bool IsInLens(Point position)
        {
            Point pixel = ToPixel(position);
            return MicroscopeRenderer.IsInLens(pixel.X, pixel.Y);
        }

        /// <summary>
        /// Convert a position relative to this element to the same place on the square board.
        /// </summary>
        public Point ToBoardPosition(Point position, int cellByCell)
        {
            Vector fromCentre = ToPixel(position) - new Point(MicroscopeRenderer.Size / 2.0, MicroscopeRenderer.Size / 2.0);
            Vector cells = fromCentre / MicroscopeRenderer.GetCellSize(cellByCell) + new Vector(cellByCell / 2.0, cellByCell / 2.0);
            return (Point)(cells * ViewModelCells.RatioOfCellToCanvas);
        }

        /// <summary>
        /// Convert a position on the square board to the same place relative to this element.
        /// </summary>
        public Point FromBoardPosition(Point position, int cellByCell)
        {
            Vector fromCentre = (Vector)position / ViewModelCells.RatioOfCellToCanvas - new Vector(cellByCell / 2.0, cellByCell / 2.0);
            Vector pixels = fromCentre * MicroscopeRenderer.GetCellSize(cellByCell);
            return new Point(
                ActualWidth / 2 + pixels.X * ActualWidth / MicroscopeRenderer.Size,
                ActualHeight / 2 + pixels.Y * ActualHeight / MicroscopeRenderer.Size);
        }

        private Point ToPixel(Point position)
        {
            return new Point(position.X * MicroscopeRenderer.Size / ActualWidth, position.Y * MicroscopeRenderer.Size / ActualHeight);
        }

        private static MicroscopeLook GetLook(ColourMode colourMode)
        {
            switch (colourMode)
            {
                case ColourMode.Darkfield:
                    return MicroscopeLook.Darkfield;
                case ColourMode.Stained:
                    return MicroscopeLook.Stained;
                case ColourMode.Vent:
                    return MicroscopeLook.Vent;
                default:
                    return MicroscopeLook.Pond;
            }
        }

        /// <summary>
        /// Called every time the screen is about to be drawn, while this element is visible.
        /// </summary>
        private void Update(object sender, EventArgs e)
        {
            if (!(DataContext is ViewModelCells viewModel))
            {
                return;
            }

            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            double elapsed = Math.Min((now - mLastUpdate).TotalSeconds, LongestFrame);
            mLastUpdate = now;

            bool isChanged = UpdateCells(viewModel, elapsed);
            if (mRenderer == null || isChanged || mColourMode != viewModel.SelectedColourMode)
            {
                int[] pixels = GetRenderer(viewModel).Draw(mBodySizes, mGhostSizes, mGenerations);
                mBitmap.WritePixels(new Int32Rect(0, 0, MicroscopeRenderer.Size, MicroscopeRenderer.Size), pixels, MicroscopeRenderer.Size * 4, 0);
            }
        }

        private ILensRenderer GetRenderer(ViewModelCells viewModel)
        {
            if (mRenderer == null || mRendererCellByCell != viewModel.CellByCell || mColourMode != viewModel.SelectedColourMode)
            {
                mColourMode = viewModel.SelectedColourMode;
                mRendererCellByCell = viewModel.CellByCell;
                mRenderer = mColourMode == ColourMode.DeepVent
                    ? new DeepVentRenderer(mRendererCellByCell)
                    : new MicroscopeRenderer(GetLook(mColourMode), mRendererCellByCell);
            }
            return mRenderer;
        }

        /// <summary>
        /// Move every cell a little closer to the size it should be.
        /// </summary>
        /// <returns>True if any cell looks different from last time</returns>
        private bool UpdateCells(ViewModelCells viewModel, double elapsed)
        {
            int count = viewModel.Cells.Count;
            bool isNew = mGenerations.Length != count;
            if (isNew)
            {
                mBodyGrowth = new float[count];
                mGhostGrowth = new float[count];
                mBodySizes = new float[count];
                mGhostSizes = new float[count];
                mGenerations = new int[count];
            }

            //Finish just before the next generation is due.
            double duration = Math.Min(LongestChange, 0.9 / viewModel.Speed);
            bool isInstant = isNew || !SystemParameters.ClientAreaAnimation; //Also instant if the user has turned animations off in Windows.
            float step = isInstant ? 1 : (float)(elapsed / duration);

            bool isChanged = isNew;
            for (int i = 0; i < count; i++)
            {
                Cell cell = viewModel.Cells[i];
                bool alive = cell.Alive;
                int generations = Math.Min(cell.GenerationsSinceChange, MicroscopeRenderer.GrowGenerations); //Nothing looks different after this.
                bool isGhost = !alive && generations < MicroscopeRenderer.GhostGenerations;

                float body = MoveTowards(mBodyGrowth[i], alive ? 1 : 0, step);
                float ghost = isGhost ? 1 : MoveTowards(mGhostGrowth[i], 0, step); //Starts at full size, hidden behind the body.
                if (body != mBodyGrowth[i] || ghost != mGhostGrowth[i] || (alive && generations != mGenerations[i]))
                {
                    isChanged = true;
                    mBodyGrowth[i] = body;
                    mGhostGrowth[i] = ghost;
                    mBodySizes[i] = Ease(body);
                    mGhostSizes[i] = Ease(ghost);
                }
                mGenerations[i] = alive ? generations : 0;
            }
            return isChanged;
        }

        private static float MoveTowards(float value, float target, float step)
        {
            return value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
        }

        /// <summary>
        /// Start and finish a movement gently, instead of at a constant speed.
        /// </summary>
        private static float Ease(float growth)
        {
            return growth * growth * (3 - 2 * growth);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            drawingContext.DrawImage(mBitmap, new Rect(RenderSize));
        }

        /// <summary>
        /// Only the lens reacts to the mouse, not the corners around it.
        /// </summary>
        protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters)
        {
            return IsInLens(hitTestParameters.HitPoint) ? new PointHitTestResult(this, hitTestParameters.HitPoint) : null;
        }
    }
}
