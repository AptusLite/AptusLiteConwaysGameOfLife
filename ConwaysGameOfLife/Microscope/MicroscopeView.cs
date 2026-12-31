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
using System.Windows.Media.Imaging;
using ConwaysGameOfLife.Colours;
using ConwaysGameOfLife.ViewModels;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Shows the board through a microscope. It is only redrawn when a cell has changed.
    /// </summary>
    public class MicroscopeView : FrameworkElement
    {
        private readonly WriteableBitmap mBitmap = new WriteableBitmap(
            MicroscopeRenderer.Size, MicroscopeRenderer.Size, 96, 96, PixelFormats.Pbgra32, null);

        private MicroscopeRenderer mRenderer = null;
        private ColourMode mColourMode = ColourMode.Normal;
        private int mRendererCellByCell = 0;
        private bool[] mAlive = new bool[0];
        private int[] mGenerations = new int[0];

        public MicroscopeView()
        {
            IsVisibleChanged += (sender, e) =>
            {
                CompositionTarget.Rendering -= Update;
                if (IsVisible)
                {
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

            bool isChanged = ReadCells(viewModel);
            if (mRenderer == null || isChanged || mColourMode != viewModel.SelectedColourMode)
            {
                int[] pixels = GetRenderer(viewModel).Draw(mAlive, mGenerations);
                mBitmap.WritePixels(new Int32Rect(0, 0, MicroscopeRenderer.Size, MicroscopeRenderer.Size), pixels, MicroscopeRenderer.Size * 4, 0);
            }
        }

        private MicroscopeRenderer GetRenderer(ViewModelCells viewModel)
        {
            if (mRenderer == null || mRendererCellByCell != viewModel.CellByCell || mColourMode != viewModel.SelectedColourMode)
            {
                mColourMode = viewModel.SelectedColourMode;
                mRendererCellByCell = viewModel.CellByCell;
                mRenderer = new MicroscopeRenderer(GetLook(mColourMode), mRendererCellByCell);
            }
            return mRenderer;
        }

        /// <returns>True if any cell is different from last time</returns>
        private bool ReadCells(ViewModelCells viewModel)
        {
            int count = viewModel.Cells.Count;
            bool isChanged = mAlive.Length != count;
            if (isChanged)
            {
                mAlive = new bool[count];
                mGenerations = new int[count];
            }
            for (int i = 0; i < count; i++)
            {
                Cell cell = viewModel.Cells[i];
                bool alive = cell.Alive;
                int generations = cell.GenerationsSinceChange;
                isChanged |= mAlive[i] != alive || mGenerations[i] != generations;
                mAlive[i] = alive;
                mGenerations[i] = generations;
            }
            return isChanged;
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
